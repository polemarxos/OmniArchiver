# The right-click menu on real Windows: builds the same menu as Explorer, looks into the line "OmniArchiver" and presses its commands.
param([Parameter(Mandatory)][string]$Exe, [string]$Shots = '')
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Threading;
public static class Menus {
  [ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IShellFolder {
    void ParseDisplayName(IntPtr h, IntPtr b, [MarshalAs(UnmanagedType.LPWStr)] string n, IntPtr e, out IntPtr p, IntPtr a); void EnumObjects(IntPtr h, int f, out IntPtr e); void BindToObject(IntPtr p, IntPtr b, ref Guid g, out IntPtr o); void BindToStorage(IntPtr p, IntPtr b, ref Guid g, out IntPtr o);
    void CompareIDs(IntPtr l, IntPtr a, IntPtr b); void CreateViewObject(IntPtr h, ref Guid g, out IntPtr o); void GetAttributesOf(uint n, IntPtr a, IntPtr f); void GetUIObjectOf(IntPtr h, uint n, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] p, ref Guid g, IntPtr r, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
  [ComImport, Guid("000214F4-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IContextMenu2 {
    [PreserveSig] int QueryContextMenu(IntPtr m, uint i, uint first, uint last, uint f); void InvokeCommand(ref Info i); void GetCommandString(IntPtr id, uint t, IntPtr r, IntPtr s, uint n); [PreserveSig] int HandleMenuMsg(uint m, IntPtr w, IntPtr l); }
  [StructLayout(LayoutKind.Sequential)] struct Info { public int size, mask; public IntPtr hwnd, verb, pars, dir; public int show, hot; public IntPtr icon; }
  [DllImport("shell32", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHParseDisplayName(string n, IntPtr b, out IntPtr p, uint i, out uint o);
  [DllImport("shell32", PreserveSig = false)] static extern void SHBindToParent(IntPtr p, ref Guid g, [MarshalAs(UnmanagedType.IUnknown)] out object o, out IntPtr last);
  [DllImport("user32")] static extern IntPtr CreatePopupMenu(); [DllImport("user32")] static extern int GetMenuItemCount(IntPtr m); [DllImport("user32")] static extern IntPtr GetSubMenu(IntPtr m, int i); [DllImport("user32")] static extern uint GetMenuItemID(IntPtr m, int i);
  [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetMenuStringW(IntPtr m, uint i, StringBuilder s, int n, uint f);
  static string Name(IntPtr m, int i) { var b = new StringBuilder(300); GetMenuStringW(m, (uint)i, b, 300, 0x400); return b.ToString().Replace("&", ""); }
  // returns every line "OmniArchiver > command" and presses the one asked for
  public static string[] Look(string[] files, string press) {
    var got = new List<string>(); Exception bad = null;
    var t = new Thread(() => { try {
      var ps = new List<IntPtr>(); IShellFolder folder = null; Guid sf = typeof(IShellFolder).GUID, cm = new Guid("000214E4-0000-0000-C000-000000000046");
      foreach (var f in files) { IntPtr p, last; uint o; object u; SHParseDisplayName(f, IntPtr.Zero, out p, 0, out o); SHBindToParent(p, ref sf, out u, out last); folder = folder ?? (IShellFolder)u; ps.Add(last); }
      object c; folder.GetUIObjectOf(IntPtr.Zero, (uint)ps.Count, ps.ToArray(), ref cm, IntPtr.Zero, out c); var menu = (IContextMenu2)c; var h = CreatePopupMenu(); menu.QueryContextMenu(h, 0, 1, 0x7000, 0);
      for (int i = 0; i < GetMenuItemCount(h); i++) { var n = Name(h, i); var s = GetSubMenu(h, i); if (!n.Contains("OmniArchiver")) continue; if (s == IntPtr.Zero) { got.Add(n); continue; }
        menu.HandleMenuMsg(0x117, s, (IntPtr)i);
        for (int k = 0; k < GetMenuItemCount(s); k++) { var x = Name(s, k); if (x == "") { got.Add("-"); continue; } got.Add(n + " > " + x); if (press != "" && x.Contains(press)) { var v = new Info { size = Marshal.SizeOf<Info>(), verb = (IntPtr)(GetMenuItemID(s, k) - 1), show = 1 }; menu.InvokeCommand(ref v); press = ""; got.Add("pressed"); } } }
      Thread.Sleep(300); GC.KeepAlive(c); } catch (Exception e) { bad = e; } });
    t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); if (bad != null) throw bad; return got.ToArray(); }
}
'@
$dir = Join-Path ([IO.Path]::GetTempPath()) 'omni menu'; Remove-Item $dir -Recurse -Force -ErrorAction Ignore; New-Item -ItemType Directory "$dir\folder" | Out-Null
1..5000 | Set-Content "$dir\a.txt"; 'b' | Set-Content "$dir\b.txt"; 'c' | Set-Content "$dir\folder\c.txt"
function Lines($names, $press = '') { [Menus]::Look(@($names | ForEach-Object { "$dir\$_" }), $press) }
function Press($names, $text) { $l = Lines $names $text; if ($l -notcontains 'pressed') { throw "No command '$text' on $names. There are: $($l -join ' | ')" } }
function Wait-For($file) { for ($i = 0; $i -lt 60; $i++) { if (Test-Path $file) { Start-Sleep 1; return }; Start-Sleep 0.5 }; throw "Did not appear: $file" }
# one line in the menu, these commands inside, nothing twice
function Expect($name, $want) {
  $l = @(Lines $name | Where-Object { $_ -ne '-' }); "$name`: $($l -join ' | ')"
  if ($l | Where-Object { $_ -notlike '*OmniArchiver > *' }) { throw 'A command stands outside the line OmniArchiver' }
  if ($l.Count -ne $want) { throw "Expected $want commands on $name, there are $($l.Count)" }
}
Start-Process $Exe '--register-menu' -Wait
Expect 'a.txt' 2; Expect 'folder' 2
Press 'folder' '7z (Ultra)'; Wait-For "$dir\folder.7z"
Expect 'folder.7z' 5
Remove-Item "$dir\folder" -Recurse
Press 'folder.7z' 'Extract here'; Wait-For "$dir\folder\c.txt"
Start-Process $Exe "--pack omni:1 `"$dir\folder`""; Wait-For "$dir\folder.omni"
Expect 'folder.omni' 5
Remove-Item "$dir\folder" -Recurse
Press 'folder.omni' 'Extract here'; Wait-For "$dir\folder\c.txt"
Copy-Item $Exe "$dir\p.exe"; Expect 'p.exe' 5
# three things at once: Windows starts the program three times, one archive must come out
Remove-Item "$dir\*.7z"
Press 'a.txt', 'b.txt', 'folder' '7z (Ultra)'
Wait-For "$dir\omni menu.7z"; Start-Sleep 2
if (@(Get-ChildItem "$dir\*.7z").Count -ne 1) { throw 'More than one archive' }
if ($Shots) { try { # a picture of the real menu, if Explorer lets itself be driven. The old, full menu also proves the tick for Windows 11.
  Start-Process $Exe '--register-full' -Wait; Stop-Process -Name explorer -Force; Start-Sleep 5
  (New-Object -ComObject WScript.Shell).SendKeys('%')
  Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
  Start-Process explorer.exe "/select,`"$dir\folder.omni`""; Start-Sleep 8
  $a = [Windows.Automation.AutomationElement]
  $i = $a::RootElement.FindAll('Descendants', (New-Object Windows.Automation.PropertyCondition($a::NameProperty, 'folder.omni'))) | Where-Object { $_.Current.ControlType.ProgrammaticName -eq 'ControlType.ListItem' } | Select-Object -First 1
  if (!$i) { throw 'the file is not in the window' }; $i.SetFocus(); $i.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 1
  [Windows.Forms.SendKeys]::SendWait('+{F10}'); Start-Sleep 3
  $c = New-Object Windows.Automation.PropertyCondition($a::NameProperty, 'OmniArchiver')
  $a::RootElement.FindAll('Descendants', $c) | Where-Object { $_.Current.ControlType.ProgrammaticName -eq 'ControlType.MenuItem' } | Select-Object -First 1 | ForEach-Object { 'The full menu has the line OmniArchiver'; $r = $_.Current.BoundingRectangle; [Windows.Forms.Cursor]::Position = New-Object Drawing.Point ([int]($r.X + 60)), ([int]($r.Y + $r.Height / 2)); $_.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand() }
  Start-Sleep 2; $s = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $b = New-Object Drawing.Bitmap $s.Width, $s.Height
  [Drawing.Graphics]::FromImage($b).CopyFromScreen(0, 0, 0, 0, $b.Size); $b.Save("$Shots\menu.png"); [Windows.Forms.SendKeys]::SendWait('{ESC}{ESC}')
} catch { "No picture of the menu: $_" } }
Start-Process $Exe '--unregister --all' -Wait
if (Lines 'a.txt') { throw 'The menu stayed' }
'OK'
exit 0
