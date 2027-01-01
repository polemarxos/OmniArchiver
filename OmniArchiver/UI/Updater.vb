Imports System.IO
Imports System.IO.Compression
Imports System.Net.Http
Imports System.Security.Cryptography
Imports System.Text.Json
Imports System.Threading.Tasks

Public Class UpdateInfo
    Public Property Version As Version
    Public Property Notes As String = ""
    Public Property ZipUrl As String = ""
    Public Property SumsUrl As String = ""
End Class

''' <summary>
''' Self-update from GitHub Releases. Takes the portable zip by its exact name (never the installer), checks it against
''' SHA256SUMS.txt, then swaps the program and its tools folder.
''' </summary>
Public Module Updater
    Private Const Repo As String = "polemarxos/OmniArchiver"
    Private Const ZipName As String = "OmniArchiver-win-x64.zip"
    Private Const ExeName As String = "OmniArchiver.exe"
    Public Property Pending As Boolean

    Private ReadOnly Property Fresh As String
        Get
            Return Path.Combine(AppContext.BaseDirectory, "update.new")
        End Get
    End Property
    Public Function Current() As Version
        Return GetType(Updater).Assembly.GetName().Version
    End Function
    Public ReadOnly Property IsBeta As Boolean
        Get
            Return GetType(Updater).Assembly.GetCustomAttributes(GetType(Reflection.AssemblyMetadataAttribute), False).
                Cast(Of Reflection.AssemblyMetadataAttribute)().Any(Function(a) a.Key = "Beta" AndAlso a.Value = "true")
        End Get
    End Property
    ''' <summary>What people see: 1.1.0 or 1.1.0 beta.</summary>
    Public Function ShownVersion() As String
        Return Current().ToString(3) & If(IsBeta, " beta", "")
    End Function
    Private Function Client() As HttpClient
        Dim c As New HttpClient With {.Timeout = TimeSpan.FromMinutes(15)}
        c.DefaultRequestHeaders.UserAgent.ParseAdd("OmniArchiver/" & Current().ToString(3))
        Return c
    End Function

    ''' <summary>The newer release, or Nothing. A beta copy also takes newer betas, which GitHub leaves out of "latest".</summary>
    Public Async Function CheckAsync() As Task(Of UpdateInfo)
        Using c = Client()
            c.Timeout = TimeSpan.FromSeconds(20)
            Using r = Await c.GetAsync("https://api.github.com/repos/" & Repo & "/releases?per_page=30")
                If r.StatusCode = Net.HttpStatusCode.NotFound Then Return Nothing
                r.EnsureSuccessStatusCode()
                Using doc = JsonDocument.Parse(Await r.Content.ReadAsStringAsync())
                    Dim root = UpdateLogic.Newest(doc.RootElement, IsBeta)
                    If root.ValueKind <> JsonValueKind.Object Then Return Nothing
                    Dim info As New UpdateInfo With {.Version = UpdateLogic.ParseVersion(root.GetProperty("tag_name").GetString()), .Notes = If(root.GetProperty("body").GetString(), "")}
                    Dim cut = info.Notes.IndexOf(vbLf & "---", StringComparison.Ordinal)
                    If cut > 0 Then info.Notes = info.Notes.Substring(0, cut)
                    info.Notes = info.Notes.Trim()
                    For Each a In root.GetProperty("assets").EnumerateArray()
                        Dim name = a.GetProperty("name").GetString(), url = a.GetProperty("browser_download_url").GetString()
                        If Not url.StartsWith("https://github.com/" & Repo & "/releases/download/", StringComparison.OrdinalIgnoreCase) Then Continue For
                        If name = ZipName Then info.ZipUrl = url
                        If name = "SHA256SUMS.txt" Then info.SumsUrl = url
                    Next
                    Return If(info.ZipUrl <> "" AndAlso info.SumsUrl <> "" AndAlso UpdateLogic.IsNewer(info.Version, Current()), info, Nothing)
                End Using
            End Using
        End Using
    End Function

    ''' <summary>Downloads next to the program. Finish puts it in place when the window has closed.</summary>
    Public Sub Download(w As Work, info As UpdateInfo)
        w.Stage = T("Λήψη", "Downloading")
        Dim zip = Path.Combine(Temp.NewFolder(), ZipName)
        Try
            Using c = Client()
                Dim expected = UpdateLogic.HashFromSums(c.GetStringAsync(info.SumsUrl, w.Token).GetAwaiter().GetResult(), ZipName)
                Using r = c.GetAsync(info.ZipUrl, HttpCompletionOption.ResponseHeadersRead, w.Token).GetAwaiter().GetResult()
                    r.EnsureSuccessStatusCode()
                    Using src = r.Content.ReadAsStream(w.Token), dst = File.Create(zip) : w.Copy(src, dst, r.Content.Headers.ContentLength.GetValueOrDefault()) : End Using
                End Using
                Using s = File.OpenRead(zip)
                    If expected = "" OrElse System.Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant() <> expected Then Throw New UserException(T("Η ενημέρωση δεν πέρασε τον έλεγχο γνησιότητας. Δοκίμασε αργότερα.", "The update did not pass the checksum check. Try again later."))
                End Using
            End Using
        Catch ex As HttpRequestException
            Throw New UserException(T("Η λήψη σταμάτησε. Δοκίμασε ξανά.", "The download stopped. Try again.") & vbCrLf & ex.Message)
        End Try
        Unpack(zip)
    End Sub
    Friend Sub Unpack(zip As String)
        If Directory.Exists(Fresh) Then Directory.Delete(Fresh, True)
        ZipFile.ExtractToDirectory(zip, Fresh)
        If Not File.Exists(Path.Combine(Fresh, ExeName)) Then Throw New UserException(T("Η ενημέρωση δεν είναι ολόκληρη.", "The update is not complete."))
        Pending = True
    End Sub

    ''' <summary>Swaps the files and starts the new version. A running exe can be renamed but not overwritten.</summary>
    Public Sub Finish()
        Dim exe = Environment.ProcessPath
        Try
            For Each f In Directory.GetFiles(Fresh, "*", SearchOption.AllDirectories)
                Dim target = Path.Combine(AppContext.BaseDirectory, Path.GetRelativePath(Fresh, f))
                If target.Equals(exe, StringComparison.OrdinalIgnoreCase) Then Continue For
                Directory.CreateDirectory(Path.GetDirectoryName(target))
                Try
                    File.Move(f, target, True)
                Catch ex As Exception When File.Exists(target) AndAlso (TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException)
                    File.Move(target, target & ".old", True) : File.Move(f, target) ' the engine of .omni is part of this program while it runs
                End Try
            Next
            File.Move(exe, exe & ".old", True)
            File.Move(Path.Combine(Fresh, ExeName), exe)
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            If Not File.Exists(exe) AndAlso File.Exists(exe & ".old") Then File.Move(exe & ".old", exe)
        End Try
        Diagnostics.Process.Start(New Diagnostics.ProcessStartInfo(exe) With {.UseShellExecute = False})?.Dispose()
    End Sub
    Public Sub RemoveOld()
        Try
            If File.Exists(Environment.ProcessPath & ".old") Then File.Delete(Environment.ProcessPath & ".old")
            If Directory.Exists(Fresh) Then Directory.Delete(Fresh, True)
            If File.Exists(Toolbox.Tool("omni") & ".old") Then File.Delete(Toolbox.Tool("omni") & ".old")
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
        End Try
    End Sub
End Module
