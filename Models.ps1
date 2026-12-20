$ErrorActionPreference = "Stop"
$hashes = @{
 tiny = "818710568da3ca15689e31a743197b520007872ff9576237bda97bd1b469c3d7"
 base = "422f1ae452ade6f30a004d7e5c6a43195e4433bc370bf23fac9cc591f01a8898"
 small = "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb"
}
foreach ($name in $hashes.Keys) {
 $dest = Join-Path $PSScriptRoot "Desktop/audio/$name.bin"
 if (!(Test-Path $dest)) {
  Invoke-WebRequest -Uri "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-$name-q5_1.bin" -OutFile "$dest.part"
  if ((Get-FileHash "$dest.part").Hash -ne $hashes[$name]) { throw "Incorrect $name model checksum" }
  Move-Item "$dest.part" $dest
 }
 if ((Get-FileHash $dest).Hash -ne $hashes[$name]) { throw "Incorrect $name model checksum" }
}
