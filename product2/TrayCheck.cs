using System;
using System.IO;
using System.Windows;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
partial class Shell {
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr p,int t);
    [STAThread] public static int TestTray(){
        try{
            Data=Path.GetFullPath("tray-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Data);
            File.WriteAllLines(Path.Combine(Data,"settings"),new[]{"test","test",Data});
            var app=new Application();
            var shell=new Shell{session=true};
            shell.Init(false);
            shell.EnsurePanel();
            shell.window.Opacity=0;
            shell.window.ShowActivated=false;
            shell.Open();
            shell.rec=new Recorder{Job="mock"};
            shell.Show("Live");shell.TogglePanel();
            if(shell.window.IsVisible || shell.rec.Stop)throw new Exception("hide recording");
            shell.TogglePanel();
            if(!shell.window.IsVisible || shell.page!="Live")throw new Exception("restore recording");
            shell.rec=null;
            shell.Settings();shell.ChangeKey(6*256+'T');
            if(shell.panelKey!=6*256+'T' || File.ReadAllText(shell.KeyFile)!=shell.panelKey.ToString())throw new Exception("shortcut");
            shell.ChangeKey(3*256+'R');
            if(shell.panelKey!=6*256+'T')throw new Exception("record shortcut conflict");
            shell.ChangeKey(0);
            if(shell.panelRegistered)throw new Exception("disable shortcut");
            File.AppendAllText("tray.txt","Hidden recording, restore, shortcuts OK\n");
            shell.jobs.Add("preview-only");
            shell.Show("Strip");
            shell.jobs.Report(68);shell.Refresh();
            if(shell.Get<System.Windows.Controls.TextBlock>("Percent").Text!="68 %" ||
               shell.Get<System.Windows.Controls.Border>("Fill").Width!=156.4 ||
               shell.Get<FrameworkElement>("Header").IsVisible)throw new Exception("strip");
            shell.Open();
            if(shell.page!="Home")throw new Exception("expand");
            shell.jobs=new Jobs(shell.jobs.Root);
            shell.Show("Strip");shell.stripUntil=DateTime.UtcNow.AddSeconds(-1);
            shell.Tick();if(shell.window.IsVisible)throw new Exception("auto-hide");
            File.AppendAllText("tray.txt","Strip, percent, width, expand, auto-hide OK\n");
            shell.Settings();
            shell.Show("Home");
            shell.Hide();
            File.AppendAllText("tray.txt","Home, Settings, Hide OK\n");
            int i=0;
            var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
            tick.Tick+=delegate{
                if(i==0 || i==10 || i==30 || i==60 || i==80){
                    using(var p=Process.GetCurrentProcess())File.AppendAllText("tray.txt",string.Format(
                        "tick {0} ms {1:N0} private {2} ws {3} handles {4} gdi {5} user {6} cpu {7}\n",
                        i,(DateTime.Now-p.StartTime).TotalMilliseconds,p.PrivateMemorySize64,p.WorkingSet64,p.HandleCount,GetGuiResources(p.Handle,0),GetGuiResources(p.Handle,1),p.TotalProcessorTime));
                }
                if(i>=10 && i<60){
                    int a=Endpoint.Scan(0,null,null).Count,b=Endpoint.Scan(1,null,null).Count;
                    if(i==10)File.AppendAllText("tray.txt","outputs "+a+" microphones "+b+"\n");
                }
                if(i++==120){tick.Stop();throw new TimeoutException();}
            };
            tick.Start();app.Run();if(!shell.returnToTray)return 1;File.AppendAllText("tray.txt","Returned to tray OK\n");
            return 0;
        }catch(Exception e){File.AppendAllText("tray.txt",e.ToString());return 1;}
    }
}
class TrayCheck { [STAThread] static int Main(){return Shell.TestTray();} }

