Imports System.Diagnostics
Imports System.Drawing
Imports System.IO
Imports System.IO.Pipes
Imports System.Runtime.InteropServices
Imports System.Threading
Imports System.Windows.Forms
Imports Microsoft.Win32

''' <summary>The right-click menu and "opens with OmniArchiver". Everything is written only for this user (HKCU), no administrator is needed.</summary>
Public Module Shell
    Private Const Classes As String = "Software\Classes\"
    Private Const ProgId As String = "OmniArchiver.Archive"
    <DllImport("shell32.dll")>
    Private Sub SHChangeNotify(what As Integer, flags As Integer, a As IntPtr, b As IntPtr)
    End Sub

    Private Sub SetKey(path As String, name As String, value As String)
        Using k = Registry.CurrentUser.CreateSubKey(path) : k.SetValue(name, value) : End Using
    End Sub
    Private Function Command(verb As String) As String
        Return """" & Environment.ProcessPath & """ " & verb & " ""%1"""
    End Function
    Private Sub Verb(root As String, id As String, text As String, verb1 As String, Optional icon As Boolean = False)
        SetKey(root & "\shell\" & id, "MUIVerb", text)
        SetKey(root & "\shell\" & id, "MultiSelectModel", "Player")
        If icon Then SetKey(root & "\shell\" & id, "Icon", """" & Environment.ProcessPath & """,0")
        SetKey(root & "\shell\" & id & "\command", "", Command(verb1))
    End Sub

    Public Function MenuIsOn() As Boolean
        Using k = Registry.CurrentUser.OpenSubKey(Classes & "*\shell\OmniArchiver") : Return k IsNot Nothing : End Using
    End Function
    ''' <summary>The menu points to this copy of the program and not to one that was moved or removed.</summary>
    Public Function MenuIsMine() As Boolean
        Using k = Registry.CurrentUser.OpenSubKey(Classes & "*\shell\OmniArchiver\shell\1zip\command")
            Return If(TryCast(k?.GetValue(""), String), "").Contains(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)
        End Using
    End Function

    Public Sub SetMenu(on1 As Boolean)
        For Each kind In {"*", "Directory"} : Registry.CurrentUser.DeleteSubKeyTree(Classes & kind & "\shell\OmniArchiver", False) : Next
        For Each ext In MenuKinds()
            For Each id In {"OmniArchiver.1here", "OmniArchiver.2to"} : Registry.CurrentUser.DeleteSubKeyTree(Classes & "SystemFileAssociations\" & ext & "\shell\" & id, False) : Next
        Next
        If on1 Then
            For Each kind In {"*", "Directory"}
                Dim top = Classes & kind & "\shell\OmniArchiver"
                SetKey(top, "MUIVerb", T("OmniArchiver: συμπίεση", "OmniArchiver: compress"))
                SetKey(top, "Icon", """" & Environment.ProcessPath & """,0")
                SetKey(top, "SubCommands", "")
                Verb(top, "1zip", T("Αμέσως σε ZIP", "Straight to ZIP"), "--zip")
                Verb(top, "2pack", T("Με επιλογές…", "With options…"), "--add")
            Next
            For Each ext In MenuKinds()
                Dim at = Classes & "SystemFileAssociations\" & ext
                Verb(at, "OmniArchiver.1here", T("Αποσυμπίεση εδώ", "Extract here"), "--extract", True)
                Verb(at, "OmniArchiver.2to", T("Αποσυμπίεση σε…", "Extract to…"), "--extract-to", True)
            Next
        End If
        SHChangeNotify(&H8000000, 0, IntPtr.Zero, IntPtr.Zero)
    End Sub

    Private Function MenuKinds() As IEnumerable(Of String)
        Return Formats.Associated.Concat({".iso", ".cbz", ".cbr", ".cb7"})
    End Function

    Public Function OpensFiles() As Boolean
        Using k = Registry.CurrentUser.OpenSubKey(Classes & ProgId) : Return k IsNot Nothing : End Using
    End Function

    ''' <summary>Double click on archives. If the user has chosen another program in Windows, that choice stays.</summary>
    Public Sub SetOpensFiles(on1 As Boolean)
        If on1 Then
            SetKey(Classes & ProgId, "", T("Συμπιεσμένο αρχείο", "Archive"))
            SetKey(Classes & ProgId & "\DefaultIcon", "", """" & Environment.ProcessPath & """,0")
            SetKey(Classes & ProgId & "\shell\open\command", "", """" & Environment.ProcessPath & """ ""%1""")
            SetKey("Software\OmniArchiver\Capabilities", "ApplicationName", "OmniArchiver")
            SetKey("Software\OmniArchiver\Capabilities", "ApplicationDescription", T("Συμπίεση και αποσυμπίεση αρχείων", "Packs and unpacks files"))
            SetKey("Software\RegisteredApplications", "OmniArchiver", "Software\OmniArchiver\Capabilities")
            For Each ext In Formats.Associated
                SetKey("Software\OmniArchiver\Capabilities\FileAssociations", ext, ProgId)
                SetKey(Classes & ext & "\OpenWithProgids", ProgId, "")
                Using k = Registry.CurrentUser.CreateSubKey(Classes & ext)
                    Dim old = TryCast(k.GetValue(""), String)
                    If old <> ProgId Then
                        If old <> "" Then k.SetValue("OmniArchiver.before", old)
                        k.SetValue("", ProgId)
                    End If
                End Using
            Next
        Else
            For Each ext In Formats.Associated
                Using k = Registry.CurrentUser.OpenSubKey(Classes & ext, True)
                    If k Is Nothing Then Continue For
                    If TryCast(k.GetValue(""), String) = ProgId Then
                        Dim old = TryCast(k.GetValue("OmniArchiver.before"), String)
                        If old <> "" Then k.SetValue("", old) Else k.DeleteValue("", False)
                    End If
                    k.DeleteValue("OmniArchiver.before", False)
                    Using o = k.OpenSubKey("OpenWithProgids", True) : o?.DeleteValue(ProgId, False) : End Using
                End Using
            Next
            Registry.CurrentUser.DeleteSubKeyTree(Classes & ProgId, False)
            Registry.CurrentUser.DeleteSubKeyTree("Software\OmniArchiver", False)
            Using k = Registry.CurrentUser.OpenSubKey("Software\RegisteredApplications", True) : k?.DeleteValue("OmniArchiver", False) : End Using
        End If
        SHChangeNotify(&H8000000, 0, IntPtr.Zero, IntPtr.Zero)
    End Sub

    ' ------------------------------------------------------------ opening things

    Public Sub Start(file As String, Optional args As String = "")
        Try
            Process.Start(New ProcessStartInfo(file, args) With {.UseShellExecute = True})?.Dispose()
        Catch ex As Exception When TypeOf ex Is System.ComponentModel.Win32Exception OrElse TypeOf ex Is FileNotFoundException
            Notice.Show(Nothing, T("Δεν άνοιξε", "It did not open"), ex.Message, True)
        End Try
    End Sub
    ''' <summary>Opens the folder with the file selected, or the folder itself.</summary>
    Public Sub Reveal(p As String)
        If Directory.Exists(p) Then Start(p) Else Start("explorer.exe", "/select,""" & p & """")
    End Sub

    ' ------------------------------------------------------------ several files, one window

    ''' <summary>
    ''' Windows starts the program once for every selected file. The first one collects the files of the others for a moment.
    ''' Nothing = the files went to the first one and this copy can end.
    ''' </summary>
    Public Function Gather(verb As String, files As List(Of String)) As List(Of String)
        Dim id = "OmniArchiver" & verb & "-" & Process.GetCurrentProcess().SessionId & "-" & Environment.UserName, first As Boolean
        Using m As New Mutex(True, "Local\" & id, first)
            If Not first Then
                Try
                    Using c As New NamedPipeClientStream(".", id, PipeDirection.Out, PipeOptions.CurrentUserOnly)
                        c.Connect(1500)
                        Using w As New StreamWriter(c) : w.Write(String.Join(vbLf, files)) : End Using
                        Return Nothing
                    End Using
                Catch ex As Exception When TypeOf ex Is TimeoutException OrElse TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                    Return files ' the first one stopped listening just now
                End Try
            End If
            Try
                Do
                    Using s As New NamedPipeServerStream(id, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous Or PipeOptions.CurrentUserOnly), quiet As New CancellationTokenSource(400)
                        s.WaitForConnectionAsync(quiet.Token).GetAwaiter().GetResult()
                        Using r As New StreamReader(s)
                            files.AddRange(r.ReadToEnd().Split(ControlChars.Lf, StringSplitOptions.RemoveEmptyEntries))
                        End Using
                    End Using
                Loop
            Catch ex As Exception When TypeOf ex Is OperationCanceledException OrElse TypeOf ex Is IOException
            End Try
            m.ReleaseMutex()
            Return files.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        End Using
    End Function
End Module

''' <summary>Windows' own small icons, by the ending of the name.</summary>
Public Module FileIcons
    <StructLayout(LayoutKind.Sequential, CharSet:=CharSet.Unicode)>
    Private Structure SHFILEINFO
        Public hIcon As IntPtr
        Public iIcon As Integer
        Public dwAttributes As UInteger
        <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=260)> Public szDisplayName As String
        <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=80)> Public szTypeName As String
    End Structure
    <DllImport("shell32.dll", CharSet:=CharSet.Unicode)>
    Private Function SHGetFileInfoW(path As String, attr As UInteger, ByRef info As SHFILEINFO, size As UInteger, flags As UInteger) As IntPtr
    End Function
    <DllImport("user32.dll")>
    Private Function DestroyIcon(h As IntPtr) As Boolean
    End Function
    Private ReadOnly Cache As New Dictionary(Of String, (Icon As Bitmap, Kind As String))

    Public Function Find(name As String, isDir As Boolean) As (Icon As Bitmap, Kind As String)
        Dim key = If(isDir, "\", Path.GetExtension(name).ToLowerInvariant()), found As (Icon As Bitmap, Kind As String) = Nothing
        If Cache.TryGetValue(key, found) Then Return found
        Dim i As New SHFILEINFO()
        SHGetFileInfoW("x" & If(isDir, "", key), If(isDir, 16UI, 128UI), i, CUInt(Marshal.SizeOf(Of SHFILEINFO)()), &H100UI Or &H1UI Or &H10UI Or &H400UI)
        If i.hIcon <> IntPtr.Zero Then
            Using ic = Icon.FromHandle(i.hIcon) : found.Icon = ic.ToBitmap() : End Using
            DestroyIcon(i.hIcon)
        End If
        found.Kind = If(i.szTypeName, "")
        Cache(key) = found
        Return found
    End Function
End Module
