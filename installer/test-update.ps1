# An older release updates itself to the newest one on real Windows, by pressing the same buttons a person would.
param([Parameter(Mandatory)][string]$From, [Parameter(Mandatory)][string]$To)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]
$dir = "$env:LOCALAPPDATA\update test"; $exe = "$dir\OmniArchiver.exe"
Invoke-WebRequest "https://github.com/$env:GITHUB_REPOSITORY/releases/download/$From/OmniArchiver-win-x64.zip" -OutFile old.zip
Expand-Archive old.zip $dir
function Version { (Get-Item $exe).VersionInfo.ProductVersion }
function Press([string[]]$names) {
  for ($i = 0; $i -lt 120; $i++) {
    foreach ($p in Get-Process OmniArchiver -ErrorAction Ignore) {
      $mine = New-Object Windows.Automation.PropertyCondition($A::ProcessIdProperty, $p.Id)
      foreach ($w in $A::RootElement.FindAll('Children', $mine)) {
        foreach ($n in $names) {
          $b = $w.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition($A::NameProperty, $n)))
          if ($b) { "press: $n"; $b.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); return }
        }
      }
    }
    Start-Sleep 0.5
  }
  throw "No button: $names"
}
"before: $(Version)"; if ((Version) -notlike "$From*") { throw 'not the old version' }
Start-Process $exe; Start-Sleep 6
Press 'Settings', 'Ρυθμίσεις'; Start-Sleep 2
Press 'Check for a new version', 'Έλεγχος για νέα έκδοση'; Start-Sleep 4
Press 'Update', 'Ενημέρωση'; Start-Sleep 2
Press 'Update now', 'Ενημέρωση τώρα'
for ($i = 0; $i -lt 240 -and (Version) -notlike "$To*"; $i++) { Start-Sleep 0.5 }
"after: $(Version)"; if ((Version) -notlike "$To*") { throw 'not updated' }
Start-Sleep 8
$p = Get-Process OmniArchiver -ErrorAction Ignore
if (!$p) { throw 'the new version did not start' }
if (Test-Path "$dir\update.new") { throw 'update.new stayed' }
"started again: $($p.MainWindowTitle)"; $p | Stop-Process
