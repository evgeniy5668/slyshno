using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Linq;

class Checks {
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr p,int t);
    static void Stats(int cycle){
        GC.Collect();GC.WaitForPendingFinalizers();
        using(var p=Process.GetCurrentProcess())Console.WriteLine("cycle {0} private {1} ws {2} handles {3} gdi {4} user {5} cpu {6}",
            cycle,p.PrivateMemorySize64,p.WorkingSet64,p.HandleCount,GetGuiResources(p.Handle,0),GetGuiResources(p.Handle,1),p.TotalProcessorTime);
    }
    static void Assert(bool value){if(!value)throw new Exception("Test failed");}
    static void Wait(Jobs jobs){
        var watch=Stopwatch.StartNew();
        while(jobs.Busy){
            jobs.Tick(false);
            if(watch.Elapsed.TotalSeconds>90)throw new TimeoutException();
            Thread.Sleep(50);
        }
        Console.WriteLine("queue ms "+watch.ElapsedMilliseconds+" failed "+jobs.Failed.Count+" "+jobs.Notice);
    }
    static unsafe void Main(string[] args){
        var root=Path.GetFullPath(args[0]);
        var jobs=new Jobs(Path.Combine(root,"queue"));
        jobs.Report(68);jobs.Report(12);jobs.Report(-1);jobs.Report(100);
        Assert(jobs.Progress==68 && jobs.Stage=="Микрофон");
        jobs.Report(99);Assert(jobs.Stage=="Сохранение");
        byte[] audio=File.ReadAllBytes(args[1]).Skip(44).ToArray();
        for(int i=1;i<=50;i++){
            int hz=i%2==0?44100:48000;
            var input=new float[hz*2];
            for(int j=0;j<input.Length;j++)input[j]=(float)Math.Sin(2*Math.PI*440*(j/2)/hz);
            var converter=new Converter16(hz,2,4,true);
            fixed(float* ptr=input)Assert(converter.Convert((IntPtr)ptr,hz)==16000 && converter.Peak>.99);
            fixed(byte* ptr=audio)Assert(new Converter16(16000,1,2,false).Convert((IntPtr)ptr,audio.Length/2)==audio.Length/2);
            using(var t=new Track(root,i)){
                t.Fill(Track.Limit-100);
                t.Append(converter.Buffer,0,16000);
                Assert(t.Length==Track.Limit+15900);
            }
            if(i==1 || i%10==0)Stats(i);
        }
        var watch=Stopwatch.StartNew();
        for(int i=0;i<2;i++)using(var track=new Track(root,100+i)){
            for(int j=0;j<3600;j++)track.Append(audio,0,16000);
        }
        Console.WriteLine("60 min x2 accelerated ms "+watch.ElapsedMilliseconds+" bytes "+Directory.GetFiles(root,"10?-*.pcm").Sum(f=>new FileInfo(f).Length));
        var project=Path.Combine(root,"project");Directory.CreateDirectory(project);
        var job=jobs.Begin(project);
        File.WriteAllBytes(Path.Combine(job,"0-0.pcm"),audio);
        File.WriteAllBytes(Path.Combine(job,"1-0.pcm"),new byte[32000].Concat(audio.Take(audio.Length-32000)).ToArray());
        File.WriteAllText(Path.Combine(job,"ready"),(audio.Length/2).ToString());
        string other=job+"b";
        Directory.CreateDirectory(other);
        foreach(string file in Directory.GetFiles(job))File.Copy(file,Path.Combine(other,Path.GetFileName(file)));
        jobs.Add(job);jobs.Add(other);
        Assert(jobs.Waiting==2);
        jobs.Tick(true);Assert(jobs.Waiting==2);
        jobs.Tick(false);Assert(jobs.Waiting==1 && jobs.Progress<100);
        Wait(jobs);
        Assert(jobs.Progress==100 && !jobs.Error);
        Assert(!Directory.Exists(job) && !Directory.Exists(other));
        Assert(Directory.GetFiles(Path.Combine(project,"Meetings")).Length==2);
        var md=File.ReadAllText(jobs.Last);
        Assert(md.Contains("Собеседники") && md.Contains("] Я"));
        string silent=jobs.Begin(project);
        foreach(string name in new[]{"0-0.pcm","1-0.pcm"})File.WriteAllBytes(Path.Combine(silent,name),new byte[32000]);
        File.WriteAllText(Path.Combine(silent,"ready"),"16000");
        jobs.Add(silent);Wait(jobs);Assert(jobs.Failed.Contains(silent) && Directory.GetFiles(silent,"*.pcm").Length==2);
        string partial=jobs.Begin(project);
        File.WriteAllBytes(Path.Combine(partial,"0-0.pcm"),audio);
        jobs=new Jobs(jobs.Root);
        Assert(jobs.Failed.Contains(partial));
        jobs.Retry(partial);Wait(jobs);
        Assert(File.Exists(Path.Combine(partial,"done")) && Directory.GetFiles(partial,"*.pcm").Length==2);
        string bad=jobs.Begin(Path.Combine(root,"file"));
        File.WriteAllText(Path.Combine(root,"file"),"test");
        File.WriteAllBytes(Path.Combine(bad,"0-0.pcm"),audio);
        jobs.Retry(bad);Wait(jobs);
        Assert(jobs.Failed.Contains(bad) && File.Exists(Path.Combine(bad,"0-0.pcm")));
        string crash=jobs.Begin(project);
        File.WriteAllBytes(Path.Combine(crash,"0-0.pcm"),audio);
        File.WriteAllBytes(Path.Combine(crash,"1-0.pcm"),new byte[audio.Length]);
        File.WriteAllText(Path.Combine(crash,"ready"),(audio.Length/2).ToString());
        jobs.Add(crash);
        jobs.Tick(false);
        var field=typeof(Jobs).GetField("worker",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        ((Process)field.GetValue(jobs)).Kill();
        ((Process)field.GetValue(jobs)).WaitForExit();
        var last=typeof(Jobs).GetField("lastBlock",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        last.SetValue(jobs,Stopwatch.GetTimestamp()-91L*Stopwatch.Frequency);
        Assert(jobs.Stalled);
        jobs.Report(jobs.Progress);Assert(!jobs.Stalled);
        Wait(jobs);
        Assert(jobs.Error && jobs.Progress<100 && jobs.Failed.Contains(crash) && Directory.GetFiles(crash,"*.pcm").Length==2);
        jobs.Retry(crash);Wait(jobs);
        Assert(!Directory.Exists(crash));
        Console.WriteLine("PASS");
    }
}
