using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
namespace Screenshot {
    internal partial class Checks {
        void Stroke(int x,int y,int u,int v) {
            OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,y,0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,(x+u)/2,(y+v)/2,0));
            OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,u,v,0));
        }
        void Pick(int i) {
            var b=PanelFor().Buttons[i];
            int x=b.X+b.Width/2,y=b.Y+b.Height/2;
            Stroke(x,y,x,y);
        }
        void Key(Keys k) {
            Message m=new Message();
            Assert(ProcessCmdKey(ref m,k),"key "+k);
        }
        static void EditorTests() {
            using(var src=new Bitmap(900,600))
            for(int run=0;run<2;run++) using(var f=new Checks(src,Point.Empty)) {
                IntPtr handle=f.Handle;
                f.Stroke(600,400,899,599);
                Rectangle box=f.State.Box;
                Assert(f.Count==0 && f.tool==0,"select without ink");
                f.Stroke(650,450,700,460);
                Assert(f.Count==1 && f.State.Box==box && f.Painted()>0,"first stroke");
                f.Pick(0);
                Assert(f.tool==0,"pencil stays active");
                f.Pick(Corner.MoveButton);
                f.Stroke(710,480,680,450);
                box.Offset(-30,-30);
                Assert(f.State.Box==box && f.Count==1 && f.tool<0,"move without ink");
                f.Stroke(box.Right-1,450,box.Right-11,450);
                Assert(f.State.Box.Width==290 && f.tool<0,"resize");
                f.Pick(0);
                Point a=new Point(710,480);
                Assert(!f.Edit(a,true),"shift bypass");
                f.State.Begin(a);
                f.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,720,490,0));
                Assert(f.State.Box.X==580 && f.tool==0 && f.Count==1,"shift move returns");
                f.Stroke(650,490,700,510);
                Assert(f.Count==2,"resume");
                f.Key(Keys.Control|Keys.Z);
                Assert(f.Count==1,"undo after move");
                f.Pick(Corner.MoveButton);
            }
            foreach(float scale in new[]{1f,1.25f,1.5f})
                foreach(Rectangle r in new[]{new Rectangle(500,400,360,216),new Rectangle(1560,864,360,216),new Rectangle(1856,1040,64,40)}) {
                    Corner c=new Corner(r,new Size(1920,1080),scale);
                    Assert(!c.V.IntersectsWith(r)&&!c.H.IntersectsWith(r),"outside");
                    Assert(!c.Badge.IsEmpty&&!c.Badge.IntersectsWith(c.H)&&!c.Badge.IntersectsWith(c.V),"badge "+scale+" "+r);
                    for(int i=0;i<c.Buttons.Length;i++) {
                        Rectangle b=c.Buttons[i];
                        Assert(c.H.Contains(b)||c.V.Contains(b),"button contained");
                        Assert(c.Hit(new Point(b.X+b.Width/2,b.Y+b.Height/2))==i,"button hit");
                    }
                    Assert(!c.Buttons[0].IntersectsWith(c.Buttons[8]),"separate");
                }
            using(Bitmap source=new Bitmap(720,416))
            using(Bitmap preview=new Bitmap(720,416)) {
                using(Graphics g=Graphics.FromImage(source))
                using(Font f=new Font("Segoe UI",16,FontStyle.Bold,GraphicsUnit.Pixel)) {
                    g.Clear(Color.FromArgb(224,231,242));
                    g.FillRectangle(Brushes.White,330,170,400,300);
                    g.DrawString("Export image",f,Brushes.MidnightBlue,384,222);
                    g.FillRectangle(Brushes.AliceBlue,384,264,312,44);
                    g.DrawString("PNG      /      360 × 216",f,Brushes.MidnightBlue,396,275);
                    g.FillRectangle(Brushes.RoyalBlue,578,350,118,44);
                    g.DrawString("Apply",f,Brushes.White,614,361);
                }
                foreach(Point start in new[]{new Point(180,100),new Point(656,376),new Point(360,200)})
                using(Checks form=new Checks(source,Point.Empty)) {
                    IntPtr handle=form.Handle;
                    int x=start.X,y=start.Y;
                    form.Stroke(x,y,Math.Min(719,x+359),Math.Min(415,y+215));
                    form.Pick(0);Assert(form.tool==0&&!form.IsDisposed,"marker");
                    form.Stroke(x+10,y+10,x+40,y+10);form.Stroke(x+10,y+24,x+40,y+24);
                    form.Key(Keys.Control|Keys.Z);
                    using(var result=form.Render()) {
                        Assert(result.GetPixel(20,10).G==32 && result.GetPixel(20,24).G!=32,"undo stroke");
                    }
                    if(x!=360) { form.Pick(8); Assert(form.IsDisposed,"close");continue;}
                    form.Key(Keys.Control|Keys.Z);
                    form.Pick(1);form.Stroke(490,356,578,371);
                    using(var result=form.Render()) Assert(result.GetPixel(218,171).G==32,"arrow tip");
                    form.Pick(3);form.Stroke(398,336,398,336);
                    foreach(char ch in "Здесь") form.OnKeyPress(new KeyPressEventArgs(ch));
                    form.Key(Keys.Enter);
                    form.Pick(2);form.Stroke(380,260,700,315);
                    Assert(form.Count==3,"rectangle");form.Key(Keys.Control|Keys.Z);
                    Assert(form.Count==2,"undo rectangle");
                    using(Graphics g=Graphics.FromImage(preview))
                    using(var e=new PaintEventArgs(g,form.ClientRectangle)) form.OnPaint(e);
                    preview.Save("Editor.png",ImageFormat.Png);
                    form.SavePng=b=>b.Save("Result.png",ImageFormat.Png);
                    form.Key(Keys.Control|Keys.S);
                    Assert(form.IsDisposed,"saved");
                }
                using(var second=new Checks(source,Point.Empty))
                using(var png=new Bitmap("Result.png")) {
                    IntPtr handle=second.Handle;
                    second.Stroke(719,415,360,200);
                    second.Pick(1);second.Stroke(490,356,578,371);
                    second.Pick(3);second.Stroke(398,336,398,336);
                    foreach(char ch in "Здесь") second.OnKeyPress(new KeyPressEventArgs(ch));
                    bool same=false;
                    second.CopyImage=b=>{
                        same=b.Size==png.Size && b.Size==new Size(360,216);
                        int glyphs=0;
                        for(int y=0;y<216;y++) for(int x=0;x<360;x++) {
                            Color pixel=b.GetPixel(x,y);
                            if(pixel.ToArgb()!=png.GetPixel(x,y).ToArgb()) same=false;
                            if(x<120 && y>130 && pixel.G==32) glyphs++;
                            if((x==0||x==359||y==0||y==215||y<120) && pixel.ToArgb()!=source.GetPixel(x+360,y+200).ToArgb()) same=false;
                        }
                        same=same && glyphs>40;
                    };
                    second.Key(Keys.Control|Keys.C);
                    Assert(same && second.IsDisposed,"copy pixels and PNG");
                }
            }
        }
    }
}
