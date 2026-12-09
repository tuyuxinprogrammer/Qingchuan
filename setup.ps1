param([switch]$AI,[switch]$GPU)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
foreach($name in 'ffmpeg','ffprobe','python'){
    if(!(Get-Command "$name.exe" -ErrorAction SilentlyContinue) -and !(Test-Path "$HOME\.local\bin\$name.exe")){
        throw "Missing $name.exe. See README.md."
    }
}
& .\src\build.ps1
if(!$AI -and !$GPU){Write-Host 'Built. Run QingZhuan from the project folder.';return}
$py=if(Test-Path "$HOME\.local\bin\python.exe"){"$HOME\.local\bin\python.exe"}else{(Get-Command python.exe).Source}
& $py -c "import struct,sys;sys.exit(0 if sys.version_info[:2] in [(3,10),(3,11)] and struct.calcsize('P')==8 else 1)"
if($LASTEXITCODE){throw 'AI setup requires 64-bit Python 3.10 or 3.11.'}
& $py -m pip install --only-binary=:all: --upgrade --target runtime/speech -r requirements.txt
if($LASTEXITCODE){throw 'AI dependency installation failed'}
if($GPU){
    & $py -m pip install --only-binary=:all: --no-deps --upgrade --target runtime/directml onnxruntime-directml==1.23.0
    if($LASTEXITCODE){throw 'DirectML installation failed. Retry with -AI for CPU only.'}
}
function Get-Model($Url,$Dest,$Expected){
    if((Test-Path -LiteralPath $Dest) -and (Get-FileHash -LiteralPath $Dest).Hash -eq $Expected){return}
    $temp="$Dest.$([Guid]::NewGuid()).part"
    try{
        Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $temp
        if((Get-FileHash -LiteralPath $temp).Hash -ne $Expected){throw "SHA-256 mismatch for $Dest"}
        Move-Item -LiteralPath $temp -Destination $Dest -Force
    }finally{if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp}}
}
[void](New-Item -Type Directory -Force runtime/model)
$base='https://huggingface.co/Systran/faster-whisper-tiny/resolve/d90ca5fe260221311c53c58e660288d3deb8d356'
Get-Model "$base/config.json" 'runtime/model/config.json' 'A73A28CDFE1C43CCC7202FA333D1F89C202477271407AE9A7F19AFA52039CAC8'
Get-Model "$base/model.bin" 'runtime/model/model.bin' 'DCB76C6586FC06CBDAC6DD21F14CFD129CC4CDD9DCE19BF4FFA62E59CBE6E6D1'
Get-Model "$base/tokenizer.json" 'runtime/model/tokenizer.json' 'FB7B63191E9BB045082C79FD742A3106A12C99513AB30DF4A0D47FA6CB6FD0AB'
Get-Model "$base/vocabulary.txt" 'runtime/model/vocabulary.txt' '34CE3FE1C5041027B3F8D42912270993F986DBC4BB34CF27F951E34A1E453913'
Get-Model 'https://github.com/TRvlvr/model_repo/releases/download/all_public_uvr_models/UVR-MDX-NET-Inst_HQ_3.onnx' 'runtime/UVR-MDX-NET-Inst_HQ_3.onnx' '317554B07FE1EA5279A77F2B1520A41EA4B93432560C4FFD08792C30FDDF9ADC'
Write-Host 'AI components installed.'
