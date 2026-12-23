"""Run from project root after preparing dependencies in build/mac."""
from pathlib import Path
import os,struct,subprocess,shutil,plistlib,wave,base64,zipfile,hashlib
from PIL import Image,ImageDraw
b=Path("build/mac")
lib=next(b.glob("sherpa-*/lib"))
out=Path("dist/Mac")
src=Path("build/v2/app")
bundle=b/"package/Слышно.app"
contents=bundle/"Contents"
res=contents/"Resources"
exe=contents/"MacOS/Slyshno"
frameworks=contents/"Frameworks"
stubs=b/"stubs"
for p in (out,res,exe.parent,frameworks,stubs):p.mkdir(exist_ok=True,parents=True)
os.environ.update(ZIG_GLOBAL_CACHE_DIR=str((b/"cache").resolve()),ZIG_LOCAL_CACHE_DIR=str((b/"local").resolve()))
classes={
 "AppKit":"NSBezierPath NSAlert NSRunningApplication NSApplication NSButton NSColor NSFont NSImage NSImageView NSOpenPanel NSScreen NSStatusBar NSTextField NSView NSVisualEffectView NSWindow NSWorkspace",
 "Foundation":"NSArray NSAttributedString NSBundle NSData NSDate NSDateFormatter NSDictionary NSFileManager NSMutableArray NSMutableString NSProcessInfo NSString NSTask NSTimer NSURL NSUUID NSUserDefaults",
 "AVFoundation":"AVCaptureDevice","ServiceManagement":"SMAppService",
 "ScreenCaptureKit":"SCContentFilter SCShareableContent SCStream SCStreamConfiguration","objc":"NSObject"}
extra={
 "Carbon":"GetApplicationEventTarget InstallEventHandler GetEventParameter RegisterEventHotKey UnregisterEventHotKey RemoveEventHandler",
 "AppKit":"NSForegroundColorAttributeName NSFontAttributeName",
 "Foundation":"NSClassFromString NSHomeDirectory NSTemporaryDirectory",
 "AVFoundation":"AVMediaTypeAudio",
 "CoreMedia":"CMAudioFormatDescriptionCreate CMBlockBufferCreateWithMemoryBlock CMAudioSampleBufferCreateReadyWithPacketDescriptions CMAudioFormatDescriptionGetStreamBasicDescription CMSampleBufferDataIsReady CMSampleBufferCopyPCMDataIntoAudioBufferList CMSampleBufferGetDataBuffer CMBlockBufferGetDataLength CMBlockBufferCopyDataBytes CMSampleBufferGetFormatDescription CMSampleBufferGetNumSamples CMSampleBufferGetPresentationTimeStamp CMTimeGetSeconds CMTimeMake",
 "CoreFoundation":"kCFAllocatorNull CFRelease __CFConstantStringClassReference",
 "objc":"_objc_empty_cache "+" ".join("objc_"+x for x in "alloc autoreleasePoolPop autoreleasePoolPush autoreleaseReturnValue copyWeak destroyWeak getProperty initWeak loadWeakRetained msgSend msgSendSuper2 msgSend_stret release retain retainAutoreleasedReturnValue retainBlock setProperty_atomic_copy storeStrong sync_enter sync_exit unsafeClaimAutoreleasedReturnValue".split())}
def compile_app():
    flags=[]
    for name in sorted(classes.keys()|extra.keys()):
        version='C' if name in ('AppKit','Foundation') else 'A'
        path='/usr/lib/libobjc.A.dylib' if name=='objc' else f'/System/Library/Frameworks/{name}.framework/Versions/{version}/{name}'
        syms=['_'+x for x in extra.get(name,'').split()]
        for x in classes.get(name,'').split():
            syms.extend(['_OBJC_CLASS_$_'+x,'_OBJC_METACLASS_$_'+x])
        symbols=', '.join(repr(x) for x in syms)
        (stubs/f'lib{name}.tbd').write_text(f"""--- !tapi-tbd
tbd-version: 4
targets: [ arm64-macos, x86_64-macos ]
install-name: '{path}'
current-version: 1.0
exports:
  - targets: [ arm64-macos, x86_64-macos ]
    symbols: [ {symbols} ]
...
""")
        flags.append('-l'+name)
    fat=bytearray(struct.pack('>II',0xcafebabe,2)+bytes(40))
    for i,arch in enumerate(('x86_64','aarch64')):
        thin=b/arch
        progress=b/(arch+'-progress.o')
        subprocess.run([b/'tool/ziglang/zig.exe','cc','-target',arch+'-macos.15.0','-std=c++17','-O2','-g0','-c','shared/Progress.cpp','-o',progress],check=True)
        subprocess.run([b/'tool/ziglang/zig.exe','cc','-target',arch+'-macos.15.0','-Wall','-Wextra','-Wno-unused-parameter','-fobjc-arc','-fblocks','-DCROSS_BUILD','-O2','-g0','-Iwork/runtime/sherpa_onnx/include','mac/App.m',progress,'-L'+str(stubs),*flags,'-L'+str(lib),'-lsherpa-onnx-c-api','-Wl,-headerpad,0x1000,-rpath,@executable_path/../Frameworks','-o',thin],check=True)
        data=thin.read_bytes()
        fat.extend(bytes(-len(fat)%16384))
        struct.pack_into('>IIIII',fat,8+20*i,*struct.unpack_from('<II',data,4),len(fat),len(data),14)
        fat.extend(data)
    exe.write_bytes(fat)
if __name__=='__main__':compile_app()


