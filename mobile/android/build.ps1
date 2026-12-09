param(
 [Parameter(Mandatory=$true)][string]$JavaHome,
 [Parameter(Mandatory=$true)][string]$BuildTools,
 [Parameter(Mandatory=$true)][string]$AndroidJar,
 [Parameter(Mandatory=$true)][string]$Assets,
 [Parameter(Mandatory=$true)][string]$Output
)
$ErrorActionPreference='Stop'
function Check { if($LASTEXITCODE){throw "Android tool failed with exit code $LASTEXITCODE"} }
$base=(Resolve-Path $PSScriptRoot).Path
$bt=(Resolve-Path $BuildTools).Path
$jar=(Resolve-Path $AndroidJar).Path
$java="$JavaHome\bin\java.exe"
$dir=[IO.Directory]::CreateDirectory($Output).FullName
$stage=[IO.Directory]::CreateDirectory((Join-Path $dir ([guid]::NewGuid().ToString('N')))).FullName
foreach($sub in 'res/drawable','assets','classes','dex'){[void][IO.Directory]::CreateDirectory("$stage/$sub")}
Copy-Item "$base/../web/*" "$stage/assets" -Recurse
Copy-Item "$Assets/*" "$stage/assets" -Recurse
Copy-Item "$base/../web/icon.png" "$stage/res/drawable/icon.png"
foreach($file in 'ffmpeg-core.wasm','ffmpeg-core.js','whisper/onnx/encoder_model_quantized.onnx','whisper/onnx/decoder_model_merged_quantized.onnx','transformers.min.js','ort-wasm-simd.wasm'){
 if(!(Test-Path "$stage/assets/$file")){throw "Missing $file"}
}
& "$JavaHome\bin\javac.exe" -encoding UTF-8 -source 8 -target 8 -bootclasspath "$jar;$bt/core-lambda-stubs.jar" -d "$stage/classes" "$base/MainActivity.java" "$base/Playback.java"
Check
$classes=@(Get-ChildItem "$stage/classes" -Recurse -Filter *.class | % FullName)
& $java -cp "$bt/lib/d8.jar" com.android.tools.r8.D8 --release --min-api 28 --lib $jar --output "$stage/dex" @classes
Check
Copy-Item "$base/AndroidManifest.xml" "$stage/AndroidManifest.xml"
Copy-Item $jar "$stage/android.jar"
Push-Location $stage
try {
 & "$bt/aapt2.exe" compile --dir res -o res.zip
 Check
 & "$bt/aapt2.exe" link -o base.apk --manifest AndroidManifest.xml -I android.jar -A assets res.zip
 Check
 Copy-Item dex/classes.dex classes.dex
 & "$bt/aapt.exe" add base.apk classes.dex
 Check
 & "$bt/zipalign.exe" -f -p 4 base.apk aligned.apk
 Check
} finally {Pop-Location}
$key="$dir/signing.p12"
$secret="$dir/signing.xml"
if(!(Test-Path $key)){
 if(!(Test-Path $secret)){
  $random=[guid]::NewGuid().ToString('N')+[guid]::NewGuid().ToString('N')
  ConvertTo-SecureString $random -AsPlainText -Force|Export-Clixml $secret
 }
}
$env:QING_STORE_SECRET=[System.Net.NetworkCredential]::new('',(Import-Clixml $secret)).Password
try{
 if(!(Test-Path $key)){
  & "$JavaHome\bin\keytool.exe" -genkeypair -storetype PKCS12 -keystore $key -storepass:env QING_STORE_SECRET -keypass:env QING_STORE_SECRET -alias qing -keyalg RSA -keysize 3072 -validity 10000 -dname "CN=Qingchuan Android"
  Check
 }
 & $java -jar "$bt/lib/apksigner.jar" sign --ks $key --ks-pass env:QING_STORE_SECRET --out "$dir/Qingchuan-Android.apk" "$stage/aligned.apk"
 Check
 & $java -jar "$bt/lib/apksigner.jar" verify --verbose "$dir/Qingchuan-Android.apk"
 Check
}finally{Remove-Item Env:QING_STORE_SECRET}
Get-FileHash "$dir/Qingchuan-Android.apk"
