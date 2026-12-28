using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyFileVersion("0.6.3.0")]
namespace Screenshot {
    internal static class Program {
        [STAThread]
        static void Main(string[] args) {
            Application.EnableVisualStyles();
            if(Array.IndexOf(args,"--grid")>=0) { Capture(true); return; }
            SingleInstance(@"Local\Korasaka.Screenshot.Tray",()=>{using(var tray=new Tray()) Application.Run(tray);});
        }
        internal static void SingleInstance(string name,Action run) {
            bool first;
            using(var instance=new System.Threading.Mutex(false,name,out first)) {
                if(!first) return;
                run();
            }
        }
        internal static void Capture(bool demo) {
            try {
                CaptureFrame(()=>Screen.FromPoint(Cursor.Position).Bounds,
                    (g,area)=>{ if(demo) DrawGrid(g,area);
                                else g.CopyFromScreen(area.Location,Point.Empty,area.Size); },
                    (image,origin)=>{ using(var editor=new Overlay(image,origin,System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Korasaka","Screenshot","color.txt"))) editor.ShowDialog(); });
            } catch(Exception e) {
                MessageBox.Show("Не удалось сделать снимок. "+e.Message,"Screenshot",MessageBoxButtons.OK,MessageBoxIcon.Error);
            }
        }
        internal static void CaptureFrame(Func<Rectangle> monitor,Action<Graphics,Rectangle> read,Action<Bitmap,Point> edit) {
            Rectangle area=monitor();
            using(Bitmap frame=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppRgb)) {
                using(Graphics g=Graphics.FromImage(frame)) read(g,area);
                edit(frame,area.Location);
            }
        }
        static void DrawGrid(Graphics g,Rectangle area) {
            g.Clear(Color.FromArgb(30,36,49));
            foreach(Screen s in Screen.AllScreens) {
                Rectangle b=s.Bounds; if(b!=area) continue;
                b.Offset(-area.X,-area.Y);
                int x=b.X+b.Width/2-100,y=b.Y+b.Height/2-50;
                for(int i=x%20;i<area.Width;i+=20)
                    if(i>=b.Left && i<b.Right) g.DrawLine(Pens.SlateGray,i,b.Top,i,b.Bottom-1);
                for(int i=y%20;i<area.Height;i+=20)
                    if(i>=b.Top && i<b.Bottom) g.DrawLine(Pens.SlateGray,b.Left,i,b.Right-1,i);
                g.FillRectangle(Brushes.Orange,x,y,200,100);
                g.DrawString("200 x 100 px",SystemFonts.MessageBoxFont,Brushes.Black,x+50,y+40);
            }
        }
    }

    internal partial class Overlay : Form {
        readonly Bitmap frame;
        internal readonly Selection State;
        public Overlay(Bitmap image,Point origin,string colorFile=null) {
            inkFile=colorFile;
            LoadColor(); LoadSizes();
            sizeHint.Tick+=(s,e)=>{sizeHint.Stop();Invalidate();};
            blink.Tick+=(s,e)=>{
                Rectangle old=CaretBox;
                caretOn=!caretOn;
                Invalidate(Rectangle.Inflate(caretOn?CaretBox:old,3,3));
            };
            frame=image; State=new Selection(image.Size);
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            TopMost=true; ShowInTaskbar=false;
            DoubleBuffered=true; Cursor=Cursors.Cross;
            Bounds=new Rectangle(origin,image.Size);
            Text="Screenshot";
        }
        protected override void OnShown(EventArgs e) {
            base.OnShown(e); Activate(); StartLogo();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(key==Keys.Escape) { Close(); return true; }
            if(Command(key)) return true;
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            if(e.Button!=MouseButtons.Left) return;
            if(Edit(e.Location,(ModifierKeys&Keys.Shift)!=0)) return;
            State.Begin(e.Location); Capture=true; Invalidate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e) {
            if(!Capture) moving=null;
            if(!Capture && State.Active) { State.CancelDrag(); Invalidate(); }
            if(!Capture && draft!=null && draft.Tool!=3) {draft=null;Invalidate();}
            base.OnMouseCaptureChanged(e);
        }
        protected override void OnMouseLeave(EventArgs e) {
            if(tool==3 && moving==null) TrackText(new Point(-1,-1));
            base.OnMouseLeave(e);
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            if(State.Active) { RefreshBox(); State.Drag(e.Location); RefreshBox(); return; }
            if(tool!=3 && sizeHint.Enabled && hintPoint!=e.Location) {
                Invalidate(Rectangle.Inflate(HintBounds,3,3));
                hintPoint=e.Location;
                Invalidate(Rectangle.Inflate(HintBounds,3,3));
            }
            if(Trace(e.Location,false)) return;
            if(tool==3) TrackText(e.Location);
            if(State.Box.Width>0 && !hidden && PanelFor().Hit(e.Location)>=0) { Cursor=Cursors.Hand; return; }
            if(tool>=0 && ClientRectangle.Contains(e.Location) && (ModifierKeys&Keys.Shift)==0) { if(tool!=3) Cursor=Cursors.Cross;return; }
            switch(State.Hit(e.Location)) {
                case 1: case 2: Cursor=Cursors.SizeWE; break;
                case 4: case 8: Cursor=Cursors.SizeNS; break;
                case 5: case 10: Cursor=Cursors.SizeNWSE; break;
                case 6: case 9: Cursor=Cursors.SizeNESW; break;
                case 16: Cursor=Cursors.SizeAll; break;
                default: Cursor=Cursors.Cross; break;
            }
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            if(e.Button==MouseButtons.Left && Trace(e.Location,true)) return;
            if(e.Button!=MouseButtons.Left || !State.Active) return;
            bool created=State.Creating;
            State.End(e.Location);
            if(created && State.Box.Width>0) SelectTool(0);
            Capture=false; Invalidate();
        }
        Rectangle Badge(Rectangle r) {
            string label=r.Width+" × "+r.Height+" px";
            Size s=TextRenderer.MeasureText(label,Font);
            Rectangle screen=RectangleToClient(Screen.FromPoint(PointToScreen(r.Location)).Bounds);
            int w=s.Width+18,h=s.Height+10;
            return PlaceBadge(r,screen,w,h);
        }
        internal static Rectangle PlaceBadge(Rectangle r,Rectangle screen,int w,int h) {
            int tx=Math.Max(screen.Left,Math.Min(r.Left,screen.Right-w));
            int ty=Math.Max(screen.Top,Math.Min(r.Top,screen.Bottom-h));
            foreach(int gap in new int[]{10,0}) {
                if(r.Top-h-gap>=screen.Top) return new Rectangle(tx,r.Top-h-gap,w,h);
                if(r.Bottom+h+gap<=screen.Bottom) return new Rectangle(tx,r.Bottom+gap,w,h);
                if(r.Right+w+gap<=screen.Right) return new Rectangle(r.Right+gap,ty,w,h);
                if(r.Left-w-gap>=screen.Left) return new Rectangle(r.Left-w-gap,ty,w,h);
            }
            return new Rectangle(tx,screen.Bottom-h,w,h);
        }
        void RefreshBox() {
            Rectangle r=State.Box;
            if(r.Width==0 || r.Height==0) return;
            Invalidate(Rectangle.Inflate(r,4,4));
            Invalidate(Badge(r));
        }
        protected override void OnPaintBackground(PaintEventArgs e) {}
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics;
            Rectangle r=State.Box;
            g.DrawImage(frame,e.ClipRectangle,e.ClipRectangle,GraphicsUnit.Pixel);
            var saved=g.Save();
            bool valid=r.Width>0 && r.Height>0;
            if(valid) g.ExcludeClip(r);
            using(Brush shade=new SolidBrush(Color.FromArgb(114,0,0,0)))
                g.FillRectangle(shade,ClientRectangle);
            g.Restore(saved);
            if(!valid) return;
            PaintMarks(g,ClientRectangle);
            g.DrawRectangle(Pens.Orange,r.X-1,r.Y-1,r.Width+1,r.Height+1);
            foreach(int x in new int[]{r.Left,r.Left+r.Width/2,r.Right-1})
                foreach(int y in new int[]{r.Top,r.Top+r.Height/2,r.Bottom-1})
                    if(x==r.Left || x==r.Right-1 || y==r.Top || y==r.Bottom-1)
                        g.FillRectangle(Brushes.White,x-2,y-2,5,5);
            string label=r.Width+" × "+r.Height+" px";
            if(!State.Active) {PaintTextUI(g);PaintCorner(g);PaintSizeHint(g);return;}
            Rectangle badge=Badge(r);
            using(Brush ink=new SolidBrush(Color.FromArgb(21,23,28))) g.FillRectangle(ink,badge);
            TextRenderer.DrawText(g,label,Font,badge,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
    }
}
