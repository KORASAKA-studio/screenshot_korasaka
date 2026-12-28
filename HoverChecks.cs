using System;
using System.IO;
using System.Reflection;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;

// Exercise the actual shipped assembly without invoking Main or the user's tray.
class HoverChecks : IMessageFilter {
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly string[] names={"×","Отмена","Вернуть Ctrl + Shift + S"};
    static int errors,frame;
    static Form window;
    static Control Find(string name) {
        foreach(Control c in window.Controls) if(c.Text==name) return c;
        throw new Exception(name);
    }
    static void Check(bool ok,string reason) {
        if(!ok) {Console.WriteLine("FAIL "+reason);errors++;}
    }
    static void Hover(Control c,bool on) {
        typeof(Control).GetMethod(on?"OnMouseEnter":"OnMouseLeave",Hidden).Invoke(c,new object[]{EventArgs.Empty});
        c.Update();
    }
    static int Diff(Bitmap a,Bitmap b,Rectangle r) {
        int n=0;
        for(int x=r.Left;x<r.Right;x++) for(int y=r.Top;y<r.Bottom;y++)
            if(a.GetPixel(x,y)!=b.GetPixel(x,y)) n++;
        return n;
    }
    static void Paint(Control c,Bitmap b) {
        using(var g=Graphics.FromImage(b))
        using(var e=new PaintEventArgs(g,c.ClientRectangle))
            c.GetType().GetMethod("OnPaint",Hidden).Invoke(c,new object[]{e});
    }
    static void Repaint(Control c) {
        using(var b=new Bitmap(c.Width,c.Height)) {
            using(var g=Graphics.FromImage(b)) g.Clear(window.BackColor);
            Paint(c,b);
            using(var initial=(Bitmap)b.Clone()) {
                for(int i=1;i<=5;i++) {
                    Hover(c,true);Paint(c,b);
                    Check(Diff(initial,b,c.ClientRectangle)>100,"missing hover");
                    Hover(c,false);Paint(c,b);
                    int n=Diff(initial,b,c.ClientRectangle);
                    if(i==1||i==5) Console.WriteLine("Repaint {0} pass={1} corner={2} whole={3}",c.Text,i,Diff(initial,b,new Rectangle(0,0,10,10)),n);
                    Check(n==0,"residual "+c.Text);
                }
            }
        }
    }
    // Only the test window's own client surface. Never read a screen DC.
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dest,int x,int y,int w,int h,IntPtr src,int a,int b,int rop);
    static Bitmap Snapshot() {
        if(!window.Visible || !window.IsHandleCreated || !window.ContainsFocus) throw new Exception("Test window inactive");
        IntPtr hwnd=window.Handle;
        if(hwnd==IntPtr.Zero) throw new Exception();
        var result=new Bitmap(window.ClientSize.Width,window.ClientSize.Height,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(result)) {
            IntPtr dc=GetDC(hwnd);
            if(dc==IntPtr.Zero) throw new Exception("No client DC");
            try {
                IntPtr dest=g.GetHdc();
                try {if(!BitBlt(dest,0,0,result.Width,result.Height,dc,0,0,0xCC0020)) throw new Exception("Window capture");}
                finally {g.ReleaseHdc(dest);}
            } finally {ReleaseDC(hwnd,dc);}
            g.ExcludeClip(window.Region);
            g.FillRectangle(Brushes.Black,window.ClientRectangle);
        }
        return result;
    }
    static Bitmap Record(int count) {
        Bitmap b=null;
        for(int i=0;i<count;i++) {
            Thread.Sleep(30);Application.DoEvents();
            if(b!=null)b.Dispose();
            b=Snapshot();
            b.Save(Path.Combine("frames",string.Format("{0:D4}.png",frame++)),ImageFormat.Png);
        }
        return b;
    }
    [DllImport("user32.dll",EntryPoint="GetDpiForWindow")] static extern uint Dpi(IntPtr hwnd);
    static void Geometry() {
        var field=Find("Ctrl + Shift + F22");
        var reset=Find(names[2]);
        var edit=Find("Изменить");
        Check(field.Left==reset.Left && field.Size==reset.Size && field.Bottom<reset.Top,"shared column");
        Check(edit.Top==field.Top && edit.Bottom==field.Bottom,"shared row");
        Check(reset.BackColor==edit.BackColor && reset.BackColor!=window.BackColor,"button surface");
        Console.WriteLine("Field {0} Reset {1} Edit {2}",field.Bounds,reset.Bounds,edit.Bounds);
    }
    static void SaveState(string name) {
        window.Update(); Application.DoEvents();
        using(var b=Snapshot()) b.Save(name+".png",ImageFormat.Png);
    }
    static void ExtraStates() {
        foreach(string name in new[]{"Изменить","Сохранить",names[2]}) {
            var c=Find(name);
            Hover(c,true);
            string prefix=name==names[2]?"Reset":name=="Изменить"?"Edit":"Save";
            SaveState(prefix+"Hover");
            var arg=new MouseEventArgs(MouseButtons.Left,1,10,10,0);
            typeof(Control).GetMethod("OnMouseDown",Hidden).Invoke(c,new object[]{arg});
            SaveState(prefix+"Press");
            // Release outside. Never activate Save or change real preferences.
            typeof(Control).GetMethod("OnMouseUp",Hidden).Invoke(c,new object[]{new MouseEventArgs(MouseButtons.Left,1,-1,-1,0)});
            Hover(c,false);
            SaveState(prefix+"Leave");
        }
        ((Button)Find(names[2])).PerformClick();
        Check(Find("Ctrl + Shift + S")!=null,"reset shortcut");
        SaveState("ResetResult");
        Console.WriteLine("PASS reset candidate, no save");
    }
    static void Live() {
        Directory.CreateDirectory("frames");
        window.Show();window.Activate();
        Console.WriteLine("Window {0}, dpi={1}",window.Bounds,Dpi(window.Handle));
        Geometry();
        var edit=Find("Изменить");
        edit.Focus();
        using(var start=Record(8)) {
            Console.WriteLine("Client {0} focus={1}",start.Size,window.ActiveControl.Text);
            foreach(string name in names) {
                var c=Find(name);
                for(int i=1;i<=5;i++) {
                    Hover(c,true);
                    using(var over=Record(4)) {
                        int n=Diff(start,over,c.Bounds);
                        Check(n>100 && edit.Focused,"hover "+name);
                        Hover(c,false);
                        using(var after=Record(4)) {
                            int left=Diff(start,after,c.Bounds);
                            Console.WriteLine("Live {0} pass={1} hover={2} residual={3}",name,i,n,left);
                            Check(left==0 && edit.Focused,"after "+name);
                        }
                    }
                }
            }
            for(int i=0;i<6;i++) {
                typeof(Form).GetMethod("ProcessDialogKey",Hidden).Invoke(window,new object[]{Keys.Tab});
                using(var tab=Record(6)) {
                    var current=window.ActiveControl;
                    Console.WriteLine("Tab "+(current.Text==""?current.AccessibleName:current.Text));
                    foreach(string name in names) {
                        var c=Find(name);
                        int n=Diff(start,tab,c.Bounds);
                        Check(c.Focused?n>30:n==0,"focus outline "+name);
                    }
                }
            }
            Check(edit.Focused,"Tab cycle");
            using(var end=Record(6)) Check(Diff(start,end,window.ClientRectangle)==0,"whole window");
            ExtraStates();
        }
    }
    public bool PreFilterMessage(ref Message m) {
        return (m.Msg>=0x100 && m.Msg<=0x109)||(m.Msg>=0x200 && m.Msg<=0x20e);
    }
    static object Store(Assembly a,string path,Func<string> read,Action<string,string> write) {
        return Activator.CreateInstance(a.GetType("Screenshot.Startup"),Hidden,null,new object[]{path,read,write},null);
    }
    static void StartupFrames(Assembly a,object binding,string old) {
        string path=Path.GetFullPath("Screenshot.exe");
        string active="\""+path+"\" --background";
        string before="\""+Path.GetFullPath(old)+"\" --background";
        string value=before;
        int writes=0;
        var state=Store(a,path,()=>value,(expected,next)=>{
            if(expected!=value)throw new IOException();
            writes++;value=next;
        });
        Func<Form> open=()=>{
            window=(Form)Activator.CreateInstance(a.GetType("Screenshot.Preferences"),Hidden,null,new object[]{binding,state,false},null);
            window.Show();window.Activate();Application.DoEvents();
            foreach(Control c in window.Controls) {
                Check(window.ClientRectangle.Contains(c.Bounds),"outside "+c.Text);
                foreach(Control other in window.Controls) if(c!=other) Check(!c.Bounds.IntersectsWith(other.Bounds),"overlap "+c.Text);
            }
            return window;
        };
        Func<CheckBox> toggle=()=>{
            foreach(Control c in window.Controls) if(c is CheckBox)return (CheckBox)c;
            throw new Exception();
        };
        Action<string> click=name=>((Button)Find(name)).PerformClick();
        const string move="Запускать эту версию",save="Сохранить";
        using(open()) {
            Check(toggle().Checked && toggle().Enabled && writes==0,"read");
            SaveState("OtherCopy");
            var button=Find(move);
            using(var rest=Snapshot()) {
                for(int i=1;i<=5;i++) {
                    Hover(button,true);SaveState("MoveHover"+i);
                    using(var hover=Snapshot())Check(Diff(rest,hover,button.Bounds)>0,"hover move");
                    Hover(button,false);SaveState("MoveLeave"+i);
                    using(var after=Snapshot())Check(Diff(rest,after,window.ClientRectangle)==0,"leave move");
                }
            }
            Hover(button,true);
            typeof(Control).GetMethod("OnMouseDown",Hidden).Invoke(button,new object[]{new MouseEventArgs(MouseButtons.Left,1,10,10,0)});
            SaveState("MovePress");
            typeof(Control).GetMethod("OnMouseUp",Hidden).Invoke(button,new object[]{new MouseEventArgs(MouseButtons.Left,1,-1,-1,0)});
            Hover(button,false);toggle().Focus();
            typeof(Form).GetMethod("ProcessDialogKey",Hidden).Invoke(window,new object[]{Keys.Tab});
            Check(window.ActiveControl==button,"Tab reaches transfer");
            button.Focus();SaveState("MoveFocus");
            click(move);SaveState("MovePending");
            click("Отменить перенос");click(save);
            Check(writes==0 && value==before,"undo transfer");
        }
        using(open()) {
            click(move);
            click("Отмена");
            Check(writes==0 && value==before,"cancel");
        }
        using(open()) {
            toggle().Checked=false;toggle().Checked=true;
            window.GetType().GetMethod("BeginRecording",Hidden).Invoke(window,null);
            window.GetType().GetMethod("Record",Hidden).Invoke(window,new object[]{Keys.Control|Keys.Shift|Keys.F23});
            click(save);
            Check(window.IsDisposed && writes==0 && value==before &&
                (Keys)binding.GetType().GetField("Choice",Hidden).GetValue(binding)==(Keys.Control|Keys.Shift|Keys.F23),"hotkey only");
        }
        using(open()) {
            click(move);click(save);
            Check(window.IsDisposed && value==active && writes==1,"transfer");
        }
        using(open()) {
            Check(toggle().Enabled && toggle().Checked,"reopen transferred");
            SaveState("CurrentCopy");toggle().Checked=false;click(save);
            Check(value==null && writes==2,"off");
        }
        using(open()) {
            Check(!toggle().Checked,"reopen disabled");
            toggle().Checked=true;click(save);
            Check(value==active && writes==3,"on");
        }
        value=before+" --extra";
        using(open()) {
            Check(!toggle().Enabled,"foreign blocked");SaveState("Protected");
            click(save);Check(writes==3 && value==before+" --extra","foreign untouched");
        }
        Console.WriteLine("Checked read, hover/leave x5, press, Tab, undo, cancel, hotkey only, transfer, reopen, disable and re-enable, protected command.");
        Console.WriteLine("EXE isolated store. Source {0} target {1}. Writes {2} (move, off, on)",before,active,writes);
    }
    [STAThread] static int Main(string[] args) {
        Application.EnableVisualStyles();
        Application.AddMessageFilter(new HoverChecks());
        bool previous=args.Length==2 && args[0]=="before";
        var a=Assembly.LoadFrom(Path.GetFullPath(previous?args[1]:"Screenshot.exe"));
        var file=Path.GetTempFileName();
        try {
            File.WriteAllText(file,((int)(Keys.Control|Keys.Shift|Keys.F22)).ToString());
            using(var binding=(IDisposable)Activator.CreateInstance(a.GetType("Screenshot.Binding"),Hidden,null,new object[]{file},null))
            {
            if(previous) {
                Func<bool> conflict=()=>{throw new IOException("Запись запуска указывает на другой файл.");};
                using(window=(Form)Activator.CreateInstance(a.GetType("Screenshot.Preferences"),Hidden,null,new object[]{binding,conflict,false},null)) {
                    window.Show();window.Activate();Application.DoEvents();
                    SaveState("BeforeSimulated");
                    foreach(Control c in window.Controls) if(c is CheckBox)Check(!c.Enabled,"old conflict");
                    Console.WriteLine("0.6.1 simulated read exception, no registry");
                }
            }
            else if(args.Length==2 && args[0]=="startup") StartupFrames(a,binding,args[1]);
            else using(window=(Form)Activator.CreateInstance(a.GetType("Screenshot.Preferences"),Hidden,null,new object[]{binding,Store(a,Application.ExecutablePath,()=>null,(x,y)=>{throw new Exception();}),false},null)) {
                if(args.Length>1) {
                    var screen=Screen.AllScreens[int.Parse(args[1])];
                    window.StartPosition=FormStartPosition.Manual;
                    window.Location=new Point(screen.WorkingArea.X+100,screen.WorkingArea.Y+100);
                }
                Geometry();
                foreach(string name in names) Repaint(Find(name));
                if(args.Length>0 && args[0]=="record") Live();
            }
            }
        } finally {File.Delete(file);}
        Console.WriteLine("Errors={0} frames={1} x64={2}",errors,frame,Environment.Is64BitProcess);
        return errors==0?0:1;
    }
}
