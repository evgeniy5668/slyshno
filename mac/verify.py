"""Offline structural checks. This cannot evaluate Gatekeeper policy."""
import hashlib,struct,plistlib
def digest(b):return hashlib.sha256(b).digest()
def verify(contents):
    seal=(contents/'_CodeSignature/CodeResources').read_bytes()
    sealed=plistlib.loads(seal)['files2']
    for p in (contents/'Resources').iterdir():
        assert sealed['Resources/'+p.name]['hash2']==digest(p.read_bytes()),p
    for p in [contents/'MacOS/Slyshno',*(contents/'Frameworks').iterdir()]:
        data=p.read_bytes()
        assert struct.unpack_from('>II',data)==(0xcafebabe,2)
        cpus=set()
        for i in range(2):
            cpu,sub,o,size,a=struct.unpack_from('>IIIII',data,8+20*i)
            cpus.add(cpu)
            f=data[o:o+size]
            assert len(f)==size and o%(1<<a)==0 and struct.unpack_from('<II',f)==(0xfeedfacf,cpu)
            j=32
            sig=None
            routes=[]
            for _ in range(struct.unpack_from('<I',f,16)[0]):
                cmd,l=struct.unpack_from('<II',f,j)
                if cmd in (12,0x8000001c):
                    link=f[j+struct.unpack_from('<I',f,j+8)[0]:j+l].split(b'\0')[0].decode()
                    if cmd==12 and link.startswith('@rpath/'):assert (contents/'Frameworks'/link[7:]).is_file()
                    elif cmd==12:assert link.startswith(('/System/Library/','/usr/lib/'))
                    else:routes.append(link)
                if cmd==50:assert struct.unpack_from('<I',f,j+12)[0]<=15<<16
                if cmd==29:sig=struct.unpack_from('<I',f,j+8)[0]
                j+=l
            assert sig
            if p.name=='Slyshno':assert '@executable_path/../Frameworks' in routes
            magic,length,count=struct.unpack_from('>III',f,sig)
            assert magic==0xfade0cc0 and sig+length<=size
            offsets=dict(struct.unpack_from('>II',f,sig+12+8*k) for k in range(count))
            start=sig+offsets[0]
            cd=f[start:start+struct.unpack_from('>I',f,start+4)[0]]
            magic,length,ver,flags,h,ident,special,pages,limit,width,kind,platform,power=struct.unpack_from('>9I4B',cd)
            assert magic==0xfade0c02 and flags&2 and width==32 and kind==2 and limit==sig
            step=1<<power
            assert pages==(limit+step-1)//step
            for k in range(pages):
                assert digest(f[k*step:min(limit,(k+1)*step)])==cd[h+k*32:h+(k+1)*32]
            if p.name=='Slyshno':
                assert cd[h-32:h]==digest((contents/'Info.plist').read_bytes())
                assert cd[h-96:h-64]==digest(seal)
            else:assert digest(cd)[:20].hex() in sealed['Frameworks/'+p.name]['requirement']
            print(p.name,hex(cpu),pages,'pages OK')
        assert cpus=={0x1000007,0x100000c}
