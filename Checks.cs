using System;
using System.Drawing;
using System.Windows.Forms;

namespace Screenshot {
    internal partial class Checks : Overlay {
        Checks(Bitmap image,Point origin,string file=null):base(image,origin,file) {}
        static int passed;
        static void Assert(bool ok,string name) {
            if(!ok) throw new InvalidOperationException(name);
            passed++;
        }
        static void Draw(Selection s,int x,int y,int x2,int y2) {
            s.Begin(new Point(x,y)); s.Drag(new Point(x2,y2)); s.End(new Point(x2,y2));
        }
        [STAThread]
        static int Main() {
            try {
                Application.EnableVisualStyles();
                Size size=new Size(320,180);
                Rectangle box=new Rectangle(40,30,200,100);
                Selection s=new Selection(size);
                Draw(s,239,129,40,30); Assert(s.Box==box,"reverse");
                Draw(s,120,60,130,80); Assert(s.Box==new Rectangle(50,50,200,100),"move");
                Draw(s,249,149,259,154); Assert(s.Box==new Rectangle(50,50,210,105),"resize");
                Draw(s,120,80,-400,-400); Assert(s.Box.Location==Point.Empty,"clamp");
                s.Begin(new Point(0,0)); s.Drag(new Point(20,30)); s.CancelDrag();
                Assert(s.Box.Location==Point.Empty,"lost capture");
                s=new Selection(size);
                Draw(s,0,0,319,179); Assert(s.Box==new Rectangle(Point.Empty,size),"screen edges");
                s=new Selection(size); Draw(s,40,30,239,129);
                Draw(s,239,129,319,179);
                Assert(s.Box.Right==320 && s.Box.Bottom==180,"resize to last pixel");
                for(int i=1;i<=10;i++) {
                    if(i==3 || i==7) continue;
                    s=new Selection(size); Draw(s,40,30,239,129);
                    int x=(i&1)!=0?40:(i&2)!=0?239:140;
                    int y=(i&4)!=0?30:(i&8)!=0?129:80;
                    Assert(s.Hit(new Point(x,y))==i,"handle "+i);
                    Draw(s,x,y,x+10,y+10);
                    Assert(s.Box==Rectangle.FromLTRB((i&1)!=0?50:40,(i&4)!=0?40:30,
                        (i&2)!=0?250:240,(i&8)!=0?140:130),"edge "+i);
                }
                Size edge=new Size(720,416);
                Rectangle expected=new Rectangle(520,316,200,100);
                s=new Selection(edge);
                s.Begin(new Point(520,316));
                s.Drag(new Point(718,414));
                Assert(s.Box==new Rectangle(520,316,199,99),"one before edge");
                s.End(new Point(719,415));
                Assert(s.Box==expected,"edge");
                s=new Selection(edge); Draw(s,719,415,520,316);
                Assert(s.Box==expected,"reverse edge");
                s=new Selection(edge); Draw(s,459,257,260,158);
                Assert(s.Box==new Rectangle(260,158,200,100),"orange grid");
                for(int x=698;x<=702;x++) for(int y=398;y<=402;y++) {
                    s=new Selection(edge); Draw(s,520,316,700,400);
                    Draw(s,x,y,719,415);
                    Assert(s.Box==expected,"marker "+x+","+y);
                }
                Rectangle monitor=new Rectangle(0,0,3072,1728);
                foreach(int height in new int[]{1728,1720}) {
                    Rectangle stripe=new Rectangle(100,0,200,height);
                    Rectangle badge=PlaceBadge(stripe,monitor,96,25);
                    Assert(monitor.Contains(badge) && !stripe.IntersectsWith(badge),"side badge");
                }
                using(Bitmap source=new Bitmap(320,180))
                using(Bitmap output=new Bitmap(320,180)) {
                    using(Graphics g=Graphics.FromImage(source)) {
                        g.Clear(Color.White); g.FillRectangle(Brushes.Orange,box);
                    }
                    foreach(Screen screen in Screen.AllScreens) {
                        Point origin=screen.Bounds.Location;
                        using(Checks form=new Checks(source,origin)) {
                            IntPtr handle=form.Handle;
                            Assert(form.PointToScreen(box.Location)==new Point(origin.X+40,origin.Y+30),"offset "+origin);
                            Draw(form.State,239,129,40,30);
                            using(Graphics g=Graphics.FromImage(output))
                            using(PaintEventArgs e=new PaintEventArgs(g,form.ClientRectangle)) form.OnPaint(e);
                            Assert(output.GetPixel(100,60).ToArgb()==Color.Orange.ToArgb(),"inside");
                            Assert(output.GetPixel(15,100).R<200,"outside");
                            Assert(source.GetPixel(15,100).R==255,"original");
                            Message m=new Message();
                            Assert(form.ProcessCmdKey(ref m,Keys.Escape) && form.IsDisposed,"escape");
                        }
                        Console.WriteLine("Hidden window: "+screen.Bounds);
                    }
                }
                Rectangle desktop=SystemInformation.VirtualScreen;
                using(Bitmap grid=new Bitmap(desktop.Width,desktop.Height))
                using(Checks form=new Checks(grid,desktop.Location)) {
                    IntPtr handle=form.Handle;
                    Assert(form.RectangleToScreen(form.ClientRectangle)==desktop,"virtual bounds "+form.Bounds+" expected "+desktop);
                    form.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,239,129,0));
                    form.OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,40,30,0));
                    form.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,40,30,0));
                    Assert(form.State.Box==box && !form.State.Active,"mouse path");
                }
                EditorTests(); BackgroundTests(); StyleTests();
                Console.WriteLine("PASS "+passed);
                return 0;
            } catch(Exception e) { Console.Error.WriteLine(e); return 1; }
        }
    }
}
