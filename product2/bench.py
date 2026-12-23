from pathlib import Path
import subprocess as sp
import statistics
import ctypes
import wave
import time
import tempfile

base=Path.cwd()
new=base/'build/v2/app'
psapi=ctypes.WinDLL('psapi')
def mem(process):
    fields=(ctypes.c_size_t*10)()
    assert psapi.GetProcessMemoryInfo(ctypes.c_void_p(int(process._handle)),ctypes.byref(fields),80)
    return [round(fields[k]/1048576,2) for k in (1,2,9)]
with sp.Popen([new/'Слышно.exe','--measure']) as p:
    time.sleep(2)
    print("tray peak WS, WS, private MiB",mem(p),flush=True)
    assert p.wait(timeout=10)==0
with wave.open('work/GigaAM-v3/example.wav') as f:
    data=f.readframes(f.getnframes())
times=[]
ref=None
for i in range(3):
    with tempfile.TemporaryDirectory(dir=base/'build/v2') as tmp:
        job=Path(tmp)/"2026-12-22_10-00-00_sample"
        job.mkdir()
        (job/'info').write_text(tmp+'\nПроверка\n','utf8')
        (job/'ready').write_text(str(len(data)//2))
        (job/'0-0.pcm').write_bytes(data)
        (job/'1-0.pcm').write_bytes(bytes(len(data)))
        cmd=[new/'Engine.exe',job]
        peak=0
        t=time.perf_counter()
        with sp.Popen(cmd,stdout=sp.DEVNULL) as p:
            while p.poll() is None:
                try: peak=mem(p)[0]
                except AssertionError: pass
                time.sleep(.01)
            assert p.returncode==0
        dt=time.perf_counter()-t
        text=Path((job/'done').read_text('utf8')).read_bytes()
        if ref is None:ref=text
        assert text==ref
        print("Windows", "seconds",round(dt,3),"peak MiB",peak,flush=True)
        times.append(dt)
print('median seconds',round(statistics.median(times),3))
print('All three Markdown files identical')
