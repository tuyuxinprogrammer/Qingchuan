Set-Location (Split-Path $PSScriptRoot -Parent)
[void][IO.Directory]::CreateDirectory((Join-Path (Get-Location) "work"))
$ErrorActionPreference='Stop'
$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('WindowsBase','PresentationCore','PresentationFramework','System.Xaml')|%{if($_ -eq 'System.Xaml'){"/r:$fw\$_.dll"}else{"/r:$fw\WPF\$_.dll"}}
& "$fw\csc.exe" /nologo /codepage:65001 /platform:x64 /optimize+ @refs /out:work\test.exe src\Engine.cs src\Test.cs
if($LASTEXITCODE){throw 'Test build failed'}
if(Test-Path src\App.cs){& "$fw\csc.exe" /nologo /codepage:65001 /platform:x64 /optimize+ @refs /target:winexe /r:System.Windows.Forms.dll /resource:src\Main.xaml,Main.xaml /out:轻转.exe src\Engine.cs src\App.cs}


if($LASTEXITCODE){throw "WPF build failed"}
