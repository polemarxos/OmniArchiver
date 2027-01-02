; Inno Setup for OmniArchiver. Asks who it is for and where, then one page of choices.
; Only for me (no administrator): %LOCALAPPDATA%\Programs. For everyone: Program Files. Silent: /CURRENTUSER or /ALLUSERS, /DIR=.
; Both questions come also over an older copy. If the answer changes, the older copy is removed (see [Code]).
; The app updates itself in this folder, so in an all-users install the folder is writable for users.
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\app"
#endif

[Setup]
AppId={{3C9E51A7-08BD-4F26-B1D4-6A72E0F95C18}
AppName=OmniArchiver
AppVersion={#AppVersion}
AppVerName=OmniArchiver {#AppVersion}
AppPublisher=polemarxos
DefaultDirName={autopf}\OmniArchiver
DisableWelcomePage=yes
DisableDirPage=no
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline dialog
UsePreviousPrivileges=no
ShowLanguageDialog=no
OutputDir=..\dist
OutputBaseFilename=OmniArchiver-Setup-{#AppVersion}
SetupIconFile=..\OmniArchiver\app.ico
UninstallDisplayIcon={app}\OmniArchiver.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
CloseApplications=yes
RestartApplications=no
ChangesAssociations=yes

[Languages]
Name: "greek"; MessagesFile: "Greek.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
greek.InWindows=Μέσα στα Windows
english.InWindows=In Windows
greek.Menu=Εντολές στο δεξί κλικ (συμπίεση σε 7z Ultra, αποσυμπίεση εδώ, άνοιγμα…)
english.Menu=Commands in the right-click menu (compress to 7z Ultra, extract here, open…)
greek.Full=Windows 11: οι εντολές με ένα δεξί κλικ (φέρνει το παλιό, πλήρες μενού των Windows)
english.Full=Windows 11: the commands with one right click (brings back Windows' old, full menu)
greek.Open=Να ανοίγει τα zip, rar, 7z, omni… με διπλό κλικ
english.Open=Open zip, rar, 7z, omni… with a double click

[Tasks]
Name: "menu"; Description: "{cm:Menu}"; GroupDescription: "{cm:InWindows}"
Name: "full"; Description: "{cm:Full}"; GroupDescription: "{cm:InWindows}"; Flags: unchecked; Check: IsWindows11
Name: "open"; Description: "{cm:Open}"; GroupDescription: "{cm:InWindows}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Dirs]
Name: "{app}"; Permissions: users-modify; Check: IsAdminInstallMode
Name: "{app}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\OmniArchiver"; Filename: "{app}\OmniArchiver.exe"
Name: "{autodesktop}\OmniArchiver"; Filename: "{app}\OmniArchiver.exe"; Tasks: desktopicon

[Run]
; what was not ticked is taken away again, so running Setup once more also changes the choice
Filename: "{app}\OmniArchiver.exe"; Parameters: "--unregister"; Flags: runhidden runasoriginaluser
Filename: "{app}\OmniArchiver.exe"; Parameters: "--register-menu"; Flags: runhidden runasoriginaluser; Tasks: menu
Filename: "{app}\OmniArchiver.exe"; Parameters: "--register-files"; Flags: runhidden runasoriginaluser; Tasks: open
Filename: "{app}\OmniArchiver.exe"; Parameters: "--register-full"; Flags: runhidden runasoriginaluser; Tasks: full
Filename: "{app}\OmniArchiver.exe"; Description: "{cm:LaunchProgram,OmniArchiver}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\OmniArchiver.exe"; Parameters: "--unregister --all"; Flags: runhidden; RunOnceId: "unregister"

[UninstallDelete]
Type: filesandordirs; Name: "{app}\update.new"
Type: files; Name: "{app}\OmniArchiver.exe.old"
; only our own folders: {app} may be a folder the user has chosen
Type: filesandordirs; Name: "{app}\tools\7zip"
; the copy of RAR that the user has added; a rarreg.key of theirs stays
Type: files; Name: "{app}\tools\rar\Rar.exe"
Type: files; Name: "{app}\tools\rar\WinRAR.exe"
Type: files; Name: "{app}\tools\rar\*.SFX"
Type: files; Name: "{app}\tools\rar\RarFiles.lst"
Type: files; Name: "{app}\tools\rar\License.txt"
Type: files; Name: "{app}\tools\rar\Order.htm"
Type: dirifempty; Name: "{app}\tools\rar"
Type: filesandordirs; Name: "{app}\tools\arc"
Type: filesandordirs; Name: "{app}\tools\omni"
Type: filesandordirs; Name: "{app}\tools\paq"
Type: filesandordirs; Name: "{app}\tools\pea"
Type: filesandordirs; Name: "{app}\tools\zpaq"
Type: files; Name: "{app}\tools\THIRD-PARTY.txt"
Type: dirifempty; Name: "{app}\tools"
Type: dirifempty; Name: "{app}"

[Code]
function IsWindows11: Boolean;
var v: TWindowsVersion;
begin
  GetWindowsVersionEx(v);
  Result := (v.Major > 10) or ((v.Major = 10) and (v.Build >= 22000));
end;

// An older copy in another folder, or for the other kind of users, would stay behind as a second program.
procedure RemoveOther(root: Integer);
var key, dir, exe: String; code, i: Integer;
begin
  key := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{3C9E51A7-08BD-4F26-B1D4-6A72E0F95C18}_is1';
  if not RegQueryStringValue(root, key, 'InstallLocation', dir) then exit;
  if CompareText(RemoveBackslashUnlessRoot(dir), RemoveBackslashUnlessRoot(ExpandConstant('{app}'))) = 0 then exit;
  if not RegQueryStringValue(root, key, 'UninstallString', exe) then exit;
  exe := RemoveQuotes(exe);
  if not FileExists(exe) then exit;
  // ShellExec, because the copy for everyone asks Windows for permission
  if ShellExec('', exe, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE, ewWaitUntilTerminated, code) then
    for i := 1 to 60 do begin
      if not FileExists(exe) then break;
      Sleep(500);
    end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then begin
    RemoveOther(HKCU);
    RemoveOther(HKLM64);
  end;
end;
