using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace Screenshot {
    internal sealed class DarkMenu : ToolStripProfessionalRenderer {
        internal DarkMenu() {RoundedEdges=false;}
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {e.Graphics.Clear(Preferences.Surface);}
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
            if(e.Item.Selected) e.Graphics.FillRectangle(Brushes.DarkSlateGray,new Rectangle(Point.Empty,e.Item.Size));
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
            e.TextColor=Color.White;
            base.OnRenderItemText(e);
        }
    }

    internal sealed class Preferences : Form {
        internal static readonly Color Surface=Color.FromArgb(21,22,25);
        static readonly Color muted=Color.FromArgb(190,196,205),button=Color.FromArgb(52,55,61);
        readonly Binding binding;
        readonly Label display,notice;
        readonly CheckBox startup;
        readonly Button save,edit;
        readonly bool initial;
        readonly Timer poll=new Timer{Interval=16};
        internal bool Recording {get;private set;}
        internal Keys Candidate {get;private set;}
        internal Preferences(Binding current) {
            binding=current;
            Candidate=current.Choice;
            SuspendLayout();
            Text="Настройки Screenshot";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font=new Font("Segoe UI",10);
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=false;
            BackColor=Surface;
            ForeColor=Color.White;
            ClientSize=new Size(554,323);
            Caption("Запускать при входе в Windows",24,18,390,30,true);
            Caption("Программа запустится в фоне без снимка.",24,51,400,26,false).ForeColor=muted;
            startup=new CheckBox{Appearance=Appearance.Button,FlatStyle=FlatStyle.Flat,
                Bounds=new Rectangle(432,25,98,38),TextAlign=ContentAlignment.MiddleCenter,
                AccessibleName="Запускать при входе в Windows"};
            startup.FlatAppearance.BorderColor=muted;
            startup.FlatAppearance.CheckedBackColor=Color.DarkGreen;
            startup.CheckedChanged+=(s,e)=>startup.Text=startup.Checked?"Вкл.  ●":"○  Выкл.";
            startup.Text="○  Выкл.";
            Controls.Add(startup);
            Caption("",24,92,506,1,false).BackColor=button;
            Caption("Горячая клавиша для снимка",24,103,480,28,true);
            display=Caption("",24,141,365,40,false);
            display.BackColor=button;
            display.Padding=new Padding(10,0,0,0);
            edit=AddButton("Изменить",410,141,120,BeginRecording);
            notice=Caption("",24,184,506,64,false);
            AddButton("Вернуть по умолчанию",24,259,203,()=>Record(Binding.Default)).ForeColor=Color.Coral;
            AddButton("Отмена",279,259,110,Close);
            save=AddButton("Сохранить",401,259,129,Apply);
            save.BackColor=Color.White;
            save.ForeColor=Surface;
            poll.Tick+=(s,e)=>PollReserved();
            Deactivate+=(s,e)=>{if(Recording) Record(Candidate);};
            Record(Candidate);
            try {initial=startup.Checked=Startup.Read();}
            catch(Exception e) {startup.Enabled=false;Warn(e.Message);}
            ResumeLayout(true);
        }
        Label Caption(string text,int x,int y,int w,int h,bool bold) {
            var label=new Label{Font=Font,AutoSize=false,Text=text,Bounds=new Rectangle(x,y,w,h),TextAlign=ContentAlignment.MiddleLeft};
            if(bold) label.Font=new Font(Font.FontFamily,12,FontStyle.Bold);
            Controls.Add(label);
            return label;
        }
        Button AddButton(string text,int x,int y,int width,Action run) {
            var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,Bounds=new Rectangle(x,y,width,40),BackColor=button};
            b.FlatAppearance.BorderSize=0;
            b.Click+=(s,e)=>run();
            Controls.Add(b);
            return b;
        }
        void Warn(string message) {notice.ForeColor=Color.LightSalmon;notice.Text=message;}
        internal void BeginRecording() {
            Recording=true;
            save.Enabled=false;
            display.Text="Нажмите клавишу или сочетание";
            notice.ForeColor=muted;
            notice.Text="Esc отменит ввод без снимка. Можно выбрать Print Screen, F1–F24 кроме F2 и F12 или Ctrl / Alt с буквой или цифрой.";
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
            display.Text=Binding.Label(key);
            notice.ForeColor=muted;
            notice.Text=key!=binding.Choice?"Сейчас работает: "+binding.Current:"";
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
            bool update=startup.Enabled && startup.Checked!=initial;
            if(update && !binding.Active && Candidate==binding.Choice) {
                try {Startup.Write(startup.Checked);Close();}
                catch(Exception e) {Warn(e.Message);}
                return;
            }
            string error=binding.Apply(Candidate,()=>{if(update) Startup.Write(startup.Checked);},
                ()=>{if(update) Startup.Write(initial);});
            if(error==null) Close();
            else {Warn(error); edit.Focus();}
        }
        protected override void Dispose(bool disposing) {
            if(disposing) poll.Dispose();
            base.Dispose(disposing);
        }
    }
}
