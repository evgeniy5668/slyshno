"""Exercise the actual Mac speech code and public model using the Windows C ABI."""
from pathlib import Path
import tempfile,subprocess,shutil,os
root=Path(__file__).resolve().parents[1]
src=root/'mac'
runtime=root/'work/runtime/sherpa_onnx'
base=(src/'Speech.h').read_text('utf8')
cases=[
    ('offset+first*Frame','offset+first*Frame+Rate'),
    ('(Line){at,channel,copy}','(Line){at,0,copy}'),
    ('if(!good)return 1','if(!good)return 0'),
    ("*p=' '","*p='_'"),
    ('if(!text)return 0','if(!text)return 1'),
    ('remaining<0','remaining<=0'),
    ('if(first>=0)','if(first>nf)'),
    ('remaining>length','remaining!=length'),
]
with tempfile.TemporaryDirectory(dir=root/'build') as folder:
    tmp=Path(folder)
    (tmp/'mac').mkdir()
    # Windows searches the system directory before PATH. Keep the matched DLL pair beside the test.
    for dll in ('sherpa-onnx-c-api.dll','onnxruntime.dll'):
        shutil.copyfile(runtime/'lib'/dll,tmp/dll)
    shutil.copytree(root/'shared',tmp/'shared',ignore=shutil.ignore_patterns('*.py','__pycache__'))
    for name in ('Audio.h','Integrity.h'):shutil.copyfile(src/name,tmp/'mac'/name)
    check=(src/'check.c').read_text('utf8').replace('#include <assert.h>','#define assert(c) do { if(!(c)) exit(73); } while(0)')
    (tmp/'mac/check.c').write_text(check,encoding='utf8')
    def compile(*args):
        subprocess.run(['cl.exe','/nologo','/utf-8','/O2','/MT',*args],cwd=tmp,check=True,stdout=subprocess.DEVNULL)
    compile('/std:c++17','/c','shared/Progress.cpp')
    def run(code):
        (tmp/'mac/Speech.h').write_text(code,encoding='utf8')
        compile('/std:c17','/I'+str(runtime/'include'),'mac/check.c','Progress.obj','/FeSlyshnoSpeechCheck.exe','/link',runtime/'lib/sherpa-onnx-c-api.lib')
        env=dict(os.environ,PATH=str(runtime/'lib')+os.pathsep+os.environ['PATH'])
        return subprocess.run([tmp/'SlyshnoSpeechCheck.exe','example.wav','quick'],cwd=root/'work/GigaAM-v3',env=env,timeout=60,stdout=subprocess.DEVNULL).returncode
    assert run(base)==0
    print('Baseline OK',flush=True)
    missed=[]
    for a,b in cases:
        assert base.count(a)==1,a
        code=run(base.replace(a,b))
        if code!=73:missed.append((a,b,code))
    if missed:raise SystemExit(str(missed))
    print('PASS',len(cases),'speech mutants detected')
