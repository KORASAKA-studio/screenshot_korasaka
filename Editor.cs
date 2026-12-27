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
            string temp=inkFile+"."+Guid.NewGuid().ToString("N");
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(inkFile));
                File.WriteAllText(temp,(color.ToArgb()&0xffffff).ToString());
                if(File.Exists(inkFile)) File.Replace(temp,inkFile,null);
                else File.Move(temp,inkFile);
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
            sizes[tool]=Math.Max(text?8:1,Math.Min(text?144:48,CurrentSize+steps*(text?2:1)));
            if(draft!=null) draft.Pixels=CurrentSize;
            sizeHint.Stop();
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
            draft=null; Capture=false; Invalidate();
        }
        internal Action<Bitmap> CopyImage=b=>Clipboard.SetImage(b);
        internal Action<Bitmap> SavePng=null;
        void ActionAt(int id) {
            if(id==8) { Close(); return; }
            if(id==5) {
                if(draft!=null) {draft=null; Capture=false;}
                else if(marks.Count>0) marks.RemoveAt(marks.Count-1);
                Invalidate(); return;
            }
            Finish();
            if(id<4) {tool=tool==id?-1:id; wheelDelta=0; sizeHint.Stop();}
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
            draft.Caption=s; e.Handled=true; Invalidate();
        }
        bool Edit(Point p) {
            if(State.Box.Width==0) return false;
            int id=hidden?-1:PanelFor().Hit(p);
            if(id>=0) {if(id<9) ActionAt(id); return true;}
            Finish();
            if(tool<0 || !State.Box.Contains(p) || (ModifierKeys&Keys.Shift)!=0)
                return marks.Count>0 && State.Hit(p)==0;
            draft=new Mark{Tool=tool,Ink=ink,Pixels=CurrentSize};
            draft.Path.Add(p);
            if(tool!=3) Capture=true;
            Invalidate(); return true;
        }
        bool Trace(Point p,bool end) {
            if(draft==null || draft.Tool==3) return false;
            var path=draft.Path;
            if(p!=path[path.Count-1]) {
                if(tool!=0 && path.Count>1) path[1]=p;
                else path.Add(p);
            }
            if(end) Finish(); else Invalidate(State.Box);
            return true;
        }
    }
}
