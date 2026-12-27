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
                    if(i==3) {
                        Assert(f.HintBounds.IsEmpty && f.BeamBox.Height==26,"I beam not circle");
                        using(var screen=new Bitmap(900,600))
                        using(var g=Graphics.FromImage(screen)) {
                            f.OnPaint(new PaintEventArgs(g,f.ClientRectangle));
                            Assert(screen.GetPixel(180,193).R>200 &&
                                screen.GetPixel(177,180).R>200 && screen.GetPixel(177,205).R>200 &&
                                screen.GetPixel(177,193).R<20,"beam bar and caps");
                        }
                    } else {
                    Rectangle hint=f.HintBounds;
                    Assert(hint.Width==start+step && hint.Height==hint.Width && hint.Right==174,"actual size");
                    using(var preview=new Bitmap(900,600))
                    using(var graphics=Graphics.FromImage(preview)) {
                        f.OnPaint(new PaintEventArgs(graphics,f.ClientRectangle));
                        Assert(preview.GetPixel(hint.X+hint.Width/2,hint.Y+hint.Height/2).B>240,"visible preview");
                    }
                    }
                    Assert(f.Painted()==0,"no preview in export");
                    if(i==2) {
                        var wait=System.Diagnostics.Stopwatch.StartNew();
                        while(!f.HintBounds.IsEmpty && wait.ElapsedMilliseconds<1800) {
                            Application.DoEvents();
                            System.Threading.Thread.Sleep(10);
                        }
                        Assert(f.HintBounds.IsEmpty,"preview timeout");
                    }
                    f.Wheel(-120);
                    Assert(f.CurrentSize==start,"reverse");
                    if(i==3) {
                        f.Stroke(160,160,160,160);
                        Assert(f.CaretBox.Location==new Point(160,160) && f.Painted()==0,"empty caret");
                        var timer=System.Diagnostics.Stopwatch.StartNew();
                        while(!f.CaretBox.IsEmpty && timer.ElapsedMilliseconds<1500) {
                            Application.DoEvents(); System.Threading.Thread.Sleep(10);
                        }
                        Assert(f.CaretBox.IsEmpty,"caret blink");
                        f.OnKeyPress(new KeyPressEventArgs('T'));
                        Assert(f.CaretBox.X>160,"advance caret");
                        f.Stroke(163,165,203,205);
                        Assert(f.CaretBox.Y==200,"drag draft");
                        f.Stroke(203,205,163,165);
                    } else {
                        f.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,160,160,0));
                        f.OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,340,240,0));
                    }
                    int before=f.Painted();
                    f.Wheel(1200);
                    int after=f.Painted();
                    Assert(before>0 && after>before,"live size "+i);
                    if(i==3) {
                        f.Key(Keys.Enter);
                        Assert(f.CaretBox.IsEmpty,"commit hides caret");
                        f.Stroke(163,165,303,205);
                        Assert(f.Count==1 && f.Painted()==after,"move committed");
                        using(var output=f.Render()) {
                            int left=output.Width;
                            for(int y=0;y<output.Height;y++)
                                for(int x=0;x<left;x++)
                                    if(output.GetPixel(x,y).B>20) left=x;
                            Assert(left>=199 && left<212,"new location in export");
                        }
                        f.OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,303,205,600));
                        Assert(f.Painted()>after,"grow committed");
                        f.OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,303,205,-600));
                        Assert(f.Painted()==after,"shrink committed");
                    }
                    else f.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,340,240,0));
                    f.Wheel(-120000);
                    Assert(f.CurrentSize==(i==3?8:1) && f.Painted()==after,"min and frozen");
                    f.Wheel(120000);
                    Assert(f.CurrentSize==(i==3?144:48),"max");
                    if(i!=3) foreach(int x in new[]{0,899}) foreach(int y in new[]{0,599}) {
                        f.OnMouseMove(new MouseEventArgs(MouseButtons.None,0,x,y,0));
                        Rectangle edge=f.HintBounds;
                        Assert(f.ClientRectangle.Contains(Rectangle.Inflate(edge,2,2)) &&
                            Math.Abs(edge.X+edge.Width/2-x)<=edge.Width/2+6 &&
                            Math.Abs(edge.Y+edge.Height/2-y)<=edge.Height/2+6,"follow at edges");
                    }
                    f.Pick((i+1)%4);
                    Assert(f.HintBounds.IsEmpty,"hide on switch");
                    Assert(f.CurrentSize==(i==2?24:i==3?48:4),"independent");
                    f.Pick(i);
                    Assert(f.CurrentSize==(i==3?144:48),"remember tool");
                    f.Key(Keys.Control|Keys.Z);
                    Assert(f.Painted()==0,"undo");
                }
                using(var f=new Checks(source,Point.Empty,file)) {
                    IntPtr handle=f.Handle;
                    f.Stroke(100,100,599,399);
                    f.Pick(3);
                    f.Stroke(598,398,598,398);
                    Assert(f.State.Box.Contains(f.CaretBox),"caret inside selection");
                    f.OnKeyPress(new KeyPressEventArgs('X'));
                    Assert(f.Painted()>0,"letter at edge");
                }
                for(int i=0;i<4;i++) using(var f=new Checks(source,Point.Empty,file)) {
                    IntPtr handle=f.Handle;
                    f.Stroke(400,300,439,339);
                    Rectangle crop=f.State.Box;
                    f.Pick(i);
                    Assert(f.CurrentSize==(i==3?144:48),"reload tool "+i);
                    f.Wheel(-120*(i==3?60:42));
                    f.Key(Keys.F2);
                    f.Stroke(60,60,220,i==2?140:60);
                    if(i==3) {f.OnKeyPress(new KeyPressEventArgs('X')); f.Key(Keys.Enter);}
                    Assert(f.Count==1 && f.State.Box==crop && f.Painted()==0,"outside excluded "+i);
                    using(var screen=new Bitmap(900,600))
                    using(var g=Graphics.FromImage(screen)) {
                        f.OnPaint(new PaintEventArgs(g,f.ClientRectangle));
                        bool visible=false;
                        for(int x=60;x<110;x++) for(int y=55;y<94;y++)
                            visible|=screen.GetPixel(x,y).B>150;
                        Assert(visible,"outside visible "+i);
                    }
                    if(i==3) {
                        f.Stroke(64,65,404,305);
                        Assert(f.Painted()>0,"drag text into crop");
                    }
                    f.Key(Keys.Control|Keys.Z);
                    Assert(f.Count==0,"undo outside "+i);
                    if(i==0) {
                        f.Stroke(100,320,800,320);
                        using(var image=f.Render())
                            Assert(image.Size==crop.Size && image.GetPixel(0,20).B>200 &&
                                image.GetPixel(image.Width-1,20).B>200,"cross both edges");
                    }
                }
                using(var f=new Checks(source,Point.Empty,file)) {
                    IntPtr handle=f.Handle;
                    f.Stroke(100,100,599,399);
                    for(int i=0;i<4;i++) {f.Pick(i); Assert(f.CurrentSize==(i==3?24:6),"reload reduced size");}
                }
                Console.WriteLine("PASS persisted sizes, full monitor, outside undo, crop crossing, text drag into crop");
                Console.WriteLine("PASS text beam, blinking caret, draft and committed drag, wheel resize, export, edge");
                File.WriteAllText(file,"broken");
                using(var invalid=new Checks(source,Point.Empty,file))
                    Assert(invalid.InkArgb==Color.FromArgb(188,32,72).ToArgb(),"invalid fallback");
                Console.WriteLine("PASS color reload, four tools, partial notches, limits, active drafts, independent sizes and frozen marks");
            } finally {File.Delete(file); File.Delete(file+".sizes");}
        }
    }
}
