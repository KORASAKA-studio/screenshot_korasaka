using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Screenshot {
    internal partial class Overlay {
        sealed class Mark {
            public int Tool;
            public Color Ink;
            public int Pixels;
            public List<Point> Path=new List<Point>();
            public string Caption="";
            public string MeasuredCaption;
            public int MeasuredPixels;
            public Size MeasuredSize;
            public void Paint(Graphics g) {
                Point a=Path[0], b=Path[Path.Count-1];
                using(var brush=new SolidBrush(Ink))
                using(var pen=new Pen(Ink,Pixels)) {
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    pen.LineJoin=LineJoin.Round;
                    if(Tool==1) {
                        double angle=Math.Atan2(b.Y-a.Y,b.X-a.X);
                        double len=Math.Min(12+2*Pixels,Math.Sqrt(Math.Pow(b.X-a.X,2)+Math.Pow(b.Y-a.Y,2))*.55);
                        g.DrawLine(pen,a,b);
                        foreach(double d in new[]{angle-.48,angle+.48})
                            g.DrawLine(pen,b.X,b.Y,b.X-(float)(len*Math.Cos(d)),b.Y-(float)(len*Math.Sin(d)));
                    } else if(Tool==2) {
                        g.DrawRectangle(pen,Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Abs(a.X-b.X),Math.Abs(a.Y-b.Y));
                    } else if(Tool==3) {
                        using(var font=new Font("Segoe UI",Pixels,FontStyle.Bold,GraphicsUnit.Pixel))
                            g.DrawString(Caption,font,brush,a,StringFormat.GenericTypographic);
                    } else if(Path.Count>1) g.DrawLines(pen,Path.ToArray());
                    else g.FillEllipse(brush,a.X-Pixels/2f,a.Y-Pixels/2f,Pixels,Pixels);
                }
            }
        }
        readonly List<Mark> marks=new List<Mark>();
        Mark draft;
        internal int tool=-1;
        internal int InkArgb {get{return ink.ToArgb();}}
        Color ink=Color.FromArgb(188,32,72);
        readonly string inkFile;
        readonly int[] sizes={4,4,4,24};
        readonly Timer sizeHint=new Timer{Interval=950};
        int wheelDelta;
        Mark moving;
        Point grab;
        Point pointer=new Point(-1,-1);
        readonly Timer blink=new Timer{Interval=530};
        bool caretOn;
        Cursor blank;
        // A transparent monochrome CUR lets the overlay paint a pixel-sized I-beam.
        Cursor BeamCursor() {
            if(blank!=null) return blank;
            using(var data=new MemoryStream())
            using(var w=new BinaryWriter(data)) {
                w.Write(new byte[]{0,0,2,0,1,0,32,32,2,0,0,0,0,0});
                w.Write(304); w.Write(22);
                w.Write(40); w.Write(32); w.Write(64); w.Write(65537);
                w.Write(new byte[28]); w.Write(-1);
                w.Write(new byte[128]);
                for(int i=0;i<32;i++) w.Write(-1);
                data.Position=0;
                blank=new Cursor(data);
            }
            return blank;
        }
        void WakeCaret() {
            blink.Stop();
            caretOn=draft!=null && draft.Tool==3;
            if(caretOn) blink.Start();
        }
        static Rectangle TextBoxOf(Mark m) {
            if(m.MeasuredPixels==m.Pixels && m.MeasuredCaption==m.Caption)
                return new Rectangle(m.Path[0],m.MeasuredSize);
            using(var font=new Font("Segoe UI",m.Pixels,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var format=StringFormat.GenericTypographic)
            using(var image=new Bitmap(1,1))
            using(var g=Graphics.FromImage(image)) {
                format.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces;
                var size=g.MeasureString(m.Caption,font,PointF.Empty,format);
                m.MeasuredPixels=m.Pixels;
                m.MeasuredCaption=m.Caption;
                m.MeasuredSize=new Size((int)Math.Ceiling(size.Width),(int)Math.Ceiling(font.GetHeight(g)));
                return new Rectangle(m.Path[0],m.MeasuredSize);
            }
        }
        Mark TextAt(Point p) {
            if(tool!=3 || !ClientRectangle.Contains(p) || (!hidden && PanelFor().Hit(p)>=0)) return null;
            if(draft!=null && TextBoxOf(draft).Contains(p)) return draft;
            for(int i=marks.Count-1;i>=0;i--)
                if(marks[i].Tool==3 && TextBoxOf(marks[i]).Contains(p)) return marks[i];
            return null;
        }
        void RefreshPointer() {
            Mark hit=TextAt(pointer);
            Rectangle area=hit==null?BeamBox:TextBoxOf(hit);
            if(!area.IsEmpty) Invalidate(Rectangle.Inflate(area,4,4));
        }
        void TrackText(Point p) {
            RefreshPointer();
            pointer=p;
            if(tool!=3) return;
            if(moving!=null || TextAt(p)!=null) Cursor=Cursors.SizeAll;
            else if(ClientRectangle.Contains(p) && (hidden || PanelFor().Hit(p)<0)) Cursor=BeamCursor();
            else Cursor=Cursors.Cross;
            RefreshPointer();
        }
        internal Rectangle CaretBox {
            get {
                if(draft==null || draft.Tool!=3 || !caretOn) return Rectangle.Empty;
                Rectangle r=TextBoxOf(draft);
                return new Rectangle(Math.Min(ClientRectangle.Right-1,r.Right),r.Top,1,r.Height);
            }
        }
        internal Rectangle BeamBox {
            get {
                if(tool!=3 || Cursor!=blank || blank==null || !ClientRectangle.Contains(pointer)) return Rectangle.Empty;
                int h=CurrentSize, w=Math.Max(4,Math.Min(16,h/3));
                return new Rectangle(pointer.X-w/2,Math.Max(ClientRectangle.Top,Math.Min(pointer.Y,ClientRectangle.Bottom-h)),w,h);
            }
        }
        void PaintTextUI(Graphics g) {
            if(tool!=3) return;
            var saved=g.Save();
            g.SetClip(ClientRectangle,CombineMode.Intersect);
            Mark target=moving??TextAt(pointer);
            if(target!=null) {
                Rectangle box=Rectangle.Inflate(TextBoxOf(target),2,2);
                g.DrawRectangle(Pens.Black,box);
                using(var dash=new Pen(Color.White){DashStyle=DashStyle.Dash}) g.DrawRectangle(dash,box);
            }
            Rectangle c=CaretBox, b=BeamBox;
            foreach(int width in new[]{3,1}) using(var pen=new Pen(width==3?Color.Black:Color.White,width)) {
                if(!c.IsEmpty) g.DrawLine(pen,c.X,c.Y,c.X,c.Bottom-1);
                if(!b.IsEmpty && target==null && (draft==null || pointer!=draft.Path[0])) {
                    g.DrawLine(pen,pointer.X,b.Y,pointer.X,b.Bottom-1);
                    g.DrawLine(pen,b.Left,b.Top,b.Right,b.Top);
                    g.DrawLine(pen,b.Left,b.Bottom-1,b.Right,b.Bottom-1);
                }
            }
            g.Restore(saved);
        }
        int hintValue;
        Point hintPoint;
        static int HintAxis(int pos,int extent,int diameter) {
            int start=pos-diameter-6;
            if(start<2) start=pos+6;
            return Math.Max(2,Math.Min(extent-diameter-2,start));
        }
        internal Rectangle HintBounds {
            get {
                if(!sizeHint.Enabled || tool<0 || tool==3) return Rectangle.Empty;
                int d=CurrentSize;
                return new Rectangle(HintAxis(hintPoint.X,ClientSize.Width,d),
                    HintAxis(hintPoint.Y,ClientSize.Height,d),d,d);
            }
        }
        void PaintSizeHint(Graphics g) {
            Rectangle r=HintBounds;
            if(r.IsEmpty) return;
            var saved=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.FillEllipse(Brushes.Black,Rectangle.Inflate(r,2,2));
            g.FillEllipse(Brushes.White,Rectangle.Inflate(r,1,1));
            using(var brush=new SolidBrush(ink)) {
                if(r.Width==1) g.FillRectangle(brush,r);
                else g.FillEllipse(brush,r);
            }
            g.Restore(saved);
        }
        internal int CurrentSize {get{return tool<0?0:sizes[tool];}}

        void LoadColor() {
            if(inkFile==null) return;
            try {
                int rgb;
                if(File.Exists(inkFile) && Int32.TryParse(File.ReadAllText(inkFile),out rgb) && rgb>=0 && rgb<=0xffffff)
                    ink=Color.FromArgb(255,Color.FromArgb(rgb));
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        internal bool ChooseColor(Color color) {
            ink=color;
            if(inkFile==null) return true;
            return SaveSetting(inkFile,(color.ToArgb()&0xffffff).ToString());
        }
        bool sizeWarning;
        void LoadSizes() {
            if(inkFile==null) return;
            try {
                string path=inkFile+".sizes";
                if(!File.Exists(path)) return;
                string[] fields=File.ReadAllText(path).Split(',');
                if(fields.Length!=sizes.Length) return;
                for(int i=0;i<fields.Length;i++) {
                    int value;
                    if(Int32.TryParse(fields[i],out value) && value>=(i==3?8:1) && value<=(i==3?144:48))
                        sizes[i]=value;
                }
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        static bool SaveSetting(string path,string data) {
            string temp=path+"."+Guid.NewGuid().ToString("N");
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temp,data);
                if(File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
                return true;
            } catch(IOException) {return false;}
              catch(UnauthorizedAccessException) {return false;}
            finally {
                try {if(File.Exists(temp)) File.Delete(temp);}
                catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
        }
        protected override void OnMouseWheel(MouseEventArgs e) {
            base.OnMouseWheel(e);
            if(tool<0 || State.Active || State.Box.IsEmpty) return;
            wheelDelta+=e.Delta;
            int steps=wheelDelta/120;
            wheelDelta%=120;
            if(steps==0) return;
            bool text=tool==3;
            Mark target=text?(moving??TextAt(e.Location)??draft):null;
            int value=target==null?CurrentSize:target.Pixels;
            hintValue=Math.Max(text?8:1,Math.Min(text?144:48,value+steps*(text?2:1)));
            if((target==null || target==draft) && sizes[tool]!=hintValue) {
                sizes[tool]=hintValue;
                if(inkFile!=null && !SaveSetting(inkFile+".sizes",String.Join(",",sizes)) && !sizeWarning) {
                    sizeWarning=true;
                    MessageBox.Show(this,"Не удалось сохранить размеры инструментов для следующего снимка.","Screenshot");
                }
            }
            if(target!=null) target.Pixels=hintValue;
            else if(draft!=null) draft.Pixels=CurrentSize;
            if(text) { TrackText(e.Location); WakeCaret(); }
            sizeHint.Stop();
            hintPoint=e.Location;
            sizeHint.Start();
            Invalidate();
        }
        bool hidden;
        internal int Count { get {return marks.Count;} }
        void PaintMarks(Graphics g,Rectangle bounds) {
            var saved=g.Save();
            g.SetClip(bounds,CombineMode.Intersect);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            foreach(Mark m in marks) m.Paint(g);
            if(draft!=null) draft.Paint(g);
            g.Restore(saved);
        }
        internal Bitmap Render() {
            Rectangle r=State.Box;
            Bitmap result=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppRgb);
            using(Graphics g=Graphics.FromImage(result)) {
                g.DrawImage(frame,new Rectangle(Point.Empty,r.Size),r,GraphicsUnit.Pixel);
                g.TranslateTransform(-r.X,-r.Y);
                PaintMarks(g,r);
            }
            return result;
        }
        void Finish() {
            if(draft==null) return;
            if(draft.Tool==0 || draft.Path.Count>1 || draft.Caption.Length>0) marks.Add(draft);
            draft=null; WakeCaret(); Capture=false; Invalidate();
        }
        internal Action<Bitmap> CopyImage=b=>Clipboard.SetImage(b);
        internal Action<Bitmap> SavePng=null;
        void SelectTool(int id) {
            tool=id;
            wheelDelta=0;
            sizeHint.Stop();
            Cursor=Cursors.Cross;
        }
        void ActionAt(int id) {
            if(id==8) { Close(); return; }
            if(id==5) {
                if(draft!=null) {draft=null; WakeCaret(); Capture=false;}
                else if(marks.Count>0) marks.RemoveAt(marks.Count-1);
                Invalidate(); return;
            }
            Finish();
            if(id<4 || id==Corner.MoveButton) SelectTool(id==Corner.MoveButton?-1:id);
            else if(id==4) {
                using(var dlg=new ColorDialog{Color=ink,FullOpen=true})
                    if(dlg.ShowDialog(this)==DialogResult.OK && !ChooseColor(dlg.Color))
                        MessageBox.Show(this,"Цвет применён, но сохранить его для следующего снимка не удалось.","Screenshot");
            } else {
                try {
                    using(Bitmap result=Render()) {
                        if(id==6) CopyImage(result);
                        else if(SavePng!=null) SavePng(result);
                        else using(var dlg=new SaveFileDialog{Filter="PNG|*.png",DefaultExt="png",FileName="Screenshot-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png",RestoreDirectory=true}) {
                            if(dlg.ShowDialog(this)!=DialogResult.OK) return;
                            result.Save(dlg.FileName,ImageFormat.Png);
                        }
                    }
                    Close(); return;
                } catch(Exception ex) { MessageBox.Show(this,ex.Message,"Screenshot"); }
            }
            Invalidate();
        }
        bool Command(Keys key) {
            if(State.Active || State.Box.Width==0) return false;
            if(key==Keys.F2) {hidden=!hidden;Invalidate();return true;}
            if(key==Keys.Enter) {Finish();return true;}
            if(key==(Keys.Control|Keys.Z)) ActionAt(5);
            else if(key==(Keys.Control|Keys.C)) ActionAt(6);
            else if(key==(Keys.Control|Keys.S)) ActionAt(7);
            else return false;
            return true;
        }
        protected override void OnKeyPress(KeyPressEventArgs e) {
            if(draft==null || draft.Tool!=3) return;
            string s=draft.Caption;
            if(e.KeyChar=='\b' && s.Length>0) s=s.Substring(0,s.Length-1);
            else if(!Char.IsControl(e.KeyChar)) s+=e.KeyChar;
            draft.Caption=s; TrackText(pointer); WakeCaret(); e.Handled=true; Invalidate();
        }
        internal bool Edit(Point p,bool shift) {
            if(State.Box.Width==0) return false;
            int id=hidden?-1:PanelFor().Hit(p);
            if(id>=0) {if(id<Corner.ButtonCount) ActionAt(id); return true;}
            if(tool==3 && !shift) {
                Mark hit=TextAt(p);
                if(hit!=null) {
                    if(hit!=draft) Finish();
                    moving=hit;
                    grab=new Point(p.X-hit.Path[0].X,p.Y-hit.Path[0].Y);
                    Capture=true; TrackText(p); return true;
                }
            }
            Finish();
            if(tool<0 || !ClientRectangle.Contains(p) || shift)
                return marks.Count>0 && State.Hit(p)==0;
            draft=new Mark{Tool=tool,Ink=ink,Pixels=CurrentSize};
            draft.Path.Add(p);
            if(tool==3) {
                Rectangle box=State.Box.Contains(p)?State.Box:ClientRectangle;
                int height=TextBoxOf(draft).Height;
                draft.Path[0]=new Point(Math.Max(box.Left,Math.Min(p.X,box.Right-CurrentSize)),
                    Math.Max(box.Top,Math.Min(p.Y,box.Bottom-height)));
            }
            if(tool!=3) Capture=true;
            else { TrackText(p); WakeCaret(); }
            Invalidate(); return true;
        }
        bool Trace(Point p,bool end) {
            if(moving!=null) {
                Rectangle r=ClientRectangle, box=TextBoxOf(moving);
                moving.Path[0]=new Point(Math.Max(r.Left,Math.Min(r.Right-box.Width,p.X-grab.X)),
                    Math.Max(r.Top,Math.Min(r.Bottom-box.Height,p.Y-grab.Y)));
                if(end) {moving=null; Capture=false;}
                TrackText(p); WakeCaret(); Invalidate(r); return true;
            }
            if(draft==null || draft.Tool==3) return false;
            var path=draft.Path;
            if(p!=path[path.Count-1]) {
                if(tool!=0 && path.Count>1) path[1]=p;
                else path.Add(p);
            }
            if(end) Finish(); else Invalidate();
            return true;
        }
    }
}
