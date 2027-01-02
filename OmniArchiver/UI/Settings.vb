Imports System.IO
Imports System.Security.Cryptography
Imports System.Text
Imports System.Text.Json

Public Class Settings
    Public Property Language As String = ""
    ''' <summary>"" = like Windows, "light", "dark".</summary>
    Public Property Looks As String = ""
    Public Property FormatId As String = "7z"
    Public Property Level As Integer = 4
    Public Property Solid7z As Boolean = True
    ''' <summary>.omni has its own four levels and its own choices.</summary>
    Public Property OmniLevel As Integer = 1
    Public Property OmniSolid As Integer = 1
    Public Property OmniRecovery As Integer
    Public Property OmniThreads As Integer
    Public Property OpenFolder As Boolean = True
    Public Property LowPriority As Boolean
    Public Property CheckUpdates As Boolean = True
    ''' <summary>What the right-click menu packs to without questions: "format:level".</summary>
    Public Property Quick As New List(Of String) From {"7z:4"}
    Public Property Recent As New List(Of String)
    Public Property Width As Integer
    Public Property Height As Integer

    Public Shared ReadOnly Property Folder As String
        Get
            Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OmniArchiver")
        End Get
    End Property

    ''' <summary>False while the program tests itself: then nothing of the user is read or changed.</summary>
    Public Shared Property Persist As Boolean = True

    Public Shared Function Load() As Settings
        Try
            Dim f = Path.Combine(Folder, "settings.json")
            If Persist AndAlso File.Exists(f) Then Return If(JsonSerializer.Deserialize(Of Settings)(File.ReadAllText(f)), New Settings())
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is JsonException OrElse TypeOf ex Is UnauthorizedAccessException
        End Try
        Return New Settings()
    End Function

    ''' <summary>Files added to an .omni archive are packed the way the last one was made.</summary>
    Public Sub ForOmni()
        Omni.AddLevel = OmniLevel : Omni.AddSolid = OmniSolid : Omni.Threads = OmniThreads
    End Sub

    Public Sub Save()
        If Not Persist Then Return
        Try
            Directory.CreateDirectory(Folder)
            File.WriteAllText(Path.Combine(Folder, "settings.json"), JsonSerializer.Serialize(Me, New JsonSerializerOptions With {.WriteIndented = True}))
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
        End Try
    End Sub

    ''' <summary>
    ''' How fast this computer was in earlier jobs, for the time left: numbers only, no names. Another window of the program
    ''' may have written in the meantime; then the last one wins, which costs nothing but a little knowledge.
    ''' </summary>
    Public Shared Sub KeepSpeeds()
        If Not Persist Then Return
        Dim ours = Path.Combine(Folder, "speeds.txt"), engine = Path.Combine(Folder, "speeds-omni.txt")
        Try
            If File.Exists(ours) Then Speeds.Load(File.ReadAllText(ours))
            If File.Exists(engine) Then OmniEngine.Speeds = File.ReadAllText(engine)
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
        End Try
        AddHandler Speeds.Changed, Sub() Write(ours, Speeds.Save())
        AddHandler OmniEngine.SpeedsChanged, Sub() Write(engine, OmniEngine.Speeds)
    End Sub
    Private Shared Sub Write(f As String, text As String)
        Try
            Directory.CreateDirectory(Folder)
            File.WriteAllText(f, text)
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
        End Try
    End Sub

    Public Sub Remember(file As String)
        Recent.RemoveAll(Function(r) r.Equals(file, StringComparison.OrdinalIgnoreCase))
        Recent.Insert(0, file)
        If Recent.Count > 12 Then Recent.RemoveRange(12, Recent.Count - 12)
        Save()
    End Sub
End Class

Public Class Secret
    Public Property Name As String = ""
    Public Property Password As String = ""
End Class

''' <summary>Saved passwords, locked with the user's Windows account (DPAPI): the file is useless on another account or computer.</summary>
Public Module Vault
    Private _all As List(Of Secret)

    Private ReadOnly Property FilePath As String
        Get
            Return Path.Combine(Settings.Folder, "passwords.dat")
        End Get
    End Property

    Public ReadOnly Property All As List(Of Secret)
        Get
            If _all Is Nothing Then
                _all = New List(Of Secret)
                Try
                    If Settings.Persist AndAlso File.Exists(FilePath) Then
                        _all = JsonSerializer.Deserialize(Of List(Of Secret))(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(FilePath), Nothing, DataProtectionScope.CurrentUser)))
                    End If
                Catch ex As CryptographicException
                    ' another account's file: kept aside, not overwritten
                    Try
                        File.Move(FilePath, FilePath & ".other", True)
                    Catch ex2 As IOException
                    End Try
                Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is JsonException OrElse TypeOf ex Is UnauthorizedAccessException
                End Try
            End If
            Return _all
        End Get
    End Property

    Public Sub Save()
        If Not Settings.Persist Then Return
        Directory.CreateDirectory(Settings.Folder)
        File.WriteAllBytes(FilePath, ProtectedData.Protect(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(All)), Nothing, DataProtectionScope.CurrentUser))
    End Sub

    Public Sub Put(name As String, password As String)
        If password = "" OrElse All.Any(Function(s) s.Password = password) Then Return
        All.Insert(0, New Secret With {.Name = name, .Password = password})
        Save()
    End Sub

    Public Function Passwords() As IEnumerable(Of String)
        Return All.Select(Function(s) s.Password).ToList()
    End Function
End Module
