$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
& "$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /codepage:65001 /unsafe /optimize /out:build\v2\FaultCheck.exe product2\FaultCheck.cs product2\Audio.cs
if($LASTEXITCODE){throw 'audio fault test build'}
& ./build/v2/FaultCheck.exe
if($LASTEXITCODE){throw 'audio fault test'}
& "$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /codepage:65001 /unsafe /optimize /out:build\v2\app\Checks.exe product2\Checks.cs product2\Wasapi.cs product2\Audio.cs product2\Jobs.cs; if($LASTEXITCODE){throw "checks build"}; $test="build/v2/test-"+[guid]::NewGuid(); & build/v2/app/Checks.exe $test work/GigaAM-v3/example.wav | Tee-Object build/v2/checks.txt
if($LASTEXITCODE){throw 'queue'}
python -X utf8 product2/long_progress.py
if($LASTEXITCODE){throw 'long progress'}
python -X utf8 product2/bench.py | Tee-Object build/v2/bench.txt
if($LASTEXITCODE){throw 'benchmark'}
$ErrorActionPreference='Stop'
. ./product2/ui.ps1
New-Item -ItemType Directory -Force build/v2/harness | Out-Null
Copy-Item build/v2/app/*.ttf,build/v2/app/*.png,build/v2/app/Panel.xaml,build/v2/app/Recording.ico,build/v2/app/Слышно.exe build/v2/harness
& $cc @flags @wpf /define:TRAYTEST /main:TrayCheck /out:build\v2\harness\TrayCheck.exe product2\App.cs product2\TrayCheck.cs product2\Jobs.cs product2\Wasapi.cs product2\Audio.cs
if($LASTEXITCODE){throw 'compile'}
Push-Location build/v2/harness
& ./TrayCheck.exe
Get-Content tray.txt -Tail 10
if($LASTEXITCODE){throw 'UI lifecycle'}
Pop-Location
$ErrorActionPreference='Stop'; $test="build/v2/smoke-"+[guid]::NewGuid(); python product2/package.py sample "$test/sample"; python product2/package.py sample "$test/second"; Push-Location $test; & ../../../dist/2.3.1/Slyshno-Setup.exe --selftest | Out-Null; Get-Content install-test.txt; if($LASTEXITCODE){throw 'setup'}; Get-Content Meetings/*.md; python -m zipfile -e ../../../dist/2.3.1/Slyshno-portable.zip portable; & ./portable/Слышно.exe --preview | Out-Null; if($LASTEXITCODE){throw 'preview'}; & ./portable/Engine.exe "$pwd/second"; if($LASTEXITCODE){throw 'ASR'}; $hashes=Get-ChildItem Meetings/*.md | Get-FileHash; if($hashes.Count -ne 2 -or $hashes[0].Hash -ne $hashes[1].Hash){throw 'Mismatch'}; $hashes | Format-Table Hash; Copy-Item Home*.png,Settings*.png,Live*.png,Progress*.png,Paused*.png,Strip*.png,Complete*.png,Error*.png,Stalled*.png,Upgrade*.png,Install*.png ../../../dist/2.3.1; Pop-Location
