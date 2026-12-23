"""Exercise both tracks and all chunk boundaries with sparse public speech."""
import subprocess, time, tempfile, wave
from pathlib import Path
with wave.open('work/GigaAM-v3/example.wav') as f:
    speech=f.readframes(f.getnframes())
with tempfile.TemporaryDirectory(dir="build/v2") as root:
    job=Path(root).resolve()/"2026-12-22_10-00-00_progress"
    job.mkdir()
    (job/'info').write_text(str(job.parent)+'\nTest\n','utf8')
    (job/'ready').write_text(str(90*60*16000))
    for ch in range(2):
        for i in range(90):
            with (job/f'{ch}-{i}.pcm').open('wb') as f:
                if i%10==0 or i==89:
                    f.seek(32000*(ch+2))
                    f.write(speech)
                f.truncate(60*32000)
    start=time.monotonic()
    with subprocess.Popen(['build/v2/app/Engine.exe',job],stdout=subprocess.PIPE,text=True) as p:
        values=[int(line) for line in p.stdout]
        assert p.wait(timeout=30)==0
    assert values==sorted(values) and set(values)==set(range(1,100))
    text=Path((job/'done').read_text('utf8')).read_text('utf8')
    assert text.count('лукоморья дуб')==20 and text.count('] Я')==10 and text.count('] Собеседники')==10
    print('90 min x 2, 20 speech samples, 1..99, events',len(values),'elapsed',round(time.monotonic()-start,2))
