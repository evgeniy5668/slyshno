$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
New-Item -ItemType Directory -Force build/v2/app,dist/2.3.1 | Out-Null
if(!$PackOnly){
    python work/verify.py
    if($LASTEXITCODE){throw 'verify'}
    python product2/art.py
    if($LASTEXITCODE){throw 'art'}
    & ./product2/native.ps1
}
. ./product2/ui.ps1
Copy-Item product2/README.txt build/v2/app
Copy-Item product2/README.txt dist/2.3.1
python product2/package.py list
if($LASTEXITCODE){throw 'manifest'}
$common=@('/target:winexe','/resource:build\v2\list.txt,List','/r:System.IO.Compression.dll,System.IO.Compression.FileSystem.dll,Microsoft.CSharp.dll')
& $cc @flags @common /define:REMOVE /out:build\v2\app\Remove.exe product2\Setup.cs product2\Update.cs
if($LASTEXITCODE){throw 'uninstaller'}
python product2/package.py zip
if($LASTEXITCODE){throw 'zip'}
$art=@('/resource:build\v2\app\Logo.png,Mark','/resource:build\v2\app\Glass.png,Glass','/resource:build\v2\app\Regular.ttf,Regular','/resource:build\v2\app\Bold.ttf,Bold','/resource:product2\Panel.xaml,UI')
& $cc @flags @wpf @common @art /resource:build\v2\payload.zip,Payload /resource:build\v2\digests.txt,Digests /out:dist\2.3.1\Slyshno-Setup.exe product2\Setup.cs product2\Update.cs product2\InstallView.cs
if($LASTEXITCODE){throw 'setup'}
python product2/package.py hashes
Get-ChildItem dist/2.3.1
