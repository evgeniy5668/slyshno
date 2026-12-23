from build import *
import numpy as np

def icon():
    y,x=np.mgrid[0:1024,0:1024]/1024
    t=np.clip(.05+x*.62+y*.37,0,1)
    colors=[(82,241,255),(65,155,255),(59,56,237),(126,47,218),(213,143,255)]
    rgb=[np.interp(t,np.linspace(0,1,len(colors)),c) for c in zip(*colors)]
    img=Image.fromarray(np.stack(rgb,axis=-1).astype('uint8')).convert('RGBA')
    mask=Image.new('L',img.size)
    ImageDraw.Draw(mask).rounded_rectangle((100,100,924,924),190,255)
    img.putalpha(mask)
    d=ImageDraw.Draw(img)
    d.rounded_rectangle((104,104,920,920),186,outline='#b9ccff',width=5)
    for i,x in enumerate((259,464,669)):
        d.rounded_rectangle((x,[412,224,332][i],x+96,[683,800,600][i]),48,'white')
    img.save(res/'AppIcon.icns')

def prepare():
    icon()
    info=dict(CFBundleName='Слышно',CFBundleDisplayName='Слышно',CFBundleExecutable='Slyshno',
        CFBundleDevelopmentRegion='ru',CFBundleIdentifier='ru.slyshno.Prism',CFBundleInfoDictionaryVersion='6.0',
        CFBundleIconFile='AppIcon.icns',CFBundlePackageType='APPL',CFBundleShortVersionString='2.3.0',CFBundleVersion='7',
        NSServices=[dict(NSMenuItem={'default':'Открыть Слышно'},NSMessage='openSlyshno',
                         NSPortName='Слышно',NSRequiredContext={})],
        LSMinimumSystemVersion='15.0',LSUIElement=True,NSHighResolutionCapable=True,
        NSMicrophoneUsageDescription='Чтобы записать ваш голос и показать уровень микрофона.',
        NSScreenCaptureUsageDescription='Для звука встречи. Изображение экрана не сохраняется.',
        NSAudioCaptureUsageDescription='Чтобы слышать участников звонка и проверить звук Mac.')
    (contents/'Info.plist').write_bytes(plistlib.dumps(info))
    for file in ('model.int8.onnx','tokens.txt'):
        if hashlib.sha256((src/file).read_bytes()).hexdigest() not in Path('mac/Worker.m').read_text('utf8'):
            raise ValueError('Unexpected model asset: '+file)
    for f in ('libsherpa-onnx-c-api.dylib','libonnxruntime.dylib'):shutil.copyfile(lib/f,frameworks/f)
    for f in 'Logo.png Glass.png model.int8.onnx tokens.txt LICENSE GigaAM-LICENSE.txt ORT-LICENSE ORT-ThirdPartyNotices.txt'.split():
        shutil.copyfile(src/f,res/f)
    with wave.open('work/GigaAM-v3/example.wav') as f:
        assert f.getparams()[:4]==(1,2,16000,180640)
        (res/'example.pcm').write_bytes(f.readframes(180640))
    html=Path('mac/Start.html').read_text('utf8')
    html=html.replace('%%WAV%%','data:audio/wav;base64,'+base64.b64encode(Path('work/GigaAM-v3/example.wav').read_bytes()).decode())
    for f in ['Logo','Glass']:
        html=html.replace('%%'+f+'%%','data:image/png;base64,'+base64.b64encode((src/(f+'.png')).read_bytes()).decode())
    (res/'Start.html').write_text(html,encoding='utf8')
    shutil.copyfile(res/'Start.html',out/'Начать.html')
    shutil.copyfile('mac/Versions.txt',res/'Versions.txt')

def package():
    tool=next((b/'sign').rglob('rcodesign.exe'))
    subprocess.run([tool,'sign',bundle],check=True)
    from verify import verify
    verify(contents)
    archive=out/'Slyshno-Mac-2.3.0.zip'
    with zipfile.ZipFile(archive,'w') as z:
        for f in [out/'Начать.html',*sorted(bundle.rglob('*'))]:
            if not f.is_file():continue
            zi=zipfile.ZipInfo(f.name if f.parent==out else f.relative_to(bundle.parent).as_posix())
            zi.create_system=3
            zi.external_attr=(0o100755 if f==exe or f.suffix=='.dylib' else 0o100644)<<16
            z.writestr(zi,f.read_bytes(),compress_type=zipfile.ZIP_DEFLATED,compresslevel=5)
    with zipfile.ZipFile(archive) as z:
        assert z.testzip() is None
        assert z.read("Начать.html")==z.read("Слышно.app/Contents/Resources/Start.html")
        assert not any(name.lower().endswith((".exe",".dll",".obj",".log")) for name in z.namelist())
        for f in (exe,*frameworks.glob('*.dylib')):
            key=f.relative_to(bundle.parent).as_posix()
            assert z.getinfo(key).external_attr>>16==0o100755
            assert z.read(key)==f.read_bytes()
    (out/'SHA256.txt').write_text(''.join(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+f.name+'\n' for f in (archive,out/'Начать.html')),encoding='utf8')
if __name__=='__main__':
    compile_app()
    prepare()
    package()
