using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Screenshot {
    internal partial class Overlay {
        internal sealed class Corner {
            internal const int MoveButton=9, ButtonCount=10;
            internal Rectangle[] Buttons=new Rectangle[ButtonCount];
            internal Rectangle V,H,Badge;
            internal float Scale;
            internal int X,Y;
            public Corner(Rectangle r,Size size,float scale) {
                Scale=Math.Min(scale,Math.Min(size.Width/132f,size.Height/304f));
                int w=size.Width,h=size.Height;
                bool left=w-r.Right<P(52) && r.Left>w-r.Right;
                bool top=h-r.Bottom<P(52) && r.Top>h-r.Bottom;
                X=left?1:-1; Y=top?1:-1;
                int x=left?r.Left-P(52):r.Right+P(12);
                int y=top?r.Top-P(52):r.Bottom+P(12);
                int l=Math.Max(0,Math.Min(w-P(132),x-(left?0:P(92))));
                if(left && r.Width<P(160)) l=Math.Max(0,Math.Min(l,w-P(184)));
                int t=Math.Max(0,Math.Min(h-P(304),y-(top?0:P(264))));
                x=l+(left?0:P(132)-P(40)); y=t+(top?0:P(304)-P(40));
                V=new Rectangle(x,t,P(40),P(304)); H=new Rectangle(l,y,P(132),P(40));
                Buttons[8]=new Rectangle(x,y,P(40),P(40));
                int[] order={0,MoveButton,1,2,3,4,5};
                for(int i=0;i<order.Length;i++) {
                    int row=(top?52:0)+36*i;
                    Buttons[order[i]]=new Rectangle(x+P(2),t+P(row),P(36),P(row+36)-P(row));
                }
                for(int i=0;i<2;i++) Buttons[6+i]=new Rectangle(l+P((left?52:0)+40*i),y,P(40),P(40));
                int bw=P(r.Width>=1000 || r.Height>=1000?126:104),bh=P(30);
                int bx=Math.Max(0,Math.Min(w-bw,left?r.Right-bw:r.Left));
                int by=Math.Max(0,Math.Min(h-bh,r.Top));
                foreach(Point p in new[]{new Point(bx,r.Top-P(top?47:40)),new Point(bx,r.Bottom+P(10)),
                    new Point(r.Right+P(10),by),new Point(r.Left-bw-P(10),by),new Point(l+H.Width+P(8),y),new Point(l-bw-P(8),y)}) {
                    Rectangle b=new Rectangle(p,new Size(bw,bh));
                    if(new Rectangle(Point.Empty,size).Contains(b) && !b.IntersectsWith(r) && !V.IntersectsWith(b) && !H.IntersectsWith(b)) {Badge=b;break;}
                }
            }
            int P(int n) {return (int)Math.Round(n*Scale);}
            public int Hit(Point p) {
                for(int i=0;i<Corner.ButtonCount;i++) if(Buttons[i].Contains(p)) return i;
                return V.Contains(p)||H.Contains(p)||Badge.Contains(p)?ButtonCount:-1;
            }
        }
        float dpi=1;
        readonly Timer animation=new Timer{Interval=50};
        readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
        internal Corner PanelFor() {return new Corner(State.Box,frame.Size,dpi);}
        void StartLogo() {
            using(Graphics g=CreateGraphics()) dpi=g.DpiX/96f;
            animation.Tick+=delegate {
                if(!State.Active && State.Box.Width>0 && !hidden) {
                    Rectangle b=PanelFor().Badge;
                    if(!b.IsEmpty) Invalidate(b);
                }
            };
            if(SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast) animation.Start();
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {animation.Dispose(); sizeHint.Dispose(); blink.Dispose(); if(blank!=null) {Cursor=Cursors.Default;blank.Dispose();}}
            base.Dispose(disposing);
        }
        static void Panel(Graphics g,Rectangle r,float scale) {
            int d=(int)(16*scale);
            using(var path=new GraphicsPath())
            using(var brush=new SolidBrush(Color.FromArgb(21,22,25))) {
                path.AddArc(r.Left,r.Top,d,d,180,90); path.AddArc(r.Right-d,r.Top,d,d,270,90);
                path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
                path.CloseFigure(); g.FillPath(brush,path);
            }
        }
        void PaintCorner(Graphics g) {
            if(hidden) return;
            Corner c=PanelFor(); float s=c.Scale;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Panel(g,c.V,s); Panel(g,c.H,s);
            for(int i=0;i<Corner.ButtonCount;i++) {
                Rectangle b=c.Buttons[i];
                var saved=g.Save();
                g.TranslateTransform(b.X+b.Width/2f,b.Y+b.Height/2f); g.ScaleTransform(s,s);
                using(var p=new Pen(i==(tool<0?Corner.MoveButton:tool)?Color.FromArgb(255,132,61):Color.White,2)) {
                    p.LineJoin=LineJoin.Round; p.StartCap=p.EndCap=LineCap.Round;
                    if(i==tool && sizeHint.Enabled) {
                        using(var font=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel))
                        using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                            g.DrawString(hintValue.ToString(),font,Brushes.Orange,new PointF(0,0),format);
                    } else switch(i) {
                        case 0:g.DrawPolygon(p,new[]{new Point(-10,10),new Point(-8,4),new Point(4,-11),new Point(11,-5),new Point(-1,9)});
                            g.DrawLine(p,-5,0,3,6);break;
                        case Corner.MoveButton:
                            for(int arm=0;arm<4;arm++) {
                                g.DrawLine(p,0,0,0,-11);
                                g.DrawLines(p,new[]{new Point(-4,-7),new Point(0,-11),new Point(4,-7)});
                                g.RotateTransform(90);
                            }
                            break;
                        case 1:g.DrawLine(p,-9,9,9,-9);g.DrawLine(p,-4,-9,9,-9);g.DrawLine(p,9,-9,9,4);break;
                        case 2:g.DrawRectangle(p,-10,-8,20,16);break;
                        case 3:g.DrawLine(p,-9,-9,9,-9);g.DrawLine(p,0,-9,0,9);g.DrawLine(p,-5,9,5,9);break;
                        case 4:using(var brush=new SolidBrush(ink))g.FillEllipse(brush,-9,-9,18,18);g.DrawEllipse(p,-9,-9,18,18);break;
                        case 5:g.DrawLine(p,-10,-3,-4,-9);g.DrawLine(p,-10,-3,-4,3);
                            g.DrawBezier(p,-10,-3,6,-3,11,-4,9,8);break;
                        case 6:g.DrawRectangle(p,-10,-5,14,15);g.DrawLine(p,-5,-10,10,-10);g.DrawLine(p,10,-10,10,5);break;
                        case 7:g.DrawRectangle(p,-10,-10,20,20);g.DrawRectangle(p,-5,-10,10,7);g.DrawRectangle(p,-5,2,10,8);break;
                        case 8:g.DrawLine(p,-7,-7,7,7);g.DrawLine(p,-7,7,7,-7);
                            g.DrawLine(Pens.Gray,19*c.X,-11,19*c.X,11);g.DrawLine(Pens.Gray,-11,19*c.Y,11,19*c.Y);break;
                    }
                }
                g.Restore(saved);
            }
            if(c.Badge.IsEmpty) return;
            Panel(g,c.Badge,s);
            var state=g.Save();
            g.TranslateTransform(c.Badge.X+16*s,c.Badge.Y+15*s);g.ScaleTransform(s,s);
            g.DrawEllipse(Pens.White,-7.5f,-7.5f,15,15);g.FillEllipse(Brushes.OrangeRed,-4,-4,8,8);
            double f=animation.Enabled?Math.Min(1,(clock.Elapsed.TotalSeconds%14)/11.2):0;
            for(int i=0;i<4;i++) {
                double a=new[]{-45,150,90,-150}[i]*Math.PI/180+(i+1)*Math.PI*(1-Math.Cos(f*Math.PI));
                float radius=2.8f-.42f*i;
                g.FillEllipse(Brushes.White,(float)Math.Cos(a)*7.5f-radius,(float)Math.Sin(a)*7.5f-radius,2*radius,2*radius);
            }
            using(var font=new Font("Segoe UI",13,FontStyle.Bold,GraphicsUnit.Pixel))
                g.DrawString(State.Box.Width+" × "+State.Box.Height,font,Brushes.White,13,-9);
            g.Restore(state);
        }
    }
}
