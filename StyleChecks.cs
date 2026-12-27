using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Screenshot {
    internal partial class Checks {
        void Wheel(int delta) {
            OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,180,180,delta));
        }
        int Painted() {
            int pixels=0;
            using(Bitmap output=Render())
                for(int y=0;y<output.Height;y++)
                    for(int x=0;x<output.Width;x++)
                        if(output.GetPixel(x,y).B>20) pixels++;
            return pixels;
        }
        static void StyleTests() {
            string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".txt");
            using(var source=new Bitmap(900,600)) try {
                using(Graphics g=Graphics.FromImage(source)) g.Clear(Color.Black);
                using(var first=new Checks(source,Point.Empty,file)) {
                    first.Wheel(120);
                    Assert(first.CurrentSize==0,"no selection");
                    Assert(first.ChooseColor(Color.Lime) && first.ChooseColor(Color.Blue),"replace color");
                }
                for(int i=0;i<4;i++) using(var f=new Checks(source,Point.Empty,file)) {
                    IntPtr handle=f.Handle;
                    Assert(f.InkArgb==Color.Blue.ToArgb(),"restore ink");
                    f.Stroke(100,100,599,399);
                    f.Pick(i);
                    int start=i==3?24:4, step=i==3?2:1;
                    Assert(f.CurrentSize==start,"base size");
                    f.Wheel(60);
                    Assert(f.CurrentSize==start,"half notch");
                    f.Wheel(60);
                    Assert(f.CurrentSize==start+step,"one notch");
                    f.Wheel(-120);
                    Assert(f.CurrentSize==start,"reverse");
                    if(i==3) {
                        f.Stroke(160,160,160,160);
                        f.OnKeyPress(new KeyPressEventArgs('T'));
                    } else {
                        f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,160,160,0));
                        f.OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,340,240,0));
                    }
                    int before=f.Painted();
                    f.Wheel(1200);
                    int after=f.Painted();
                    Assert(before>0 && after>before,"live size "+i);
                    if(i==3) f.Key(Keys.Enter);
                    else f.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,340,240,0));
                    f.Wheel(-120000);
                    Assert(f.CurrentSize==(i==3?8:1) && f.Painted()==after,"min and frozen");
                    f.Wheel(120000);
                    Assert(f.CurrentSize==(i==3?144:48),"max");
                    f.Pick((i+1)%4);
                    Assert(f.CurrentSize==(i==2?24:4),"independent");
                    f.Pick(i);
                    Assert(f.CurrentSize==(i==3?144:48),"remember tool");
                    f.Key(Keys.Control|Keys.Z);
                    Assert(f.Painted()==0,"undo");
                }
                File.WriteAllText(file,"broken");
                using(var invalid=new Checks(source,Point.Empty,file))
                    Assert(invalid.InkArgb==Color.FromArgb(188,32,72).ToArgb(),"invalid fallback");
                Console.WriteLine("PASS color reload, four tools, partial notches, limits, active drafts, independent sizes and frozen marks");
            } finally {File.Delete(file);}
        }
    }
}
