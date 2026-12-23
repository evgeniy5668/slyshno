"""Compile independent mutants in an isolated folder. Compilation errors never count as kills."""
from pathlib import Path
import tempfile,subprocess
src=Path('shared/Progress.cpp').read_text('utf8')
cases=[
 ('1 + 49','0 + 49'),('49 * channel','48 * channel'),('48 * consumed','49 * consumed'),
 ('consumed / length','consumed / (length+1)'),('channel < 0','channel < -1'),
 ('channel > 1','channel > 2'),('length <= 0','length <= 1'),
 ('length > maxSamples','length >= maxSamples'),('length > maxSamples','length > maxSamples+1'),
 ('consumed < 0','consumed < -1'),('consumed > length','consumed >= length'),('consumed > length','consumed > length+1')]
test=r'''
int main(){
    constexpr long long max=9676800000LL;
    if(speechProgress(-1,0,1)!=-1 || speechProgress(2,0,1)!=-1 ||
       speechProgress(0,0,0)!=-1 || speechProgress(0,0,max+1)!=-1 ||
       speechProgress(1,-1,10)!=-1 || speechProgress(1,11,10)!=-1)return 1;
    long long sizes[]={1,49,16000,86400000,max};
    for(int ch=0;ch<=1;ch++)for(auto n:sizes){
        int base=ch?50:1;
        if(speechProgress(ch,0,n)!=base || speechProgress(ch,n,n)!=base+48)return 1;
        for(int p=1;p<=48;p++){
            auto first=(p*n+47)/48;
            if(speechProgress(ch,first,n)<base+p || speechProgress(ch,first-1,n)>=base+p)return 1;
        }
    }
    return 0;
}'''
with tempfile.TemporaryDirectory(dir='build') as root:
    tmp=Path(root)
    def run(code):
        file=tmp/'probe.cpp'
        file.write_text(code+test,encoding='utf8')
        exe=tmp/'probe.exe'
        subprocess.run(['build/mac/tool/ziglang/zig.exe','cc','-std=c++17','-O2','-Ishared',file,'-o',exe],check=True)
        return subprocess.run([exe],timeout=5).returncode
    assert run(src)==0
    for a,b in cases:
        assert src.count(a)==1
        assert run(src.replace(a,b))==1,(a,b)
    print('PASS baseline and',len(cases),'killed C++ mutants')
