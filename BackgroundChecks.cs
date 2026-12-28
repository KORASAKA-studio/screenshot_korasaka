using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;

namespace Screenshot {
    internal partial class Checks {
        static int LogoDifference(Bitmap a,Bitmap b) {
            int diff=0;
            for(int y=0;y<a.Height/2;y++)
                for(int x=0;x<a.Width/4;x++)
                    if(a.GetPixel(x,y)!=b.GetPixel(x,y)) diff++;
            return diff;
        }
        static void BackgroundTests() {
            string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"SCR7-"+Guid.NewGuid())).FullName;
            string file=Path.Combine(dir,"choice"),other=Path.Combine(dir,"other");
            Keys first=Keys.Control|Keys.Shift|Keys.F22, next=Keys.Control|Keys.Shift|Keys.F23;
            File.WriteAllText(file,((int)first).ToString());
            File.WriteAllText(other,((int)next).ToString());
            Action noop=()=>{};
            try {
                Assert(Binding.Valid(Keys.PrintScreen) && !Binding.Valid(Keys.S) && !Binding.Valid(Keys.Control|Keys.C),"valid");
                Assert(Binding.Label(Binding.Default)=="Ctrl + Shift + S","default");
                int invoked=0;
                using(var popup=new TrayMenu(()=>invoked=1,()=>invoked=2,()=>invoked=3)) {
                    popup.Shortcut="Print Screen"; popup.Show(new Point(30,30)); Application.DoEvents();
                    Assert(popup.Card.Controls.Count==3,"tray actions");
                    Assert(popup.Card.Bounds==popup.ClientRectangle,"flush tray card");
                    using(var image=new Bitmap(popup.Width,popup.Height)) {
                        popup.Card.DrawToBitmap(image,popup.Card.Bounds);
                        image.Save("Menu.png",System.Drawing.Imaging.ImageFormat.Png);
                        for(int i=0;i<3;i++) {
                            if(i>0) popup.Show(new Point(30,30));
                            Application.DoEvents();
                            var tile=(Tile)popup.Card.Controls[i];
                            Assert(popup.Card.ClientRectangle.Contains(tile.Bounds),"tray bounds");
                            tile.PerformClick();
                            Assert(invoked==i+1 && !popup.Visible,"command and dismissal "+i);
                        }
                    }
                }
                int runs=0;
                string instance="SCR7-"+Guid.NewGuid();
                Program.SingleInstance(instance,()=>{runs++;Program.SingleInstance(instance,()=>runs++);});
                Assert(runs==1,"one instance");
                Program.SingleInstance(instance,()=>runs++);
                Assert(runs==2,"relaunch");
                Assert(Startup.Command=="\""+Application.ExecutablePath+"\" --background","quoted");
                using(var current=new Binding(file))
                using(var occupied=new Binding(other)) {
                    Assert(current.Active && occupied.Active,"test keys registered");
                    bool startup=false;
                    string warning=current.Apply(next,()=>startup=true,noop);
                    Assert(warning!=null && warning.Contains(current.Current) && !startup && current.Active,"conflict");
                    using(var probe=new Binding(file)) Assert(!probe.Active,"retained registration");
                    using(var dialog=new Preferences(current,new Startup(Application.ExecutablePath,()=>null,(a,b)=>{throw new Exception();}),true)) {
                        dialog.BeginRecording();
                        dialog.Record(Keys.Escape);
                        Assert(!dialog.Recording && dialog.Candidate==first,"escape");
                        dialog.BeginRecording();
                        dialog.Record(Keys.PrintScreen);
                        Assert(dialog.Candidate==Keys.PrintScreen && current.Choice==first,"pending only");
                        dialog.Record(first);
                        dialog.StartPosition=FormStartPosition.Manual;
                        dialog.Location=new Point(-20000,-20000);
                        dialog.Show();Application.DoEvents();
                        using(var preview=new Bitmap(dialog.ClientSize.Width,dialog.ClientSize.Height)) {
                            dialog.DrawToBitmap(preview,dialog.ClientRectangle);
                            foreach(Control child in dialog.Controls) {
                                Assert(dialog.ClientRectangle.Contains(child.Bounds),"inside");
                                foreach(Control peer in dialog.Controls)
                                    if(peer!=child && child.Bounds.IntersectsWith(peer.Bounds)) throw new Exception("overlap "+child.Text+child.Bounds+peer.Text+peer.Bounds);

                            }
                            preview.Save("Settings.png",System.Drawing.Imaging.ImageFormat.Png);
                            Assert(dialog.Animating,"animation started");
                            var time=System.Diagnostics.Stopwatch.StartNew();
                            using(var frame=new Bitmap(preview.Width,preview.Height)) {
                                int changed=0,ended=0;
                                while(dialog.Animating && time.ElapsedMilliseconds<16500) {
                                    Application.DoEvents();
                                    if(changed==0 && time.ElapsedMilliseconds>1800) {
                                        dialog.DrawToBitmap(frame,dialog.ClientRectangle);
                                        changed=LogoDifference(preview,frame);
                                    }
                                    System.Threading.Thread.Sleep(10);
                                }
                                dialog.DrawToBitmap(frame,dialog.ClientRectangle);
                                ended=LogoDifference(preview,frame);
                                Console.WriteLine("Orbit ms {0}, changed pixels {1}, end difference {2}",time.ElapsedMilliseconds,changed,ended);
                                Assert(changed>100 && !dialog.Animating && ended<100 && time.ElapsedMilliseconds>=13500,"one orbit cycle");
                            }
                        }
                    }
                }
                using(var restarted=new Binding(file)) {
                    Assert(restarted.Active && restarted.Choice==first,"restart after conflict");
                    var copy=Path.Combine(dir,"Screenshot.exe");
                    File.Copy(Application.ExecutablePath,copy);
                    try {
                        string saved=Startup.Quote(copy),slot=saved;
                        bool deny=false;
                        int writes=0;
                        var state=new Startup(Application.ExecutablePath,()=>slot,(expected,target)=>{
                            if(deny) throw new UnauthorizedAccessException();
                            Assert(slot==expected,"exact expected command");
                            slot=target;writes++;
                        });
                        Assert(state.Load() && state.Other && state.Target(true,false)==saved && writes==0,"other no change");
                        deny=true;
                        Action commit=()=>state.Commit(state.Current),rollback=()=>state.Restore(state.Current);
                        Assert(restarted.Apply(next,commit,rollback)!=null && restarted.Active && restarted.Choice==first && slot==saved && writes==0,"denied");
                        deny=false;
                        using(var guard=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read))
                            Assert(restarted.Apply(next,commit,rollback)!=null && writes==2 && slot==saved && restarted.Active && restarted.Choice==first,"restore exact command");
                        state.Commit(state.Target(false,false));
                        Assert(slot==null && writes==3,"disable old copy");
                        rollback=()=>state.Restore(null);
                        rollback();
                        Assert(slot==saved,"restore disabled");
                        slot="foreign";
                        try {commit();Assert(false,"changed command");}catch(IOException){}
                        Assert(slot=="foreign" && writes==4,"preserve replacement");
                        foreach(string invalid in new[]{saved+" /x",saved+" ",saved.TrimStart('"'),@"cmd.exe",Startup.Quote(@"\\server\share\Screenshot.exe"),""}) {
                            slot=invalid;
                            try {state.Load();Assert(false,"invalid accepted");}catch(IOException){}
                        }
                        slot=saved;state.Load();
                        File.WriteAllText(copy,"not our application");
                        try {commit();Assert(false,"file replaced");}catch(IOException){}
                        Assert(!state.Known(saved) && writes==4,"foreign same name");
                        File.Delete(copy);
                        Assert(!state.Known(saved),"missing file");
                        Console.WriteLine("PASS isolated Run: other copy, denial, locked hotkey rollback, disable, restore, concurrent change, foreign commands, replaced and missing EXE");
                    } finally {File.Delete(copy);}
                    Assert(restarted.Apply(next,()=>{throw new IOException();},noop)!=null && restarted.Choice==first,"failed write");
                    bool enabled=false;
                    using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                        Assert(restarted.Apply(next,()=>enabled=true,()=>enabled=false)!=null && !enabled && restarted.Choice==first,"rollback");
                    }
                    Assert(restarted.Apply(next,()=>enabled=true,noop)==null && enabled,"new registration");
                    File.WriteAllText(other,((int)first).ToString());
                    using(var probe=new Binding(other)) Assert(probe.Active,"old released");
                    Assert(restarted.Apply(next,()=>enabled=false,noop)==null && !enabled,"disable simulated startup");
                }
                Console.WriteLine("PASS Windows registration, conflict, restart, reassignment, release, editor shortcuts, simulated startup");
                int frames=0,exports=0;
                var keys=new Binding(file);
                Assert(keys.Choice==next && keys.Active,"persisted");
                using(var tray=new Tray(keys,()=>Program.CaptureFrame(
                    ()=>new Rectangle(++frames%2==0?-720:0,0,720,416),
                    (g,r)=>g.Clear(Color.FromArgb(120+frames,210,220)),
                    (frame,origin)=>{
                        Assert(origin.X==(frames%2==0?-720:0) && frame.GetPixel(0,0).R==120+frames,"fresh");
                        using(var form=new Checks(frame,origin)) {
                            IntPtr handle=form.Handle;
                            form.Stroke(360,200,719,415);
                            form.CopyImage=b=>{
                                exports++;
                                Assert(b.Width==360 && b.Height==216 && b.GetPixel(0,0).R==120+frames,"export");
                                if(frames==5) Assert(b.GetPixel(218,171).G==32,"arrow");
                            };
                            if(frames==5) {form.Pick(1);form.Stroke(490,356,578,371);}
                            form.Key(frames==4?Keys.Escape:Keys.Control|Keys.C);
                            Assert(form.IsDisposed,"closed");
                        }
                    }),false)) {
                    Assert(tray.Shortcut==Binding.Label(next) && frames==0,"silent launch");
                    for(int i=1;i<=5;i++) {
                        tray.Request();tray.Request();
                        var timer=System.Diagnostics.Stopwatch.StartNew();
                        while(frames<i && timer.ElapsedMilliseconds<2500) {Application.DoEvents();System.Threading.Thread.Sleep(5);}
                        Assert(frames==i && exports==(i<4?i:i-1),"cycle");
                    }
                }
                using(var probe=new Binding(file)) Assert(probe.Active,"exit releases");
                Console.WriteLine("PASS tray idle, 5 synthetic frames, alternating origins, Esc #4, arrow and copy #5, exit");
            } finally {
                File.Delete(file); File.Delete(other); Directory.Delete(dir);
            }
        }
    }
}
