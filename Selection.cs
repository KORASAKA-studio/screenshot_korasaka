using System;
using System.Drawing;

namespace Screenshot {
    // All coordinates are local physical pixels. Right and bottom are exclusive.
    internal sealed class Selection {
        public const int Left=1, Right=2, Top=4, Bottom=8, Move=16;
        public Rectangle Box { get; private set; }
        public bool Active { get; private set; }
        readonly Size size;
        Rectangle original;
        Point anchor;
        int mode;
        public bool Creating { get { return Active && mode==0; } }

        public Selection(Size size) { this.size=size; }
        static int Limit(int x,int max) { return Math.Min(max,Math.Max(0,x)); }
        public int Hit(Point p) {
            Rectangle b=Box;
            if (b.Width==0 || b.Height==0 || !Rectangle.Inflate(b,6,6).Contains(p)) return 0;
            int x=Math.Min(5,(b.Width-1)/3), y=Math.Min(5,(b.Height-1)/3);
            int h=p.X<=b.Left+x ? Left : p.X>=b.Right-1-x ? Right : 0;
            int v=p.Y<=b.Top+y ? Top : p.Y>=b.Bottom-1-y ? Bottom : 0;
            return (h|v)!=0 ? h|v : Move;
        }
        public void Begin(Point p) {
            mode=Hit(p); anchor=p; original=Box; Active=true;
            if(mode==0) Box=new Rectangle(p,Size.Empty);
        }
        public void Drag(Point p) {
            if(!Active) return;
            int dx=p.X-anchor.X, dy=p.Y-anchor.Y;
            if(mode==Move) {
                Box=new Rectangle(Limit(original.X+dx,size.Width-original.Width),
                    Limit(original.Y+dy,size.Height-original.Height),original.Width,original.Height);
                return;
            }
            // Both pointer endpoints are pixels. Convert to exclusive bounds once.
            int x=Limit(p.X,size.Width-1), y=Limit(p.Y,size.Height-1);
            int l=original.Left,r=original.Right-1,t=original.Top,b=original.Bottom-1;
            if(mode==0) {
                l=anchor.X; t=anchor.Y; r=x; b=y;
            } else {
                if(dx!=0 && (mode&Left)!=0) l=x;
                if(dx!=0 && (mode&Right)!=0) r=x;
                if(dy!=0 && (mode&Top)!=0) t=y;
                if(dy!=0 && (mode&Bottom)!=0) b=y;
            }
            Box=Rectangle.FromLTRB(Math.Min(l,r),Math.Min(t,b),Math.Max(l,r)+1,Math.Max(t,b)+1);
        }
        public void End(Point p) {
            Drag(p); Active=false;
            if(Box.Width==0 || Box.Height==0) Box=original;
        }
        public void CancelDrag() { if(Active) Box=original; Active=false; }
    }
}
