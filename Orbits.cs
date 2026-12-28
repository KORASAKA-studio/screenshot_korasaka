using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Screenshot {
    internal static class Ink {
        internal static readonly Color Bg=Color.FromArgb(20,21,23), Line=Color.FromArgb(60,61,65),
            Accent=Color.FromArgb(245,91,0), Soft=Color.FromArgb(196,196,198), Hover=Color.FromArgb(48,49,53);
        internal static int RowRadius(int height) {return 7*height/38;}
        internal static void RowText(Graphics g,Control row) {
            int pad=(int)Math.Round(12.0*row.Height/38);
            var area=Rectangle.Inflate(row.ClientRectangle,-pad,0);
            // Optical correction for the leading Cyrillic В and descending у/р.
            if(row is Tile) area.Offset(-1,-1);
            TextRenderer.DrawText(g,row.Text,row.Font,area,row.ForeColor,TextFormatFlags.NoPadding|
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
        }
        internal static GraphicsPath Box(int w,int h,int r) {
            var p=new GraphicsPath();
            int d=r*2;
            p.AddArc(0,0,d,d,180,90); p.AddArc(w-d-1,0,d,d,270,90);
            p.AddArc(w-d-1,h-d-1,d,d,0,90); p.AddArc(0,h-d-1,d,d,90,90);
            p.CloseFigure();return p;
        }
        internal static void Frame(Graphics g,int w,int h,int r,Color fill,Color edge) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Box(w,h,r))
            using(var brush=new SolidBrush(fill))
            using(var pen=new Pen(edge)) {g.FillPath(brush,path);g.DrawPath(pen,path);}
        }
        internal static void Round(Control c,int r) {
            using(var path=Box(c.Width+1,c.Height+1,r)) c.Region=new Region(path);
        }
        internal static void Logo(Graphics g,float x,float y,float scale,double progress) {
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);
            using(var ring=new Pen(Color.White,6)) g.DrawEllipse(ring,-45,-45,90,90);
            using(var sun=new SolidBrush(Color.FromArgb(232,83,0))) g.FillEllipse(sun,-23,-23,46,46);
            double[] start={-45,90,150,210};
            float[] radius={17,11,13,9.5f};
            double t=progress>=1?0:progress*progress*(3-2*progress);
            for(int i=0;i<4;i++) {
                double a=(start[i]+360*(i+1)*t)*Math.PI/180;
                float r=radius[i];
                g.FillEllipse(Brushes.White,45*(float)Math.Cos(a)-r,45*(float)Math.Sin(a)-r,2*r,2*r);
            }
            g.Restore(state);
        }
        internal static string Short(string keys) {return keys.Replace("Print Screen","PrtSc");}
    }

    internal sealed class Tile : Button {
        internal string Glyph="",Hint="";
        bool hover,pressed;
        internal Tile(string title,Rectangle bounds,Action action) {
            Bounds=bounds; Text=title; BackColor=Color.FromArgb(29,30,33);ForeColor=Color.White;
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
            Click+=(s,e)=>action();
            MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left) {pressed=true;Invalidate();}};
            MouseUp+=(s,e)=>{pressed=false;Invalidate();};
            MouseCaptureChanged+=(s,e)=>{if(!Capture){pressed=false;Invalidate();}};
            MouseEnter+=(s,e)=>{hover=true;Invalidate();};
            MouseLeave+=(s,e)=>{hover=false;Invalidate();};
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            // Antialiased edges must blend with the parent, never a previous state.
            g.Clear(Parent==null?Ink.Bg:Parent.BackColor);
            float u=Height/38f;
            bool plain=Glyph=="close";
            Color bg=hover?(BackColor==Color.White?Color.Gainsboro:Ink.Hover):BackColor;
            if(pressed && hover) bg=BackColor==Color.White?Color.Silver:Color.FromArgb(63,64,69);
            Ink.Frame(g,Width,Height,Ink.RowRadius(Height),bg,Focused?Ink.Accent:plain||Glyph=="shot"?bg:Color.FromArgb(94,94,98));
            var area=ClientRectangle;
            var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding;
            if(Glyph=="reset") {Ink.RowText(g,this);return;}
            else if(Glyph=="shot"||Glyph=="settings"||Glyph=="exit") {
                int pad=(int)(37*u);
                area.X=pad;area.Width-=pad;
                var state=g.Save();
                g.TranslateTransform(19*u,Height/2f);g.ScaleTransform(u,u);
                using(var p=new Pen(Glyph=="shot"?Ink.Accent:Ink.Soft,1.4f)) {
                    if(Glyph=="shot") {
                        foreach(int a in new[]{-1,1}) foreach(int b in new[]{-1,1})
                            g.DrawLines(p,new[]{new Point(a*3,b*7),new Point(a*7,b*7),new Point(a*7,b*3)});
                        g.FillEllipse(p.Brush,-2,-2,4,4);
                    } else if(Glyph=="exit") {g.DrawArc(p,-6,-6,12,12,-55,290);g.DrawLine(p,0,-9,0,0);}
                    else foreach(int a in new[]{-1,1}) {
                        g.DrawLine(p,-7,4*a,7,4*a);
                        g.DrawEllipse(p,-3*a-2,4*a-2,4,4);
                    }
                }
                g.Restore(state);
                if(Hint.Length>0) {
                    var hint=Ink.Short(Hint).Replace(" + ","+");
                    using(var small=new Font(Font.FontFamily,9)) {
                        int w=TextRenderer.MeasureText(hint,small).Width;
                        TextRenderer.DrawText(g,hint,small,new Rectangle(Width-w-(int)(8*u),0,w,Height),Ink.Accent,flags|TextFormatFlags.Right);
                        area.Width-=w+(int)(12*u);
                    }
                }
            } else flags|=TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(g,Text,Font,area,Enabled?ForeColor:Color.Gray,flags|TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class TrayMenu : ContextMenuStrip {
        // ContextMenuStrip reserves an inset even with both margins off.
        sealed class FlushHost : ToolStripControlHost {
            internal FlushHost(Control child):base(child) {}
            protected override void SetBounds(Rectangle bounds) {
                bounds.Location=Point.Empty;
                base.SetBounds(bounds);
            }
        }
        internal readonly Panel Card=new Panel{BackColor=Ink.Bg,Size=new Size(294,149)};
        readonly Tile[] actions;
        int selected;
        internal string Shortcut {
            get{return actions[0].Hint;}
            set{actions[0].Hint=value;actions[0].Invalidate();}
        }
        internal TrayMenu(Action capture,Action settings,Action quit) {
            ShowImageMargin=ShowCheckMargin=false;
            LayoutStyle=ToolStripLayoutStyle.Flow;AutoSize=false;Padding=Margin=Padding.Empty;BackColor=Ink.Bg;
            Card.Font=new Font("Segoe UI",10);
            actions=new[]{
                new Tile("Сделать снимок",new Rectangle(10,46,274,42),()=>{Close();capture();}){Glyph="shot",BackColor=Ink.Hover},
                new Tile("Настройки…",new Rectangle(10,97,151,41),()=>{Close();settings();}){Glyph="settings",BackColor=Ink.Bg},
                new Tile("Выход",new Rectangle(169,97,115,41),()=>{Close();quit();}){Glyph="exit",BackColor=Ink.Bg,ForeColor=Ink.Soft}
            };
            Card.Controls.AddRange(actions);
            Card.Paint+=(s,e)=>{
                var g=e.Graphics;
                float scale=Card.Width/294f;
                Ink.Frame(g,Card.Width,Card.Height,(int)(14*scale),Ink.Bg,Color.DimGray);
                Ink.Logo(g,31*scale,18*scale,.18f*scale,0);
                TextRenderer.DrawText(g,"Screenshot",Card.Font,new Rectangle((int)(49*scale),0,Card.Width/2,(int)(36*scale)),Color.White,TextFormatFlags.VerticalCenter);
                using(var pen=new Pen(Ink.Line)) g.DrawLine(pen,14*scale,36*scale,280*scale,36*scale);
            };
            using(var g=Card.CreateGraphics()) Card.Scale(new SizeF(g.DpiX/96,g.DpiY/96));
            var host=new FlushHost(Card){AutoSize=false,Size=Card.Size,Margin=Padding.Empty,Padding=Padding.Empty};
            Items.Add(host);Padding=Padding.Empty;
            Size=Card.Size;
            Ink.Round(this,14*Width/294);
            Opened+=(s,e)=>{selected=-1;};
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(key==Keys.Escape){Close();return true;}
            if(key==Keys.Down||key==Keys.Right||key==Keys.Tab||key==Keys.Up||key==Keys.Left||key==(Keys.Shift|Keys.Tab)) {
                bool forward=key==Keys.Down||key==Keys.Right||key==Keys.Tab;
                selected=selected<0?(forward?0:2):(selected+(forward?1:2))%3;
                actions[selected].Focus();return true;
            }
            if(key==Keys.Enter && selected>=0){actions[selected].PerformClick();return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
    }
}
