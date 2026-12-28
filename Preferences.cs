using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace Screenshot {
    internal sealed class Switch : CheckBox {
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(Ink.Bg);
            float u=Width/90f;
            TextRenderer.DrawText(g,Checked?"Вкл.":"Выкл.",Font,new Rectangle(0,0,(int)(43*u),Height),
                Enabled?Ink.Soft:Color.Gray,TextFormatFlags.VerticalCenter|TextFormatFlags.Right);
            g.TranslateTransform(49*u,Height/2f-11*u);
            Ink.Frame(g,(int)(40*u),(int)(22*u),(int)(10*u),Checked?Ink.Accent:Ink.Hover,Focused?Ink.Accent:Color.Gray);
            g.FillEllipse(Enabled?Brushes.White:Brushes.Gray,(Checked?21:4)*u,4*u,14*u,14*u);
        }
    }

    internal sealed class ShortcutField : Label {
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(Parent.BackColor);
            Ink.Frame(e.Graphics,Width,Height,Ink.RowRadius(Height),BackColor,Color.FromArgb(86,87,91));
            Ink.RowText(e.Graphics,this);
        }
    }

    internal sealed class Preferences : Form {
        readonly Tile reset;
        readonly Binding binding;
        readonly Label display,notice;
        readonly CheckBox startup;
        readonly Button save,edit;
        readonly Startup launch;
        bool transfer;
        readonly Timer poll=new Timer{Interval=16},motion=new Timer{Interval=25};
        readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
        internal bool Recording {get;private set;}
        internal Keys Candidate {get;private set;}
        internal bool Animating {get{return motion.Enabled;}}
        internal Preferences(Binding current):this(current,new Startup(),SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast) {}
        internal Preferences(Binding current,Startup state,bool animate) {
            binding=current;
            launch=state;
            bool enabled=false;
            string issue=null;
            try {enabled=launch.Load();}
            catch(Exception e) {issue=e.Message;}
            bool other=issue==null && launch.Other;
            int extra=other?48:0;
            Candidate=current.Choice;
            SuspendLayout();
            Text="Настройки Screenshot";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font=new Font("Segoe UI",10);
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.None;
            DoubleBuffered=true;
            MaximizeBox=MinimizeBox=false;
            BackColor=Ink.Bg;
            ForeColor=Color.White;
            ClientSize=new Size(590,373+extra);
            Caption("Screenshot",4,205,168,32,14,true,true);
            Caption("KORASAKA Studio",4,238,168,23,9.5f,false,true).ForeColor=Ink.Soft;
            Caption("Настройки",199,13,310,47,19,true,false);
            var close=AddButton("×",540,13,38,38,Close);
            close.TabIndex=100;close.Glyph="close";close.BackColor=Ink.Bg;close.AccessibleName="Закрыть";
            close.Font=new Font(Font.FontFamily,15);
            Caption("Горячая клавиша",200,78,350,29,12,false,false);
            const int left=202, top=114, width=237, height=38, gap=8;
            display=new ShortcutField{Font=Font,AutoSize=false,Bounds=new Rectangle(left,top,width,height),
                BackColor=Color.FromArgb(15,16,18),AccessibleName="Горячая клавиша"};
            Controls.Add(display);
            edit=AddButton("Изменить",450,top,113,height,BeginRecording);
            reset=AddButton("Вернуть Ctrl + Shift + S",left,top+height+gap,width,height,()=>Record(Binding.Default));
            reset.Glyph="reset";reset.ForeColor=Ink.Accent;
            Caption("Запуск с Windows",200,219,260,28,12,false,false);
            var detail=Caption("В фоне, без снимка экрана",200,249,270,20,10,false,false);detail.ForeColor=Ink.Soft;
            startup=new Switch{Bounds=new Rectangle(473,218,90,40),AccessibleName="Запускать при входе в Windows"};
            Controls.Add(startup);
            startup.Checked=enabled;
            startup.Enabled=issue==null;
            if(issue!=null) detail.Text="Автозапуск недоступен";
            if(other) {
                Tile move=null;
                Action refresh=()=>{
                    move.Enabled=startup.Checked;
                    move.Text=transfer?"Отменить перенос":"Запускать эту версию";
                    detail.Text=!startup.Checked?"Запуск отключится при сохранении":
                        transfer?"Выбрана эта копия. Сохраните выбор":"Включена другая копия Screenshot";
                };
                move=AddButton("",left,276,width,height,()=>{transfer=!transfer;refresh();});
                startup.CheckedChanged+=(s,e)=>{transfer=false;refresh();};
                refresh();
            }
            notice=Caption("",200,271+extra,365,38,9,false,false);
            AddButton("Отмена",349,310+extra,86,38,Close);
            save=AddButton("Сохранить",447,310+extra,116,38,Apply);
            save.BackColor=Color.White;
            save.ForeColor=Ink.Bg;
            motion.Tick+=(s,e)=>{
                if(clock.ElapsedMilliseconds>=14000) {motion.Stop();clock.Stop();}
                Invalidate(new Rectangle(0,0,Width*175/590,Height*200/373));
            };
            Shown+=(s,e)=>{if(animate) {clock.Start();motion.Start();}};
            poll.Tick+=(s,e)=>PollReserved();
            Deactivate+=(s,e)=>{if(Recording) Record(Candidate);};
            Record(Candidate);
            if(issue!=null) Warn(issue);

            ResumeLayout(true);
            Ink.Round(this,14*Width/590);
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            var g=e.Graphics;
            float u=ClientSize.Width/590f;
            Ink.Frame(g,Width,Height,(int)(14*u),Ink.Bg,Color.DimGray);
            g.ScaleTransform(u,u);
            Ink.Logo(g,88,122,1,clock.Elapsed.TotalSeconds/14);
            using(var pen=new Pen(Ink.Line)) {
                g.DrawLine(pen,176,1,176,ClientSize.Height/u-1);
                g.ResetTransform();
                int divider=reset.Bottom+(reset.Top-display.Bottom);
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.None;
                g.DrawLine(pen,display.Left,divider,edit.Right-1,divider);
            }


        }
        protected override void OnSizeChanged(EventArgs e) {
            base.OnSizeChanged(e);
            if(Width>=295 && Height>=180) Ink.Round(this,14*Width/590);
        }
        void DragWindow(object sender,MouseEventArgs e) {
            if(e.Button!=MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);
        }
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr w,IntPtr l);
        protected override void OnMouseDown(MouseEventArgs e) {base.OnMouseDown(e);DragWindow(this,e);}
        Label Caption(string text,int x,int y,int w,int h,float size,bool bold,bool center) {
            var label=new Label{Font=new Font(Font.FontFamily,size,bold?FontStyle.Bold:FontStyle.Regular),AutoSize=false,Text=text,
                Bounds=new Rectangle(x,y,w,h),TextAlign=center?ContentAlignment.MiddleCenter:ContentAlignment.MiddleLeft};
            label.MouseDown+=DragWindow;
            Controls.Add(label);
            return label;
        }
        Tile AddButton(string text,int x,int y,int width,int h,Action run) {
            var b=new Tile(text,new Rectangle(x,y,width,h),run);
            Controls.Add(b);
            return b;
        }
        void Warn(string message) {notice.ForeColor=Color.LightSalmon;notice.Text=message;}
        internal void BeginRecording() {
            Recording=true;
            save.Enabled=false;
            display.Text="Нажмите сочетание…";
            notice.ForeColor=Ink.Soft;
            notice.Text="Esc отменит ввод. PrtSc, F1–F24 кроме F2 и F12 или Ctrl / Alt с буквой или цифрой.";
            poll.Start();
        }
        // Some registered shortcuts and Print Screen never produce a form KeyDown.
        // Only check supported keys while this dialog owns focus and is recording.
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        void PollReserved() {
            if(!Recording || !ContainsFocus) return;
            for(int i=44;i<=135;i++) {
                Keys key=(Keys)i|ModifierKeys;
                if(Binding.Valid(key) && GetAsyncKeyState(i)<0) {Record(key);break;}
            }
        }
        internal void Record(Keys key) {
            if((key&Keys.KeyCode)==Keys.Escape) key=Candidate;
            if(!Binding.Valid(key)) {Warn("Недоступно. F2, Ctrl+C, Ctrl+S и Ctrl+Z нужны редактору. Попробуйте Ctrl + Shift + S.");return;}
            poll.Stop();
            Recording=false;
            save.Enabled=true;
            Candidate=key;
            display.Text=Ink.Short(Binding.Label(key));
            notice.ForeColor=Ink.Soft;
            notice.Text=key!=binding.Choice?"Сейчас работает: "+binding.Current:"";
            if(!startup.Enabled && key==binding.Choice) Warn("Проверьте запись автозапуска Windows.");
            if(!binding.Active) Warn(Binding.Label(binding.Choice)+" недоступна. Снимок доступен из меню.");
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(Recording) {
                Keys k=key&Keys.KeyCode;
                if(k!=Keys.ControlKey && k!=Keys.ShiftKey && k!=Keys.Menu) Record(key);
                return true;
            }
            if(key==Keys.Escape) {Close();return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        void Apply() {
            string target=startup.Enabled?launch.Target(startup.Checked,transfer):launch.Initial;
            bool update=target!=launch.Initial;
            if(update && !binding.Active && Candidate==binding.Choice) {
                try {launch.Commit(target);Close();}
                catch(Exception e) {Warn(e.Message);}
                return;
            }
            string error=binding.Apply(Candidate,()=>{if(update) launch.Commit(target);},
                ()=>{if(update) launch.Restore(target);});
            if(error==null) Close();
            else {Warn(error); edit.Focus();}
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {poll.Dispose();motion.Dispose();}
            base.Dispose(disposing);
        }
    }
}
