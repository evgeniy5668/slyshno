$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
$fx="$env:windir/Microsoft.NET/Framework64/v4.0.30319"
$cc="$fx/csc.exe"
$flags=@('/nologo','/codepage:65001','/unsafe','/optimize','/platform:x64','/win32manifest:product2\app.manifest','/win32icon:build\v2\icon.ico')
$wpf=@("/lib:$fx/WPF",'/r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll')
& $cc @flags @wpf /target:winexe /out:build\v2\app\Panel.exe product2\App.cs product2\Jobs.cs product2\Wasapi.cs product2\Audio.cs
if($LASTEXITCODE){throw 'UI'}
Copy-Item product2/Panel.xaml,product2/OFL.txt build/v2/app
Push-Location build/v2
& ./app/Panel.exe --preview | Out-Null
if($LASTEXITCODE){Get-Content preview-error.txt;throw 'preview'}
Pop-Location
