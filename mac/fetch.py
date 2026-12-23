from pathlib import Path
import urllib.request as u, json, concurrent.futures, hashlib, sys, time
dest=Path("build/mac")
dest.mkdir(exist_ok=True,parents=True)
def get(url):
    for i in range(3):
        try:
            with u.urlopen(url,timeout=180) as f:return f.read()
        except Exception as e: print(url[:60],str(e),flush=True);time.sleep(2)
    raise RuntimeError(url)
def download(name):
    if name=="zig":
        url='https://files.pythonhosted.org/packages/9d/53/b15661c6f4442c0e1ec1223c17f7a47e5cc108cb171bbdadbc675479582d/ziglang-0.14.1-py3-none-win_amd64.whl'
        sha='e4f7e089a44d5ce34181853a90cdb8456e63c6640f5d44b844a117055326c375'
    elif name=="sign":
        url='https://github.com/indygreg/apple-platform-rs/releases/download/apple-codesign/0.29.0/apple-codesign-0.29.0-x86_64-pc-windows-msvc.zip'
        sha='54bb500e2da7a8de02fcae0f331d1cac6e6d7173b4281042ff9c528ba3159aaa'
    else:
        url='https://github.com/k2-fsa/sherpa-onnx/releases/download/v2.0.3/sherpa-onnx-v2.0.3-osx-universal2-shared-no-tts-lib.tar.bz2'
        sha='749acfadb36f044c5bb4fb11903a7fde2f8468cb3c183a05bb881326982d3af7'
    print(name,url,sha,flush=True)
    file=dest/url.split('/')[-1]
    data=file.read_bytes() if file.exists() else get(url)
    if hashlib.sha256(data).hexdigest()!=sha:raise ValueError(name,len(data))
    if not file.exists(): file.write_bytes(data)
    print(name,'OK',len(data),flush=True)
with concurrent.futures.ThreadPoolExecutor(4) as pool:
    list(pool.map(download,['lib','zig','sign']))


# Only verified build tools and libraries are unpacked here.
import tarfile, zipfile
for archive, folder in [('ziglang-0.14.1-py3-none-win_amd64.whl','tool'),('apple-codesign-0.29.0-x86_64-pc-windows-msvc.zip','sign')]:
    with zipfile.ZipFile(dest/archive) as z:
        z.extractall(dest/folder)
with tarfile.open(dest/'sherpa-onnx-v2.0.3-osx-universal2-shared-no-tts-lib.tar.bz2') as t:
    t.extractall(dest, filter='data')
