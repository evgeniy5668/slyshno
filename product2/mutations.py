"""Exercise the actual queue state machine with an isolated clock and no microphone."""
from pathlib import Path
import tempfile,subprocess,os
src=Path('product2/Jobs.cs').read_text('utf8')
cases=[
 ('value<Progress','value<=Progress'),('value<Progress','value<0'),('value>99','value>100'),
 ('90L*Stopwatch','60L*Stopwatch'),('90L*Stopwatch','120L*Stopwatch'),
 ('Progress<50','Progress<=50'),('Progress<99','Progress<=99'),
 ('if(worker==null)Progress=0','if(worker!=null)Progress=0'),
 ('!recording && waiting.Count','recording && waiting.Count')]
probe=r'''
class Track {public const int Limit=960000;}
class Probe {
 static int Main(){
    var j=new Jobs("queue");
    if(j.Stage!="Загрузка модели")return 1;
    j.Report(49);if(j.Stage!="Собеседники")return 1;
    j.Report(50);if(j.Stage!="Микрофон")return 1;
    j.Report(99);j.Report(100);j.Report(4);
    if(j.Stage!="Сохранение" || j.Progress!=99)return 1;
    j.Add("demo");
    if(j.Progress!=0 || j.Stage!="В очереди")return 1;
    j.Tick(true);if(j.Waiting!=1)return 1;
    var fields=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
    typeof(Jobs).GetField("worker",fields).SetValue(j,Process.GetCurrentProcess());
    var block=typeof(Jobs).GetField("lastBlock",fields);
    block.SetValue(j,Stopwatch.GetTimestamp()-89L*Stopwatch.Frequency);
    if(j.Stalled)return 1;
    block.SetValue(j,Stopwatch.GetTimestamp()-91L*Stopwatch.Frequency);
    if(!j.Stalled)return 1;
    j.Report(0);
    return j.Stalled?1:0;
 }
}'''
cc=Path(os.environ['windir'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
with tempfile.TemporaryDirectory(dir='build') as root:
    tmp=Path(root).resolve()
    def run(code):
        (tmp/'probe.cs').write_text(code+probe,encoding='utf8')
        subprocess.run([cc,'/nologo','/codepage:65001','probe.cs'],cwd=tmp,check=True)
        return subprocess.run([tmp/'probe.exe'],cwd=tmp,timeout=5).returncode
    assert run(src)==0
    for a,b in cases:
        assert src.count(a)==1
        assert run(src.replace(a,b))==1,(a,b)
    print('PASS baseline and',len(cases),'killed queue mutants')
