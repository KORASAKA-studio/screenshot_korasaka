using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Screenshot {
    internal static class Startup {
        const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name="Korasaka.Screenshot";
        internal static string Command { get {return "\""+Application.ExecutablePath+"\" --background";} }
        internal static bool Read() {
            using(var key=Registry.CurrentUser.OpenSubKey(Run)) {
                object value=key==null?null:key.GetValue(Name);
                if(value==null) return false;
                if(!String.Equals(value as string,Command,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Запись запуска указывает на другой файл.");
                return true;
            }
        }
        internal static void Write(bool enabled) {
            if(Read()==enabled) return;
            if(enabled && Command.Length>260) throw new IOException("Слишком длинный путь к программе.");
            using(var key=Registry.CurrentUser.CreateSubKey(Run)) {
                if(enabled) key.SetValue(Name,Command,RegistryValueKind.String);
                else key.DeleteValue(Name,false);
            }
        }
    }

    internal sealed class Binding : NativeWindow, IDisposable {
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool RegisterHotKey(IntPtr window,int id,int mods,int key);
        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr window,int id);
        internal const Keys Default=Keys.Control|Keys.Shift|Keys.S;
        internal Keys Choice=Default;
        internal bool Active {get{return id!=0;}}
        internal string Current {get{return Active?Label(Choice):"не назначена";}}
        internal event Action Trigger;
        int id;
        readonly string file;
        internal static bool Valid(Keys keys) {
            Keys k=keys&Keys.KeyCode;
            if((keys&~(Keys.Control|Keys.Shift|Keys.Alt|Keys.KeyCode))!=0) return false;
            if(keys==(Keys.Control|Keys.C) || keys==(Keys.Control|Keys.S) || keys==(Keys.Control|Keys.Z) || keys==Keys.F2) return false;
            if(k==Keys.PrintScreen || (k>=Keys.F1 && k<=Keys.F24 && k!=Keys.F12)) return true;
            return (keys&(Keys.Control|Keys.Alt))!=0 &&
                ((k>=Keys.A && k<=Keys.Z)||(k>=Keys.D0 && k<=Keys.D9)||(k>=Keys.NumPad0 && k<=Keys.NumPad9));
        }
        internal static string Label(Keys keys) {
            Keys k=keys&Keys.KeyCode;
            return ((keys&Keys.Control)!=0?"Ctrl + ":"")+((keys&Keys.Alt)!=0?"Alt + ":"")+
                ((keys&Keys.Shift)!=0?"Shift + ":"")+(k==Keys.PrintScreen?"Print Screen":
                (k>=Keys.D0 && k<=Keys.D9)?((int)k-48).ToString():k.ToString());
        }
        internal Binding(string path) {
            file=path;
            int value;
            try {
                if(File.Exists(path) && Int32.TryParse(File.ReadAllText(path),out value) && Valid((Keys)value))
                    Choice=(Keys)value;
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            CreateHandle(new CreateParams{Parent=new IntPtr(-3)});
            if(Register(1,Choice)) id=1;
        }
        bool Register(int slot,Keys keys) {
            int mods=0x4000 | ((keys&Keys.Alt)!=0?1:0) | ((keys&Keys.Control)!=0?2:0) | ((keys&Keys.Shift)!=0?4:0);
            return RegisterHotKey(Handle,slot,mods,(int)(keys&Keys.KeyCode));
        }
        // Keep the live slot until the replacement and both settings are committed.
        internal string Apply(Keys keys,Action change,Action rollback) {
            if(!Valid(keys)) return "Выберите F1–F24 (кроме F2 и F12), Print Screen или сочетание с Ctrl / Alt.";
            bool swap=!Active || keys!=Choice;
            int next=id==1?2:1;
            if(swap && !Register(next,keys))
                return Label(keys)+" занята или недоступна. "+(Active?"По-прежнему работает "+Current:"Используйте меню значка.");
            string temp=null;
            bool changed=false;
            try {
                if(swap) {
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    temp=file+"."+Guid.NewGuid().ToString("N");
                    File.WriteAllText(temp,((int)keys).ToString());
                }
                change();
                changed=true;
                if(swap) {
                    if(File.Exists(file)) File.Replace(temp,file,null);
                    else File.Move(temp,file);
                    if(Active) UnregisterHotKey(Handle,id);
                    id=next;
                    Choice=keys;
                }
                return null;
            } catch(Exception e) {
                if(swap) UnregisterHotKey(Handle,next);
                if(changed) try {rollback();} catch(Exception) {return "Проверьте автозапуск. Не удалось отменить изменение.";}
                return "Не удалось сохранить. "+e.Message;
            } finally {
                if(temp!=null && File.Exists(temp)) try {File.Delete(temp);} catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x312 && Active && m.WParam.ToInt32()==id) {
                if(Trigger!=null) Trigger();
                return;
            }
            base.WndProc(ref m);
        }
        public void Dispose() {
            if(Active) UnregisterHotKey(Handle,id);
            id=0;
            DestroyHandle();
        }
    }

    internal sealed class Tray : ApplicationContext {
        readonly Binding binding;
        internal Tray():this(new Binding(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Korasaka","Screenshot","hotkey.txt")),()=>Program.Capture(false),true) {}
        readonly ContextMenuStrip menu=new ContextMenuStrip();
        readonly ToolStripMenuItem shot=new ToolStripMenuItem("Сделать снимок");
        readonly NotifyIcon icon=new NotifyIcon();
        readonly Timer delay=new Timer{Interval=160};
        Preferences settings;
        bool busy;
        internal Tray(Binding keys,Action capture,bool visible) {
            binding=keys;
            menu.ShowImageMargin=false;
            menu.Renderer=new DarkMenu();
            menu.BackColor=Preferences.Surface;
            menu.Items.Add(shot);
            shot.Click+=(s,e)=>Request();
            menu.Items.Add("Настройки…",null,(s,e)=>Configure());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Выход",null,(s,e)=>ExitThread());
            foreach(ToolStripItem item in menu.Items) {
                item.ForeColor=Color.White;
                if(item is ToolStripMenuItem) item.Padding=new Padding(10,8,10,8);
            }
            icon.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            icon.ContextMenuStrip=menu;
            RefreshLabel();
            binding.Trigger+=Request;
            delay.Tick+=(s,e)=>{
                delay.Stop();
                try {capture();}
                finally {
                    busy=false;
                    if(settings!=null && !settings.IsDisposed) settings.Show();
                }
            };
            icon.Visible=visible;
            if(visible && !binding.Active) icon.ShowBalloonTip(5000,"Screenshot",Binding.Label(binding.Choice)+" недоступна. Откройте настройки.",ToolTipIcon.Warning);
        }
        void RefreshLabel() {
            shot.ShortcutKeyDisplayString=binding.Current;
            icon.Text="Screenshot · "+binding.Current;
        }
        internal string Shortcut {get{return shot.ShortcutKeyDisplayString;}}
        internal void Request() {
            if(busy) return;
            if(settings!=null) {
                if(settings.Recording) {settings.Record(binding.Choice);return;}
                settings.Hide();
            }
            menu.Close();
            busy=true;
            delay.Start();
        }
        void Configure() {
            if(busy) return;
            if(settings!=null) {settings.Activate();return;}
            settings=new Preferences(binding);
            settings.FormClosed+=(s,e)=>{settings=null;RefreshLabel();};
            settings.Show();
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {
                if(settings!=null) settings.Dispose();
                delay.Dispose();
                binding.Dispose();
                icon.Visible=false;
                var image=icon.Icon;
                icon.Dispose();
                if(image!=null) image.Dispose();
                menu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
