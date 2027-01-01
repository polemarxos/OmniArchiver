# The right-click menu on real Windows: asks Explorer's own objects what they show, and presses the commands.
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
$dir = Join-Path ([IO.Path]::GetTempPath()) 'omni menu'; Remove-Item $dir -Recurse -Force -ErrorAction Ignore; New-Item -ItemType Directory "$dir\folder" | Out-Null
1..5000 | Set-Content "$dir\a.txt"; 'b' | Set-Content "$dir\b.txt"; 'c' | Set-Content "$dir\folder\c.txt"
$shell = New-Object -ComObject Shell.Application
function Verbs($name) { @($shell.NameSpace($dir).ParseName($name).Verbs() | ForEach-Object { $_.Name }) }
function Press($name, $text) {
  $v = $shell.NameSpace($dir).ParseName($name).Verbs() | Where-Object { $_.Name -like $text } | Select-Object -First 1
  if (!$v) { throw "No command '$text' on $name. There are: $((Verbs $name) -join ' | ')" }
  $v.DoIt()
}
function Wait-For($file) { for ($i = 0; $i -lt 60; $i++) { if (Test-Path $file) { Start-Sleep 1; return }; Start-Sleep 0.5 }; throw "Did not appear: $file" }
Start-Process $Exe '--register-menu' -Wait
'On a file:   ' + ((Verbs 'a.txt') -join ' | ')
'On a folder: ' + ((Verbs 'folder') -join ' | ')
Press 'folder' '*7z (Ultra)*'; Wait-For "$dir\folder.7z"
'On a 7z:     ' + ((Verbs 'folder.7z') -join ' | ')
Remove-Item "$dir\folder" -Recurse
Press 'folder.7z' '*Extract here*'; Wait-For "$dir\folder\c.txt"
Copy-Item $Exe "$dir\p.exe"
'On an exe:   ' + ((Verbs 'p.exe') -join ' | ')
if (!((Verbs 'p.exe') -like '*Open with OmniArchiver*')) { throw 'No "open" on exe' }
# three files at once: Windows starts the program three times, one archive has to come out
Remove-Item "$dir\*.7z"
foreach ($f in 'a.txt', 'b.txt', 'folder') { Start-Process $Exe "--pack 7z:4 `"$dir\$f`"" }
Wait-For "$dir\omni menu.7z"; Start-Sleep 2
if (@(Get-ChildItem "$dir\*.7z").Count -ne 1) { throw 'More than one archive' }
Start-Process $Exe '--unregister --all' -Wait
if ((Verbs 'a.txt') -like '*7z (Ultra)*') { throw 'The menu stayed' }
'OK'
