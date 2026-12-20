$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$compiler="${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (!(Test-Path $compiler)) {
  choco install innosetup -y --no-progress
  if ($LASTEXITCODE) { throw "Installer dependency unavailable" }
}
$compiler = @($compiler,"$env:ProgramFiles\Inno Setup 6\ISCC.exe","$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (!$compiler) { throw "ISCC.exe missing" }
Get-ChildItem publish/runtimes -Directory | Where-Object Name -ne 'win-x64' | Remove-Item -Recurse -Force
Get-ChildItem publish -File -Filter '*.pdb' | Remove-Item
Copy-Item Notices,Practice.html,docs/guide.md -Destination publish -Recurse -Force
& $compiler /Qp packaging\NOIR.iss
if ($LASTEXITCODE) { throw "Installer compilation failed" }
$setup = (Resolve-Path dist\NOIR-0.5.0-Setup-x64.exe).Path
$hash = (Get-FileHash -Algorithm SHA256 $setup).Hash.ToLowerInvariant()
"$hash  NOIR-0.5.0-Setup-x64.exe" | Set-Content dist\SHA256SUMS.txt -Encoding ascii
if ($env:GITHUB_ACTIONS -ne 'true') { return }
$install="$env:LOCALAPPDATA\Programs\NOIR"
if (Test-Path $install) { throw "Expected clean Windows runner" }
function Invoke-TestProcess([string]$Path,[string]$Arguments) {
  $child=Start-Process -FilePath $Path -ArgumentList $Arguments -PassThru
  if (!$child.WaitForExit(120000) -or $child.ExitCode) { throw "Failed $Path, exit $($child.ExitCode)" }
}
Invoke-TestProcess $setup '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'
foreach ($item in 'NOIR.exe','Core.dll','NOIR.dll','libvosk.dll','audio\tiny.en.bin','audio\base.en.bin','audio\vosk-model-small-en-us-0.15\am\final.mdl') {
  if ((Get-FileHash "publish\$item").Hash -ne (Get-FileHash "$install\$item").Hash) {throw "Mismatch $item"}
}
if (!(Test-Path ([System.IO.Path]::Combine([Environment]::GetFolderPath('Programs'),'NOIR.lnk')))) {throw "Shortcut missing"}
"PASS Per-user setup, Start menu and file integrity" | Set-Content installer-results.txt
$env:NOIR_CI='1'
Invoke-TestProcess "$install\NOIR.exe" '--self-test'
"PASS Installed self-test" | Add-Content installer-results.txt
$desktop=Start-Process "$install\NOIR.exe" -PassThru
if (!$desktop.WaitForInputIdle(20000)) {throw "NOIR failed to launch"}
Start-Sleep -Seconds 3
$desktop.Refresh()
if ($desktop.HasExited -or $desktop.MainWindowTitle -ne "NOIR") {throw "Installed panel not found"}
if (!$desktop.CloseMainWindow() -or !$desktop.WaitForExit(20000)) {throw "Close failed"}
"PASS Installed panel opened and closed" | Add-Content installer-results.txt
Invoke-TestProcess "$install\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
Start-Sleep -Seconds 2
if (Test-Path "$install\NOIR.exe") {throw "Uninstall failed"}
"PASS Uninstall" | Add-Content installer-results.txt
Get-Content installer-results.txt,dist\SHA256SUMS.txt
