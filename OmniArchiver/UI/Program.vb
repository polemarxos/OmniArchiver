Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

Public Module Program
    Private _icon As Icon, _logo As Bitmap
    Public ReadOnly Property AppIcon As Icon
        Get
            If _icon Is Nothing Then
                Using s = GetType(Program).Assembly.GetManifestResourceStream("app.ico") : _icon = New Icon(s) : End Using
            End If
            Return _icon
        End Get
    End Property
    Public ReadOnly Property Logo As Bitmap
        Get
            If _logo Is Nothing Then _logo = New Icon(AppIcon, 256, 256).ToBitmap()
            Return _logo
        End Get
    End Property

    <STAThread>
    Public Function Main(args As String()) As Integer
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2)
        Application.EnableVisualStyles()
        Application.SetCompatibleTextRenderingDefault(False)
        AddHandler Application.ThreadException, Sub(s, e) Notice.Show(Nothing, T("Κάτι πήγε στραβά", "Something went wrong"), e.Exception.Message & vbCrLf & vbCrLf & e.Exception.GetType().Name, True)
        Dim at = Array.IndexOf(args, "--selftest"), test = If(at >= 0 AndAlso at + 1 < args.Length, args(at + 1), "")
        If at >= 0 Then Settings.Persist = False
        Dim prefs = Settings.Load()
        If at >= 0 Then prefs = New Settings With {.Language = If(args.Contains("--en"), "en", "el"), .Looks = If(args.Contains("--dark"), "dark", "light"), .CheckUpdates = False}
        Lang.Greek = If(prefs.Language = "", Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName = "el", prefs.Language = "el")
        Seven.Exe = Path.Combine(AppContext.BaseDirectory, "tools", "7zip", "7z.exe")
        Toolbox.Root = Path.Combine(AppContext.BaseDirectory, "tools")
        Formats.RarExe = FindRar()
        Shell.Quick = prefs.Quick : prefs.ForOmni()
        ProgressForm.LowPriority = prefs.LowPriority

        ' for the installer: menu and double click on or off
        If args.Contains("--unregister") Then
            Shell.SetMenu(False) : Shell.SetOpensFiles(False)
            If args.Contains("--all") AndAlso Shell.FullMenuIsOurs() Then Shell.SetFullMenu(False)
            Return 0
        End If
        If args.Any(Function(a) a.StartsWith("--register-", StringComparison.Ordinal)) Then
            If args.Contains("--register-full") Then Shell.SetFullMenu(True)
            If args.Contains("--register-menu") Then Shell.SetMenu(True)
            If args.Contains("--register-files") Then Shell.SetOpensFiles(True)
            Return 0
        End If

        Looks(prefs)
        Dim verb = If(args.Length > 0 AndAlso args(0).StartsWith("--", StringComparison.Ordinal), args(0), "")
        Dim files = If(at >= 0, New List(Of String), args.Where(Function(a) Not a.StartsWith("--", StringComparison.Ordinal) AndAlso (File.Exists(a) OrElse Directory.Exists(a))).Select(Function(a) Path.GetFullPath(a)).ToList())
        Dim quick = If(verb = "--pack" AndAlso args.Length > 1, args(1), "")
        If files.Count = 1 AndAlso {"--pack", "--add", "--extract", "--extract-to"}.Contains(verb) Then
            files = Shell.Gather(verb & quick, files)
            If files Is Nothing Then Return 0
        End If
        Try
            If files.Count > 0 Then
                Select Case verb
                    Case "--pack" : Jobs.QuickPack(files, quick) : Return 0
                    Case "--extract" : Jobs.Extract(Nothing, files, "", ExtractPlace.Smart, prefs) : Return 0
                    Case "--extract-to"
                        Using d As New ExtractDialog(files) With {.StartPosition = FormStartPosition.CenterScreen, .ShowInTaskbar = True}
                            If d.ShowDialog() = DialogResult.OK Then Jobs.Extract(Nothing, files, d.Folder, d.Place, prefs)
                        End Using
                        Return 0
                End Select
            End If
            Updater.RemoveOld() : Temp.CleanOld()
            ' a portable copy that was moved: the menu follows it
            If at < 0 AndAlso Shell.MenuIsOn() AndAlso Not Shell.MenuIsMine() Then
                Shell.SetMenu(True)
                If Shell.OpensFiles() Then Shell.SetOpensFiles(True)
            End If
            Do
                Using f As New MainForm(prefs, verb, files)
                    f.TestFolder = test
                    Application.Run(f)
                    If Not f.RestartWanted Then Exit Do
                End Using
                files = New List(Of String)
                Dim before = Lang.Greek
                Lang.Greek = prefs.Language = "el" OrElse (prefs.Language = "" AndAlso Lang.Greek)
                If before <> Lang.Greek AndAlso Shell.MenuIsOn() Then Shell.SetMenu(True)
                Looks(prefs)
            Loop
        Finally
            Temp.Clear()
        End Try
        If Updater.Pending Then Updater.Finish()
        Return Environment.ExitCode
    End Function

    Private Sub Looks(prefs As Settings)
        Dim dark1 = prefs.Looks = "dark"
        If prefs.Looks = "" Then
            Using k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")
                dark1 = TypeOf k?.GetValue("AppsUseLightTheme") Is Integer AndAlso CInt(k.GetValue("AppsUseLightTheme")) = 0
            End Using
        End If
        Theme.Dark = dark1
        Application.SetColorMode(If(dark1, SystemColorMode.Dark, SystemColorMode.Classic))
    End Sub

    Private Function FindRar() As String
        For Each v In {"ProgramW6432", "ProgramFiles", "ProgramFiles(x86)"}
            Dim p = Environment.GetEnvironmentVariable(v)
            If p <> "" AndAlso File.Exists(Path.Combine(p, "WinRAR", "Rar.exe")) Then Return Path.Combine(p, "WinRAR", "Rar.exe")
        Next
        Return ""
    End Function
End Module
