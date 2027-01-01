# Puts 7-Zip into <target>\tools\7zip. The version and its SHA-256 are fixed here.
param([Parameter(Mandatory)][string]$Target)
$ErrorActionPreference = 'Stop'
$base = 'https://github.com/ip7z/7zip/releases/download/26.07/'
$tmp = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid()); New-Item -ItemType Directory $tmp | Out-Null
foreach ($f in @{ n = '7zr.exe'; h = '62eaefc9b69b9e9946438f552ba465521988c10611ed5e703e6bbb15747f2beb' }, @{ n = '7z2607-x64.exe'; h = '8e060d5a418d7f546bfe731676c8eccf7955f529f17b15a33bf4059200c37e49' }) {
  Invoke-WebRequest ($base + $f.n) -OutFile "$tmp\$($f.n)"
  if ((Get-FileHash "$tmp\$($f.n)" -Algorithm SHA256).Hash -ne $f.h) { throw "Wrong checksum: $($f.n)" }
}
$out = Join-Path $Target 'tools\7zip'; New-Item -ItemType Directory -Force $out | Out-Null
& "$tmp\7zr.exe" x -y "-o$out" "$tmp\7z2607-x64.exe" 7z.exe 7z.dll 7z.sfx License.txt | Out-Null
if ($LASTEXITCODE -ne 0) { throw '7-Zip was not unpacked' }
Remove-Item $tmp -Recurse -Force
