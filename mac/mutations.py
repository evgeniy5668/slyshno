"""Compile independent mutants; only a specific failed check counts as detection."""
import os,subprocess,tempfile,shutil
from pathlib import Path
src=Path(__file__).parent.resolve()
changes={
'Release.h':[('n>65535','n>=65535'),('n*10','n*9'),('value*65536','value*65535'),("!='.'","=='.'"),('return *p?-1:value','return value'),('if(!p)return -1','if(!p)return 0')],
'PanelKeys.h':[
('1UL<<17','1UL<<18'),('1UL<<18','1UL<<19'),('1UL<<19','1UL<<20'),('1UL<<20','1UL<<21'),
('PanelCmd|PanelCtrl))','PanelCmd|PanelShift))'),('mods&(mods-1)','mods'),
('!(mods&~PanelMask)','1'),('123465','123456'),('BQWERY','BQWREY'),
('DefaultPanelKey=15','DefaultPanelKey=14'),('tail)!=2','tail)<2')],
'PCM.h':[
('>=2;', '>2;'),('>=2;', '>=1;'),('storage->missed[channel]=0','storage->missed[channel]+=0'),
('missed[channel]+=','missed[0]+='),('count<1','count<0'),('count>384000','count>384001'),
('nc>32','nc>33'),('width!=2 && width!=4','width!=3 && width!=4'),
('stride!=width*(planar?1:nc)','stride!=width*nc'),('if(!CMSampleBufferDataIsReady','if(CMSampleBufferDataIsReady'),
('mNumberBuffers!=planes','mNumberBuffers>planes'),('mDataByteSize!=bytes/planes','mDataByteSize>bytes/planes'),
('CMBlockBufferGetDataLength(raw)!=bytes','CMBlockBufferGetDataLength(raw)>bytes'),
('return CMBlockBufferCopyDataBytes(raw,0,bytes,storage->bytes);','return code;'),
('sum/nc','sum'),('/32768.f','/16384.f'),('/2147483648.f','/1073741824.f'),
('c*count+offset+i','i*nc+c'),('(offset+i)*nc+c','i*nc+c')],
'Audio.h':[
('hz<8000','hz<=8000'),('hz>384000','hz>384001'),('count<1','count<0'),
('in->cursor>=80','in->cursor>80'),('in->cursor)<80','in->cursor)<=80'),
('if(at++<in->cursor)','if(at++<=in->cursor)'),('in->phase+=16000','in->phase+=15999'),
('isfinite(src[i])?src[i]:0','src[i]'),('v*32768','v*16384'),('if(!pad(in,at))','if(!pad(in,at-1))')],
'Integrity.h':[
('length>10','length>11'),('value<=MAX_SAMPLES','value<MAX_SAMPLES'),('value<=MAX_SAMPLES','value<=MAX_SAMPLES+1'),
('first<0 || second<0','first<0 && second<0'),('first>second','first<second'),
('frames<=MAX_SAMPLES','frames<MAX_SAMPLES'),('frames<=MAX_SAMPLES','frames<=MAX_SAMPLES+1'),
('value*10','value*9'),('if(take<(size_t)need)','if(0)'),('!=take','>take'),('*remaining-=','*remaining+=')]}
def run(tmp,name,source):
    test='check_release.c' if name=='Release.h' else 'check_keys.c' if name=='PanelKeys.h' else 'check_pcm.c' if name=='PCM.h' else 'check_core.c'
    (tmp/name).write_text(source,encoding='utf8')
    exe=tmp/('SlyshnoCoreCheck.exe' if os.name=='nt' else 'probe')
    cmd=['cl.exe','/nologo','/std:c17','/utf-8','/O2',test,'/FeSlyshnoCoreCheck.exe'] if os.name=='nt' else ['cc','-std=c17','-O2',test,'-lm','-o',str(exe)]
    subprocess.run(cmd,cwd=tmp,check=True,stdout=subprocess.DEVNULL)
    return subprocess.run([exe],cwd=tmp,timeout=10,stdout=subprocess.DEVNULL).returncode
with tempfile.TemporaryDirectory() as folder:
    tmp=Path(folder)
    for h in changes:shutil.copyfile(src/h,tmp/h)
    for test in ('check_release.c','check_pcm.c','check_core.c','check_keys.c'):
        code=(src/test).read_text('utf8').replace('#include <assert.h>','#define assert(c) do { if(!(c)) exit(73); } while(0)')
        (tmp/test).write_text(code,encoding='utf8')
    missed=[]
    for h,mutants in changes.items():
        base=(src/h).read_text('utf8')
        assert run(tmp,h,base)==0
        for a,b in mutants:
            assert base.count(a)==1,(h,a)
            status=run(tmp,h,base.replace(a,b))
            if status!=73:missed.append((h,a,b,status))
        (tmp/h).write_text(base,encoding='utf8')
        print(h,len(mutants),'tested',flush=True)
    if missed:raise SystemExit(str(missed))
    print('PASS',sum(map(len,changes.values())),'mutants detected')
