$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
$vc='C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC'
$tools="$vc\Tools\MSVC\14.44.35207"
$sdk='C:\Program Files (x86)\Windows Kits\10'
$ver='10.0.26100.0'
$bin="$tools\bin\Hostx64\x64"
$env:INCLUDE="$tools\include;$sdk\Include\$ver\ucrt;$sdk\Include\$ver\um;$sdk\Include\$ver\shared"
$env:LIB="$tools\lib\x64;$sdk\Lib\$ver\ucrt\x64;$sdk\Lib\$ver\um\x64"
$env:Path="$bin;$sdk\bin\$ver\x64;$env:Path"
$cl=@('/nologo','/std:c++17','/EHsc','/utf-8','/O2','/MT','/W3','/DUNICODE','/D_UNICODE')
New-Item -ItemType Directory -Force build/v2/app | Out-Null
& "$bin\cl.exe" @cl /Iwork\runtime\sherpa_onnx\include product2\Engine.cpp shared\Progress.cpp /Fobuild\v2\ /Febuild\v2\app\Engine.exe /link work\runtime\sherpa_onnx\lib\sherpa-onnx-c-api.lib
if($LASTEXITCODE){throw 'engine'}
Copy-Item work/runtime/sherpa_onnx/lib/onnxruntime.dll,work/runtime/sherpa_onnx/lib/sherpa-onnx-c-api.dll,work/GigaAM-v3/tokens.txt,work/GigaAM-v3/model.int8.onnx,work/GigaAM-v3/GigaAM-LICENSE.txt,work/ORT*,work/runtime/sherpa_onnx-2.0.3.dist-info/licenses/LICENSE build/v2/app
Copy-Item "$vc\Redist\MSVC\14.44.35112\x64\Microsoft.VC143.CRT\*.dll" build/v2/app
Set-Content -Path build/v2/app.rc -Value '1 ICON "build/v2/icon.ico"'
& rc.exe /nologo /fo build\v2\app.res build\v2\app.rc
if($LASTEXITCODE){throw 'resources'}
& "$bin\cl.exe" @cl product2\Tray.cpp /Fobuild\v2\Tray.obj /Febuild\v2\app\Слышно.exe /link /SUBSYSTEM:WINDOWS user32.lib shell32.lib build\v2\app.res /MANIFEST:EMBED /MANIFESTINPUT:product2\app.manifest
if($LASTEXITCODE){throw 'tray'}
