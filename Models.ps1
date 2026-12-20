$ErrorActionPreference = "Stop"
$hashes = @{
 "tiny.en" = "c77c5766f1cef09b6b7d47f21b546cbddd4157886b3b5d6d4f709e91e66c7c2b"
 "base.en" = "4baf70dd0d7c4247ba2b81fafd9c01005ac77c2f9ef064e00dcf195d0e2fdd2f"
}
$dir=Join-Path $PSScriptRoot 'Desktop/audio'
foreach ($name in $hashes.Keys) {
 $dest = Join-Path $dir "$name.bin"
 if (!(Test-Path $dest)) {
  Invoke-WebRequest -Uri "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-$name-q5_1.bin" -OutFile "$dest.part"
  if ((Get-FileHash "$dest.part").Hash -ne $hashes[$name]) { throw "Incorrect $name model checksum" }
  Move-Item "$dest.part" $dest
 }
 if ((Get-FileHash $dest).Hash -ne $hashes[$name]) { throw "Incorrect $name model checksum" }
}
$model="vosk-model-small-en-us-0.15"
if (!(Test-Path "$dir/$model/am/final.mdl")) {
 $zip=Join-Path $env:TEMP "NOIR-$([guid]::NewGuid()).zip"
 Invoke-WebRequest "https://alphacephei.com/vosk/models/$model.zip" -OutFile $zip
 if ((Get-FileHash $zip).Hash -ne "30f26242c4eb449f948e42cb302dd7a686cb29a3423a8367f99ff41780942498") {throw "Vosk checksum mismatch"}
 Expand-Archive -LiteralPath $zip -DestinationPath $dir -Force
 Remove-Item -LiteralPath $zip
}
