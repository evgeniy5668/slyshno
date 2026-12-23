// A ready marker permits recognition. A partial recovery must retain its PCM
// even when recognition succeeds. Only verified complete jobs can be cleaned.
using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;

class Jobs {
    public readonly string Root;
    readonly Queue<string> waiting=new Queue<string>();
    public readonly List<string> Failed=new List<string>();
    Process worker;
    string active;
    public volatile int Progress;
    long lastBlock;
    public bool Error {get; private set;}
    public int Waiting {get{return waiting.Count;}}
    public bool Stalled {get{return worker!=null && Stopwatch.GetTimestamp()-System.Threading.Interlocked.Read(ref lastBlock)>=90L*Stopwatch.Frequency;}}
    public string Stage {get{return Stalled?"Нет обновлений 90 с":worker==null && Busy?"В очереди":
        Progress==0?"Загрузка модели":Progress<50?"Собеседники":Progress<99?"Микрофон":"Сохранение";}}
    internal void Report(int value){
        if(value<Progress || value>99)return;
        System.Threading.Interlocked.Exchange(ref lastBlock,Stopwatch.GetTimestamp());
        Progress=value;
    }
    public string Last,Notice;
    public bool Busy { get {return worker!=null || waiting.Count>0;} }
    public string Status {get{return Busy?Stage+"  ·  "+Progress+" %"+(Waiting>0?"  ·  ждут "+Waiting:""):
        Failed.Count>0?"Требуют проверки: "+Failed.Count:"Всё готово к записи";}}
    public Jobs(string root){
        Root=root;
        Directory.CreateDirectory(root);
        foreach(var job in Directory.GetDirectories(root).OrderBy(x=>x)){
            if(!File.Exists(Path.Combine(job,"info")))continue;
            if(File.Exists(Path.Combine(job,"done"))){
                if(!File.Exists(Path.Combine(job,"partial"))) Clean(job);
                continue;
            }
            Failed.Add(job);
        }
    }
    public string Begin(string project){
        var time=DateTime.Now;
        string path=Path.Combine(Root,time.ToString("yyyy-MM-dd_HH-mm-ss")+"_"+Guid.NewGuid().ToString("N").Substring(0,8));
        Directory.CreateDirectory(path);
        File.WriteAllLines(Path.Combine(path,"info"),new[]{project,time.ToString("dd.MM.yyyy  ·  HH:mm")});
        return path;
    }
    public void Add(string job){if(worker==null)Progress=0;waiting.Enqueue(job);}
    static void Clean(string job){
        try {
            string target=File.ReadAllText(Path.Combine(job,"done"));
            if(!File.Exists(target))return;
            foreach(string path in Directory.GetFiles(job,"*.pcm"))File.Delete(path);
            File.Delete(Path.Combine(job,"ready"));
            File.Delete(Path.Combine(job,"info"));
            File.Delete(Path.Combine(job,"done"));
            Directory.Delete(job);
        } catch(IOException){} catch(UnauthorizedAccessException){}
    }
    public void Retry(string job){
        string ready=Path.Combine(job,"ready");
        if(!File.Exists(ready)){
            long longest=0;
            for(int i=0;i<2;i++){
                long total=Directory.GetFiles(job,i+"-*.pcm").Sum(f=>new FileInfo(f).Length);
                longest=Math.Max(longest,total/2);
            }
            if(longest==0) throw new IOException("Нет сохранённых фрагментов.");
            File.WriteAllText(Path.Combine(job,"partial"),"");
            for(int i=0;i<2;i++){
                for(long offset=0;offset<longest;offset+=Track.Limit){
                    string path=Path.Combine(job,i+"-"+(offset/Track.Limit)+".pcm");
                    using(var f=new FileStream(path,FileMode.OpenOrCreate,FileAccess.Write)){
                        long expected=2*Math.Min(Track.Limit,longest-offset);
                        if(f.Length>expected)throw new IOException("Повреждён фрагмент.");
                        f.SetLength(expected);
                    }
                }
            }
            File.WriteAllText(ready,longest.ToString());
        }
        Failed.Remove(job);
        Add(job);
    }
    public void Tick(bool recording){
        if(worker!=null){
            if(!worker.HasExited){
                try {
                    var priority=recording?ProcessPriorityClass.Idle:ProcessPriorityClass.BelowNormal;
                    if(worker.PriorityClass!=priority)worker.PriorityClass=priority;
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                return;
            }
            worker.WaitForExit();
            int code=worker.ExitCode;
            worker.Dispose();worker=null;
            string marker=Path.Combine(active,"done");
            if(code==0 && File.Exists(marker)){
                Last=File.ReadAllText(marker);
                if(File.Exists(Last)){
                    if(File.Exists(Path.Combine(active,"partial")))Notice="Восстановлена часть встречи. Аудио оставлено.";
                    else {
                        bool mine=false,others=false;
                        foreach(string line in File.ReadLines(Last)){
                            if(!line.StartsWith("["))continue;
                            mine|=line.EndsWith("] Я");
                            others|=line.EndsWith("] Собеседники");
                        }
                        Clean(active);
                        Notice=Directory.Exists(active)?"Текст сохранён. Проверьте остатки аудио.":
                            !others?"Текст сохранён. С выхода Windows речь не распознана.":
                            !mine?"Текст сохранён. С микрофона речь не распознана.":
                            "Текст сохранён. Нажмите, чтобы открыть.";
                    }
                    Progress=waiting.Count==0?100:0;Error=false;
                    return;
                }
            }
            if(waiting.Count>0)Progress=0;
            Error=true;
            Failed.Add(active);
            Notice=(code==2?"Речь не найдена.":code==3?"Проверьте доступ к папке и место на диске.":
                code==4?"Проверьте целостность модели и аудио.":"Обработка прервана.")+" Аудио сохранено.";
        } else if(!recording && waiting.Count>0){
            active=waiting.Dequeue();
            Progress=0;Error=false;Report(0);
            string dir=AppDomain.CurrentDomain.BaseDirectory;
            var start=new ProcessStartInfo(Path.Combine(dir,"Engine.exe"),"\""+active+"\""){
                WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
            };
            worker=new Process{StartInfo=start};
            worker.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){
                int value;if(int.TryParse(e.Data,out value))Report(value);
            };
            try{worker.Start();worker.BeginOutputReadLine();}
            catch{worker.Dispose();worker=null;Failed.Add(active);Error=true;Notice="Ошибка запуска. Аудио сохранено.";}
        }
    }
}

