// Compile with Audio.cs instead of Wasapi.cs. No access to real devices.
using System;
using System.Threading;
using Native=System.Runtime.InteropServices.Marshal;

class Marshal {
    public static void ReleaseComObject(object obj){}
    public static void FreeCoTaskMem(IntPtr p){Native.FreeCoTaskMem(p);}
    public static short ReadInt16(IntPtr p,int i=0){return Native.ReadInt16(p,i);}
    public static int ReadInt32(IntPtr p,int i){return Native.ReadInt32(p,i);}
    public static string PtrToStringUni(IntPtr p){throw new Exception();}
}
struct Variant {public short type;public IntPtr ptr;}
struct Key {public Guid id;public int index;}
class Props {public void Get(ref Key key,out Variant v){throw new ArgumentException();}}
class Enumerator:Devices {}
class Devices {
    public void Default(int flow,int role,out Device d){d=new Device();}
    public void List(int flow,int state,out Group group){group=new Group();}
    public void ById(string id,out Device d){d=new Device();}
}
class Group {
    public void Count(out int count){count=1;}
    public void Item(int i,out Device d){d=new Device();}
}
class Device {
    public void Id(out string id){id="test";}
    public void Props(int mode,out Props p){p=new Props();}
    public void Activate(ref Guid id,int ctx,IntPtr p,out object obj){
        obj=id==typeof(Meter).GUID?(object)new Meter():new Client();
    }
}
class Meter {
    public static int reads;
    public void Peak(out float value){reads++;throw new ArgumentException();}
}
class Client {
    public static int attempts,starts,stops;
    public static bool permanent;
    public void Mix(out IntPtr p){
        p=Native.AllocCoTaskMem(18);
        Native.WriteInt16(p,0,1);Native.WriteInt16(p,2,1);Native.WriteInt32(p,4,16000);
        Native.WriteInt16(p,12,2);Native.WriteInt16(p,14,16);
    }
    public void Init(int mode,int flags,long duration,long periodicity,IntPtr f,IntPtr session){
        Interlocked.Increment(ref attempts);
        if(permanent || duration!=0)throw Native.GetExceptionForHR(unchecked((int)0x80070057));
    }
    public void Service(ref Guid id,out Capture reader){reader=new Capture();}
    public void Start(){starts++;}
    public void Stop(){stops++;}
}
class Capture {
    public void Next(out int n){n=0;}
    public void Get(out IntPtr p,out int n,out int flags,out long pos,out long qpc){throw new Exception();}
    public void Release(int n){throw new Exception();}
}
class FaultCheck {
    static void Main(){
        var r=new Recorder();
        r.Start(null);
        for(int i=0;i<200 && Client.starts<2 && !r.Finished;i++)Thread.Sleep(10);
        r.Stop=true;
        while(!r.Finished)Thread.Sleep(10);
        if(r.Error!=null || Meter.reads==0 || Client.attempts!=4 || Client.starts!=2 || Client.stops!=2)
            throw new Exception(r.Error??"retry failed");
        Console.WriteLine("PASS metadata, meter, two streams, buffer fallback, stop");
        Client.permanent=true;
        r=new Recorder();r.Start(null);
        for(int i=0;i<200 && !r.Finished;i++)Thread.Sleep(100);
        Console.WriteLine(r.Error);
        if(!r.Finished || r.Error==null || !r.Error.Contains("0x80070057") || !r.Error.Contains("инициализация"))
            throw new Exception("diagnostic failed");
        Console.WriteLine("PASS persistent failure");
    }
}
