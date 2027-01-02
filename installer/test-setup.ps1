# Setup on real Windows: only for me, moved to another folder, for everyone, uninstall. Only one copy may be left each time.
param([Parameter(Mandatory)][string]$Setup)
$ErrorActionPreference = 'Stop'
$key = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{3C9E51A7-08BD-4F26-B1D4-6A72E0F95C18}_is1'
$mine = "$env:LOCALAPPDATA\Programs\OmniArchiver"; $moved = "$env:LOCALAPPDATA\Chosen folder\OmniArchiver"; $all = "$env:ProgramFiles\OmniArchiver"
function Install($options) {
  $p = Start-Process $Setup "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=`"$env:TEMP\setup.log`" $options" -PassThru
  # a Setup that waits for something would hold up the build: what it said last, and what is running
  if (!$p.WaitForExit(120000)) { Get-Content "$env:TEMP\setup.log" -Tail 30; Get-CimInstance Win32_Process | Where-Object { $_.CreationDate -gt (Get-Date).AddMinutes(-30) } | Format-Table Name, CommandLine -Wrap | Out-String -Width 250; throw "Setup $options did not end" }
  if ($p.ExitCode -ne 0) { throw "Setup $options ended with $($p.ExitCode)" }
}
function Check($step, $there, $root) {
  foreach ($d in $mine, $moved, $all) { if ((Test-Path "$d\OmniArchiver.exe") -ne ($d -eq $there)) { throw "${step}: wrong copies, $d" } }
  foreach ($r in 'HKCU:', 'HKLM:') { if ((Test-Path "$r\$key") -ne ($r -eq $root)) { throw "${step}: wrong entry in $r" } }
  if ($there) {
    if (!(Test-Path "$there\tools\omni\engine.dll")) { throw "${step}: engine.dll is missing" }
    $c = (Get-Item -LiteralPath 'HKCU:\Software\Classes\*\shell\OmniArchiver\shell\5pack0\command').GetValue('')
    if ($c -notlike "*$there\OmniArchiver.exe*") { throw "${step}: the menu starts $c" }
  } elseif (Test-Path -LiteralPath 'HKCU:\Software\Classes\*\shell\OmniArchiver') { throw "${step}: the menu stayed" }
  "ok  $step"
}
Install '/CURRENTUSER'; Check 'only for me' $mine 'HKCU:'
Install "/CURRENTUSER /DIR=`"$moved`""; Check 'another folder' $moved 'HKCU:'
Set-Content "$moved\mine.txt" 'not from Setup'
Install '/CURRENTUSER'; Check 'same answer again' $moved 'HKCU:'
Install "/ALLUSERS /DIR=`"$all`""; Check 'for everyone' $all 'HKLM:'
if (!(Test-Path "$moved\mine.txt")) { throw 'A file of the user was deleted' }
Start-Process "$all\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -Wait
for ($i = 0; $i -lt 40 -and (Test-Path "$all\OmniArchiver.exe"); $i++) { Start-Sleep 0.5 }; Start-Sleep 1
Check 'uninstalled' '' ''
