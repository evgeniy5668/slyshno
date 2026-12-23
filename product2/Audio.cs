// Both streams share a 100 ns clock. At 16 kHz each sample spans 625 ticks.
// A null Track means level check only. Never persist audio in that mode.
using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;

static class AudioFailure {
    public static bool Invalid(Exception e){return e.HResult==unchecked((int)0x80070057);}
    public static bool Optional(Exception e){
        return e is COMException || e is UnauthorizedAccessException || Invalid(e);
    }
    public static string Describe(int flow,string step,Exception e){
        return (flow==0?"Выход Windows":"Микрофон")+" · "+step+" · 0x"+e.HResult.ToString("X8")+
            "\nПроверьте устройство в параметрах звука Windows и повторите проверку.";
    }
}

class Endpoint {
    public static string DefaultId(int flow){
        var devices=(Devices)new Enumerator();
        try {
            Device device;
            try {devices.Default(flow,flow==1?2:1,out device);}
            catch(Exception e){
                if(flow==1 || (!(e is COMException) && !AudioFailure.Invalid(e)))throw;
                devices.Default(flow,0,out device);
            }
            try{string id;device.Id(out id);return id;}
            finally{Marshal.ReleaseComObject(device);}
        } finally {Marshal.ReleaseComObject(devices);}
    }
    public static Endpoint Default(int flow){
        string id=DefaultId(flow);
        return Scan(flow,null,null).First(x=>x.Id==id);
    }
    public Meter OpenMeter(){
        var devices=(Devices)new Enumerator();
        try {
            Device device;devices.ById(Id,out device);
            try {
                Guid guid=typeof(Meter).GUID;
                object meter;device.Activate(ref guid,23,IntPtr.Zero,out meter);
                return (Meter)meter;
            } finally {Marshal.ReleaseComObject(device);}
        } finally {Marshal.ReleaseComObject(devices);}
    }
    public string Id, Name;
    public override string ToString(){return Name;}
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant value);
    public static List<Endpoint> Scan(int flow,string selected,AudioInput input){
        var list=new List<Endpoint>();
        var devices=(Devices)new Enumerator();
        Group group;
        try {devices.List(flow,1,out group);} finally {Marshal.ReleaseComObject(devices);}
        try {
            int count; group.Count(out count);
            for(int i=0;i<count;i++){
                Device device;
                try {group.Item(i,out device);}
                catch(Exception e){if(!AudioFailure.Invalid(e))throw;continue;}
                try {
                    string id;
                    try {device.Id(out id);}
                    catch(Exception e){if(!AudioFailure.Invalid(e))throw;continue;}
                    if(string.IsNullOrEmpty(id))continue;
                    if(input!=null){
                        if(id!=selected) continue;
                        input.Open(device,flow==0);
                        return list;
                    }
                    var endpoint=new Endpoint{Id=id,Name=flow==0?"Выход Windows":"Микрофон"};
                    list.Add(endpoint);
                    try {
                        Props props; device.Props(0,out props);
                        try {
                            var key=new Key{id=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),index=14};
                            Variant v; props.Get(ref key,out v);
                            try {if(v.type==31)endpoint.Name=Marshal.PtrToStringUni(v.ptr)??endpoint.Name;}
                            finally {PropVariantClear(ref v);}
                        } finally {Marshal.ReleaseComObject(props);}
                    } catch(Exception e){if(!AudioFailure.Optional(e))throw;}
                } finally {Marshal.ReleaseComObject(device);}
            }
        } finally {Marshal.ReleaseComObject(group);}
        if(input!=null) throw new IOException("Выбранное устройство отключено");
        return list;
    }
}

class Track : IDisposable {
    public const int Limit=960000;
    readonly string prefix;
    FileStream file;
    public long Length;
    public Track(string job,int channel){prefix=Path.Combine(job,channel+"-");}
    public void Append(byte[] bytes,int from,int count){
        while(count>0){
            if(file==null) file=new FileStream(prefix+(Length/Limit)+".pcm",FileMode.CreateNew,FileAccess.Write,FileShare.Read,65536);
            int n=Math.Min(count,Limit-(int)(Length%Limit));
            if(bytes==null) file.SetLength((Length%Limit+n)*2);
            else file.Write(bytes,from*2,n*2);
            Length+=n; count-=n; from+=n;
            if(Length%Limit==0) Dispose();
            else if(bytes==null) file.Position=file.Length;
        }
    }
    public void Fill(long end){
        while(end>Length) Append(null,0,(int)Math.Min(end-Length,Limit));
    }
    public void Dispose(){if(file!=null){using(file)file.Flush(true);file=null;}}
}

// Низкочастотный фильтр с окном Ханна и 128 дробными фазами.
class Converter16 {
    readonly int channels,bytes,rate;
    readonly bool fp;
    const int Taps=48;
    readonly double[,] kernel=new double[128,Taps];
    readonly double[] history=new double[Taps];
    int head, phase;
    public byte[] Buffer=new byte[32768];
    public double Peak;
    public Converter16(int hz,int ch,int size,bool floating){
        rate=hz; channels=ch; bytes=size; fp=floating;
        if(rate<8000 || rate>384000 || ch<1 || size<1 || size>4 || (fp && size!=4))
            throw new IOException("Неизвестный формат звука");
        double cutoff=Math.Min(0.94,14400.0/rate);
        for(int p=0;p<128;p++){
            double sum=0;
            for(int j=0;j<Taps;j++){
                double x=Math.PI*(j-23-p/128.0);
                sum+=kernel[p,j]=(x==0?cutoff:Math.Sin(cutoff*x)/x)*(.5+.5*Math.Cos(x/24));
            }
            for(int j=0;j<Taps;j++)kernel[p,j]/=sum;
        }
    }
    public unsafe int Convert(IntPtr ptr,int frames){
        byte* data=(byte*)ptr;
        int n=0;
        if(Buffer.Length<(frames*16000L/rate+2)*2) Buffer=new byte[(int)(frames*16000L/rate+2)*2];
        Peak=0;
        for(int i=0;i<frames;i++){
            double sample=0;
            if(ptr!=IntPtr.Zero){
                for(int c=0;c<channels;c++,data+=bytes)
                    sample+=fp?*(float*)data:bytes==4?*(int*)data/2147483648.0:
                        bytes==3?((data[0]<<8)|(data[1]<<16)|(data[2]<<24))/2147483648.0:
                        bytes==2?*(short*)data/32768.0:(data[0]-128)/128.0;
                sample/=channels;
            }
            Peak=Math.Max(Peak,Math.Abs(sample));
            history[head]=sample;
            phase+=16000;
            while(phase>=rate){
                phase-=rate;
                int p=phase*128/16000;
                double value=0;
                for(int j=0;j<Taps;j++)value+=history[(head+Taps-j)%Taps]*kernel[p,j];
                int s=(int)Math.Max(-32768,Math.Min(32767,value*32768));
                Buffer[n++]=(byte)s; Buffer[n++]=(byte)(s>>8);
            }
            head=(head+1)%Taps;
        }
        return n/2;
    }
}

class AudioInput : IDisposable {
    Client client;
    Capture reader;
    Converter16 converter;
    int rate;
    long nextPosition=-1;
    public volatile float Level;
    public volatile bool Gap;
    public long LastSound;
    public string Step="подключение";
    public void Open(Device device,bool loop){
        try {OpenStream(device,loop,5000000);}
        catch(Exception e){
            if(Step!="инициализация" || !AudioFailure.Invalid(e))throw;
            // Повтор на том же устройстве с размером буфера, выбранным Windows.
            Dispose();
            OpenStream(device,loop,0);
        }
    }
    bool running;
    void OpenStream(Device device,bool loop,long duration){
        Step="подключение";
        Guid id=typeof(Client).GUID;
        object instance;device.Activate(ref id,23,IntPtr.Zero,out instance);
        client=(Client)instance;
        Step="формат";
        IntPtr f; client.Mix(out f);
        try {
            int tag=(ushort)Marshal.ReadInt16(f), ch=Marshal.ReadInt16(f,2), bytes=Marshal.ReadInt16(f,14)/8;
            rate=Marshal.ReadInt32(f,4);
            if(tag==65534 && Marshal.ReadInt16(f,16)>=22)tag=Marshal.ReadInt32(f,24);
            if((tag!=3 && tag!=1)||ch*bytes!=Marshal.ReadInt16(f,12))throw new IOException("Формат устройства не поддерживается");
            converter=new Converter16(rate,ch,bytes,tag==3);
            Step="инициализация";
            client.Init(0,loop?0x20000:0,duration,0,f,IntPtr.Zero);
        } finally {Marshal.FreeCoTaskMem(f);}
        Step="получение потока";
        id=typeof(Capture).GUID;client.Service(ref id,out reader);
        Step="запуск";
        client.Start();running=true;
        Step="чтение";
    }
    public void Pump(Track track,long origin,bool pause){
        Level*=.87f;
        for(int i=0;i<100;i++){
            int n,flags; long pos,qpc; IntPtr data;
            reader.Next(out n); if(n==0)break;
            reader.Get(out data,out n,out flags,out pos,out qpc);
            try {
                if(pause)continue;
                int samples=converter.Convert((flags&2)!=0?IntPtr.Zero:data,n);
                Level=Math.Max(Level,(float)converter.Peak);
                if(track==null)continue;
                long now=Recorder.Now;
                long at=((flags&4)!=0 || Math.Abs(qpc-now)>10000000)?(now-origin)/625-n*16000L/rate:(qpc-origin)/625;
                if(nextPosition>=0 && ((flags&1)!=0 || pos!=nextPosition)) Gap=true;
                nextPosition=pos+n;
                if(Math.Abs(at-track.Length)<80)at=track.Length;
                track.Fill(at);
                int skip=(int)Math.Min(samples,track.Length-at);
                track.Append(converter.Buffer,skip,samples-skip);
                if(converter.Peak>.001)LastSound=track.Length;
            } finally {reader.Release(n);}
        }
    }
    public void Dispose(){
        if(running){
            running=false;
            try{client.Stop();}catch(Exception e){if(!AudioFailure.Optional(e))throw;}
        }
        if(reader!=null){Marshal.ReleaseComObject(reader);reader=null;}
        if(client!=null){Marshal.ReleaseComObject(client);client=null;}
    }
}

// Смотрим только индикаторы других выходов. Поток открываем на одном устройстве.
sealed class AutoInput : IDisposable {
    readonly int flow;
    readonly Dictionary<string,Meter> meters=new Dictionary<string,Meter>();
    List<Endpoint> devices=new List<Endpoint>();
    string current,preferred,lastMic,pendingMic;
    long switchAt;
    long nextScan,nextMeter,holdUntil,failedSince;
    AudioInput input;
    public volatile string Name="Поиск устройства…";
    public volatile string Warning="";
    public volatile float Level;
    public long LastSound;
    public bool Gap;
    public AutoInput(int flow){this.flow=flow;}

    string step,lastFailure;
    void Refresh(){
        step="список устройств";
        string id=Endpoint.DefaultId(flow);
        var list=Endpoint.Scan(flow,null,null);
        if(!list.Any(x=>x.Id==id))throw new IOException("Windows обновляет устройства");
        devices=list;
        preferred=id;
        if(flow!=0)return;
        foreach(string old in meters.Keys.Where(k=>!list.Any(d=>d.Id==k)).ToArray()){
            Marshal.ReleaseComObject(meters[old]);meters.Remove(old);
        }
        foreach(var d in list){
            if(meters.ContainsKey(d.Id))continue;
            try {meters.Add(d.Id,d.OpenMeter());}
            catch(Exception e){if(!AudioFailure.Optional(e))throw;}
        }
    }

    internal static string Choose(string active,string standard,float activeLevel,float standardLevel,string loudest,float peak,bool hold){
        if(active!=null && (activeLevel>.001f || hold))return active;
        if(standardLevel>.001f)return standard;
        return peak>.001f?loudest:standard;
    }

    string Output(long now){
        string loudest=preferred;
        float peak=0,standard=0,active=Level;
        foreach(var pair in meters){
            float value;
            try{pair.Value.Peak(out value);}catch(Exception e){if(!AudioFailure.Optional(e))throw;continue;}
            if(pair.Key==preferred)standard=value;
            if(pair.Key==current)active=Math.Max(active,value);
            if(value>peak){peak=value;loudest=pair.Key;}
        }
        if(active>.001f)holdUntil=now+1200000;
        return Choose(current,preferred,active,standard,loudest,peak,now<holdUntil);
    }

    void Connect(string id){
        var target=devices.FirstOrDefault(x=>x.Id==id);
        if(target==null)throw new IOException("Устройство отключено");
        // Предупреждаем до открытия другого микрофона, даже при смене профиля.
        if(flow==1 && lastMic!=null && lastMic!=id){
            if(pendingMic!=id){
                pendingMic=id;
                switchAt=Recorder.Now+20000000;
                if(input!=null){input.Dispose();input=null;}
                current=null;Level=0;
                Warning="Смена микрофона · "+target.Name;
                Name=Warning;
            }
            if(Recorder.Now<switchAt){nextScan=Recorder.Now+2500000;return;}
        }
        var replacement=new AudioInput();
        try {Endpoint.Scan(flow,id,replacement);}
        catch {step=replacement.Step;replacement.Dispose();throw;}
        if(input!=null)input.Dispose();
        input=replacement;current=id;Name=target.Name;
        if(flow==1){lastMic=id;pendingMic=null;}
        Level=0;holdUntil=0;
        Warning="";
    }

    void Lost(long now){
        if(input!=null){input.Dispose();input=null;}
        Level=0;current=null;
        if(failedSince==0)failedSince=now;
        nextScan=now+3000000;
        Warning=flow==0?"Ищу выход Windows…":"Ищу микрофон Windows…";
        Name=Warning;
        if(now-failedSince>150000000)throw new IOException(lastFailure??(flow==0?"Нет доступного выхода Windows":"Нет доступного микрофона Windows"));
    }

    public void Pump(Track track,long origin,bool pause){
        long now=Recorder.Now;
        if(input==null && now<nextScan)return;
        try {
            if(now>=nextScan){
                Refresh();
                nextScan=now+10000000;
                if(current!=null && !devices.Any(d=>d.Id==current))Lost(now);
                if(flow==1 && preferred!=current)Connect(preferred);
            }
            if(flow==0 && (input==null || now>=nextMeter)){
                nextMeter=now+500000;
                string id=Output(now);
                if(id!=current)Connect(id);
            }
        } catch(Exception e){
            if(!(e is COMException || e is IOException || AudioFailure.Invalid(e)))throw;
            lastFailure=e is IOException?e.Message:AudioFailure.Describe(flow,step,e);
            if(input==null){Lost(now);return;}
            nextScan=now+5000000;
        }
        if(input==null)return;
        try {input.Pump(track,origin,pause);}
        catch(Exception e){
            if(!(e is COMException) && !AudioFailure.Invalid(e))throw;
            lastFailure=AudioFailure.Describe(flow,input.Step,e);
            Lost(now);return;
        }
        lastFailure=null;
        failedSince=0;
        Level=input.Level;
        Gap=input.Gap;
        if(input.LastSound>0)LastSound=input.LastSound;
    }
    public void Dispose(){
        if(input!=null)input.Dispose();
        foreach(var meter in meters.Values)Marshal.ReleaseComObject(meter);
        meters.Clear();
    }
}

class Recorder {
    public static long Now {get{return (long)(Stopwatch.GetTimestamp()*(10000000.0/Stopwatch.Frequency));}}
    public readonly AutoInput[] Inputs={new AutoInput(0),new AutoInput(1)};
    public volatile bool Stop,Paused,Finished,Started;
    public string Error,Job;
    public long Samples;
    public void Start(string job){
        Job=job;
        var thread=new Thread(new ThreadStart(Run));
        thread.IsBackground=true;
        thread.Start();
    }
    void Run(){
        try {
            using(Inputs[0])using(Inputs[1])
            using(var a=Job==null?null:new Track(Job,0))
            using(var b=Job==null?null:new Track(Job,1)){
                
                long origin=Now,last=origin,check=0;
                Started=true;
                do {
                    long now=Now;
                    if(now-last>30000000)throw new IOException("Захват прерван после сна или задержки");
                    bool pause=Paused;
                    if(pause)origin+=now-last;
                    last=now;
                    Inputs[0].Pump(a,origin,pause);
                    Inputs[1].Pump(b,origin,pause);
                    Samples=(now-origin)/625;
                    if(Job!=null && now>check){
                        check=now+20000000;
                        if(new DriveInfo(Path.GetPathRoot(Job)).AvailableFreeSpace<67108864)
                            throw new IOException("Мало места на диске");
                        a.Fill(Samples-16000); b.Fill(Samples-16000);
                    }
                    if(!Stop)Thread.Sleep(16);
                } while(!Stop);
                if(Job!=null){
                    Samples=Math.Max(Samples,Math.Max(a.Length,b.Length));
                    a.Fill(Samples); b.Fill(Samples);
                }
            }
            if(Job!=null)File.WriteAllText(Path.Combine(Job,"ready"),Samples.ToString());
        } catch(Exception e){
            Error=e is UnauthorizedAccessException?"Доступ запрещён. Проверьте разрешения микрофона и папки.":e.Message;
        } finally {Finished=true;}
    }
}

