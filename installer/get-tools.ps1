# Puts the helper programs into <target>\tools. Versions and SHA-256 are fixed here.
param([Parameter(Mandatory)][string]$Target)
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'
$tmp = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid()); New-Item -ItemType Directory $tmp | Out-Null
function Get-Checked($url, $hash) {
  $f = Join-Path $tmp (Split-Path $url -Leaf)
  Invoke-WebRequest $url -OutFile $f
  if ((Get-FileHash $f -Algorithm SHA256).Hash -ne $hash) { throw "Wrong checksum: $url" }
  $f
}
$seven = 'https://github.com/ip7z/7zip/releases/download/26.07/'; $pea = 'https://github.com/peazip/PeaZip/releases/download/'
$small = Get-Checked ($seven + '7zr.exe') '62eaefc9b69b9e9946438f552ba465521988c10611ed5e703e6bbb15747f2beb'
$full  = Get-Checked ($seven + '7z2607-x64.exe') '8e060d5a418d7f546bfe731676c8eccf7955f529f17b15a33bf4059200c37e49'
$new   = Get-Checked ($pea + '11.5.0/peazip_portable-11.5.0.WIN64.zip') 'b9e438e3c1b252a57407fce4abc08d3b398b25c4ad8825fd09867ba9967d5c20'
$old   = Get-Checked ($pea + '5.7.0/peazip_portable-5.7.0.WIN64.zip') '6715ac0c41dc8265450ffa29ceea6466feb92675019e18b6eb03d50d52e2671f'
$tools = Join-Path $Target 'tools'
foreach ($d in '7zip', 'arc', 'zpaq', 'pea', 'paq', 'omni') { New-Item -ItemType Directory -Force (Join-Path $tools $d) | Out-Null }
& $small x -y "-o$tools\7zip" $full 7z.exe 7z.dll 7z.sfx License.txt | Out-Null
if ($LASTEXITCODE -ne 0) { throw '7-Zip was not unpacked' }
Expand-Archive $new "$tmp\new"; Expand-Archive $old "$tmp\old"
$n = (Get-ChildItem "$tmp\new" -Directory)[0].FullName; $o = (Get-ChildItem "$tmp\old" -Directory)[0].FullName; $lic = "$n\res\share\copying"
Copy-Item "$n\res\bin\arc\Arc.exe", "$n\res\bin\arc\facompress.dll", "$n\res\bin\arc\facompress_mt.dll" "$tools\arc"
Copy-Item "$lic\third-parties\arc license.txt" "$tools\arc\License.txt"
Copy-Item "$n\pea.exe" "$tools\pea"; Copy-Item "$lic\copying.txt" "$tools\pea\License.txt"
Copy-Item "$n\res\bin\lpaq\lpaq8.exe", "$o\res\paq\paq8o.exe" "$tools\paq"; Copy-Item "$lic\third-parties\paq COPYING.txt" "$tools\paq\License.txt"
Copy-Item "$PSScriptRoot\bin\zpaq64.exe", "$PSScriptRoot\bin\License.txt" "$tools\zpaq"
# OmniArchiver's own engine for .omni, version 0.5.0
if ((Get-FileHash "$PSScriptRoot\bin\engine.dll" -Algorithm SHA256).Hash -ne '1d64e0b7f70fd9a5758639e61e0fd6c2af90d564ee51d5830912a0d004843ad2') { throw 'Wrong checksum: engine.dll' }
Copy-Item "$PSScriptRoot\bin\engine.dll" "$tools\omni"
Copy-Item "$PSScriptRoot\THIRD-PARTY.txt" $tools
Remove-Item $tmp -Recurse -Force
