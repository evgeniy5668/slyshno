using System;
using System.Media;
using System.Threading;
class AutoCheck {
    static void Check(bool ok){if(!ok)throw new Exception("Routing check failed");}
    static void Main(string[] args){
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        Check(AutoInput.Choose(null,"phones",0,0,"speaker",0,false)=="phones");
        Check(AutoInput.Choose("speaker","phones",0,.03f,"phones",.03f,false)=="phones");
        Check(AutoInput.Choose("phones","phones",0,0,"other",.1f,false)=="other");
        Check(AutoInput.Choose("other","phones",.004f,.2f,"phones",.2f,false)=="other");
        Check(AutoInput.Choose("other","phones",0,0,"other",0,false)=="phones");
        Console.WriteLine("Default output: "+Endpoint.Default(0).Name);
        Console.WriteLine("Default communications input (metadata only): "+Endpoint.Default(1).Name);
        if(args.Length==0)return;
        using(var audio=new AutoInput(0))
        using(var player=new SoundPlayer(args[0])){
            player.Load();
            float peak=0,meterPeak=0;
            var meter=Endpoint.Default(0).OpenMeter();
            for(int i=0;i<100;i++){
                if(i==22)player.Play();
                audio.Pump(null,0,false);
                float value;meter.Peak(out value);
                meterPeak=Math.Max(meterPeak,value);
                peak=Math.Max(peak,audio.Level);
                Thread.Sleep(16);
            }
            System.Runtime.InteropServices.Marshal.ReleaseComObject(meter);
            Console.WriteLine("Auto: {0}, capture peak {1}, meter peak {2}",audio.Name,peak,meterPeak);
            Check(peak>.001 && audio.Name==Endpoint.Default(0).Name);
        }
        Console.WriteLine("PASS");
    }
}
