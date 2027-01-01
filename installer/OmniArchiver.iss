; Inno Setup for OmniArchiver: one page of choices, Install, done.
; Installs only for the current user (no administrator) in %LOCALAPPDATA%\Programs. For all users: /ALLUSERS.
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
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
UsePreviousPrivileges=yes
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
greek.Open=Να ανοίγει τα zip, rar, 7z… με διπλό κλικ
english.Open=Open zip, rar, 7z… with a double click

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
Type: filesandordirs; Name: "{app}\tools"

[Code]
function IsWindows11: Boolean;
var v: TWindowsVersion;
begin
  GetWindowsVersionEx(v);
  Result := (v.Major > 10) or ((v.Major = 10) and (v.Build >= 22000));
end;
