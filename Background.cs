using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Screenshot {
    // Keep an exact snapshot. A hotkey-only save never touches Run.
    internal sealed class Startup {
        const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name="Korasaka.Screenshot";
        const string Tail="\" --background";
        readonly Func<string> read;
        readonly Action<string,string> replace;
        internal readonly string Current;
        internal string Initial {get;private set;}
        internal bool Other {get;private set;}
        internal static string Command {get{return Quote(Application.ExecutablePath);}}
        internal static string Quote(string path) {return "\""+path+Tail;}
        internal Startup():this(Application.ExecutablePath,ReadWindows,ReplaceWindows) {}
        internal Startup(string path,Func<string> read,Action<string,string> replace) {
            Current=Quote(path);this.read=read;this.replace=replace;
        }
        static string ReadValue(RegistryKey key) {
            if(key==null) return null;
            object raw=key.GetValue(Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            if(raw==null) {
                foreach(string n in key.GetValueNames())
                    if(String.Equals(n,Name,StringComparison.OrdinalIgnoreCase)) throw Unknown();
                return null;
            }
            if(!(raw is string) || key.GetValueKind(Name)!=RegistryValueKind.String) throw Unknown();
            return (string)raw;
        }
        static string ReadWindows() {
            using(var key=Registry.CurrentUser.OpenSubKey(Run)) return ReadValue(key);
        }
        static void ReplaceWindows(string expected,string next) {
            using(var key=Registry.CurrentUser.CreateSubKey(Run)) {
                if(ReadValue(key)!=expected) throw Changed();
                if(next==null) key.DeleteValue(Name,true);
                else key.SetValue(Name,next,RegistryValueKind.String);
            }
        }
        static IOException Unknown() {return new IOException("Неизвестная запись запуска. Изменения заблокированы.");}
        static IOException Changed() {return new IOException("Запись изменилась. Откройте настройки заново.");}
        static string Digest(string path) {
            using(var file=File.OpenRead(path))
            using(var sha=System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
        }
        // Never run the stored command. A matching filename alone is insufficient.
        internal bool Known(string command) {
            if(command==null || command.Length<=Tail.Length+1 || command[0]!='"' ||
                !command.EndsWith(Tail,StringComparison.Ordinal)) return false;
            string path=command.Substring(1,command.Length-1-Tail.Length);
            if(path.Length<4 || path[1]!=':' || path[2]!='\\' || path.IndexOf('"')>=0 ||
               path.IndexOf(':',2)>=0 || !path.EndsWith(@"\Screenshot.exe",StringComparison.OrdinalIgnoreCase)) return false;
            try {
                if(Path.GetFullPath(path)!=path || new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed) return false;
                var entry=new FileInfo(path);
                if(!entry.Exists || entry.Length>16777216 || (entry.Attributes&FileAttributes.ReparsePoint)!=0) return false;
                for(var dir=entry.Directory;dir!=null;dir=dir.Parent)
                    if((dir.Attributes&FileAttributes.ReparsePoint)!=0) return false;
                string hash=Digest(path);
                switch(hash) {
                    case "9BA163435B00F9636B931F849723F4A94B9DA437378ADE75F01AD8C7A363335C":
                    case "2D6ABC61516141C87ED03402BCC9D0CE7C7FCEFFE4EC55BF0BF58DFC93D9CD4E":
                    case "20D86DEACE0FAEF6794E6F76ABEA883542617F1C8E77876F33D1EC9B4D5F86EE":
                    case "FF604257791174D6A10394F31E2F36AAA8955E286635D559B98D17DDB7F7FB28":
                        return true;
                    default:return hash==Digest(Application.ExecutablePath);
                }
            } catch(IOException) {return false;}
              catch(UnauthorizedAccessException) {return false;}
              catch(ArgumentException) {return false;}
              catch(NotSupportedException) {return false;}
        }
        internal bool Load() {
            string value=read();
            Other=value!=null && !String.Equals(value,Current,StringComparison.OrdinalIgnoreCase);
            if(Other && !Known(value)) {Other=false;throw Unknown();}
            Initial=value;
            return value!=null;
        }
        internal string Target(bool enabled,bool move) {
            return !enabled?null:Initial==null || (Other && move)?Current:Initial;
        }
        internal void Commit(string target) {
            if(target==Initial) return;
            if(target!=null && (target!=Current || target.Length>260)) throw new IOException("Проверьте путь к программе.");
            if(read()!=Initial || (Other && !Known(Initial))) throw Changed();
            replace(Initial,target);
        }
        internal void Restore(string target) {
            if(target==Initial) return;
            if(read()!=target || (Other && !Known(Initial))) throw Changed();
            replace(target,Initial);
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
        readonly TrayMenu menu;
        readonly NotifyIcon icon=new NotifyIcon();
        readonly Timer delay=new Timer{Interval=160};
        Preferences settings;
        bool busy;
        internal Tray(Binding keys,Action capture,bool visible) {
            binding=keys;
            menu=new TrayMenu(Request,Configure,ExitThread);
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
            menu.Shortcut=binding.Current;
            icon.Text="Screenshot · "+binding.Current;
        }
        internal string Shortcut {get{return menu.Shortcut;}}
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
