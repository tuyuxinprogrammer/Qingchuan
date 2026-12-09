$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
& .\src\build.ps1
$dir=New-Item -ItemType Directory (Join-Path work ([Guid]::NewGuid().ToString('N')))
$type=[Reflection.Assembly]::LoadFile((Resolve-Path .\work\test.exe).Path).GetType('Engine')
$convert=$type.GetMethod('ConvertFile')
$log=[Action[string]]{param($s) Write-Host $s}
Push-Location $dir.FullName
try{
    & ffmpeg -v error -f lavfi -i 'color=blue:s=160x120:d=1' -f lavfi -i 'sine=duration=1' -c:v libx264 -c:a aac sample.mp4
    & ffmpeg -v error -i sample.mp4 -frames:v 1 photo.png
    & ffmpeg -v error -f lavfi -i 'sine=duration=1' sample.wav
    & tar.exe -caf files.zip photo.png sample.wav
    "1`n00:00:00,100 --> 00:00:00,800`nHello" | Set-Content sample.srt -Encoding UTF8
    foreach($pair in @('photo.png webp','sample.wav flac','sample.mp4 mkv','files.zip 7z','sample.wav flac')){
        $name,$ext=$pair.Split(' ')
        $path=(Resolve-Path $name).Path
        $before=(Get-FileHash $path).Hash
        $out=$convert.Invoke($null,@($path,$dir.FullName,$ext,$log,$null,$true,$log))
        if(!(Test-Path $out) -or (Get-FileHash $path).Hash -ne $before){throw "Conversion failed: $name"}
    }
    if(!(Test-Path 'sample (2).flac')){throw 'Name collision check failed'}
    $text=& ffmpeg -v error -i sample.mkv -map 0:s:0 -f srt -
    if(!($text -match 'Hello')){throw 'Missing subtitle'}
    Write-Host 'Smoke tests passed.'
}finally{Pop-Location}
