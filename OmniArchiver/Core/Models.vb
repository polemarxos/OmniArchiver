Imports System.IO
Imports System.Threading

''' <summary>A problem explained in words the user can act on.</summary>
Public Class UserException
    Inherits Exception
    Public Sub New(message As String)
        MyBase.New(message)
    End Sub
End Class

Public Class ArcItem
    ''' <summary>Path inside the archive, with \ between folders.</summary>
    Public Property Path As String = ""
    Public Property IsDir As Boolean
    Public Property Size As Long
    ''' <summary>-1 = the archive doesn't say (solid 7z).</summary>
    Public Property Packed As Long = -1
    Public Property Modified As Date
    Public Property Crc As String = ""
    Public Property Encrypted As Boolean
    Public Property Method As String = ""
    Public ReadOnly Property Name As String
        Get
            Return Path.Substring(Path.LastIndexOf("\"c) + 1)
        End Get
    End Property
End Class

Public Class ArcInfo
    ''' <summary>7-Zip's name of the format: zip, 7z, Rar5, tar…</summary>
    Public Property Type As String = ""
    Public Property Items As New List(Of ArcItem)
    Public Property Solid As Boolean
    Public Property Comment As String = ""
    Public Property IsVolume As Boolean
    ''' <summary>.omni: size of the recovery record in percent.</summary>
    Public Property Recovery As Integer
    ''' <summary>.omni: the name of the level it was made with, "" = not known.</summary>
    Public Property Level As String = ""
    Public Property PhysicalSize As Long
    Public ReadOnly Property AnyEncrypted As Boolean
        Get
            Return Items.Any(Function(i) i.Encrypted)
        End Get
    End Property
    Public ReadOnly Property TotalSize As Long
        Get
            Return Items.Sum(Function(i) If(i.IsDir, 0L, i.Size))
        End Get
    End Property
    Public ReadOnly Property FileCount As Integer
        Get
            Return Items.Where(Function(i) Not i.IsDir).Count()
        End Get
    End Property
End Class

Public Enum Overwrite
    Ask
    Replace
    Skip
    KeepBoth
End Enum

Public Enum ExtractPlace
    ''' <summary>A folder of its own, unless the archive already has a single top folder or file.</summary>
    Smart
    ''' <summary>Straight into the chosen folder.</summary>
    Here
    ''' <summary>Always a folder with the archive's name.</summary>
    Folder
End Enum

''' <summary>One running job: progress, questions, pause and cancel. The window reads the values with a timer.</summary>
Public Class Work
    Private ReadOnly _cts As New CancellationTokenSource()
    Private ReadOnly _gate As New ManualResetEventSlim(True)
    Private ReadOnly _procs As New List(Of Diagnostics.Process)
    Private _from As Double, _span As Double = 100

    ''' <summary>0-100, or -1 when it is not known.</summary>
    Public Property Percent As Double = -1
    Public Property Stage As String = ""
    Public Property FileName As String = ""
    ''' <summary>Things that did not go perfectly but did not stop the job.</summary>
    Public ReadOnly Property Warnings As New List(Of String)
    Public Property LowPriority As Boolean

    ''' <summary>Asks for a password: (archive name, was the last one wrong) → the password, or Nothing for cancel.</summary>
    Public Property AskPassword As Func(Of String, Boolean, String)
    ''' <summary>Asks what to do with files that exist already: (how many, an example) → the answer, or Ask for cancel.</summary>
    Public Property AskOverwrite As Func(Of Integer, String, Overwrite)
    ''' <summary>Saved passwords, tried before asking.</summary>
    Public Property KnownPasswords As Func(Of IEnumerable(Of String))

    Public ReadOnly Property Token As CancellationToken
        Get
            Return _cts.Token
        End Get
    End Property

    ''' <summary>The next steps count for this part of the whole bar.</summary>
    Public Sub Part(from As Double, upTo As Double)
        _from = from : _span = upTo - from
    End Sub
    Public ReadOnly Property PartNow As (From As Double, UpTo As Double)
        Get
            Return (_from, _from + _span)
        End Get
    End Property
    Public Sub Report(p As Double)
        Percent = If(p < 0, -1, _from + _span * Math.Min(100, p) / 100)
    End Sub
    ''' <summary>Splits the current part between several steps.</summary>
    Public Sub ForEachPart(count As Integer, step1 As Action(Of Integer))
        Dim p = PartNow
        For i = 0 To count - 1
            Part(p.From + (p.UpTo - p.From) * i / count, p.From + (p.UpTo - p.From) * (i + 1) / count)
            step1(i)
        Next
        Part(p.From, p.UpTo)
    End Sub

    Public Sub Cancel()
        Paused = False
        _cts.Cancel()
    End Sub

    Public Property Paused As Boolean
        Get
            Return Not _gate.IsSet
        End Get
        Set(value As Boolean)
            If value = Not _gate.IsSet Then Return
            If value Then _gate.Reset() Else _gate.Set()
            SyncLock _procs
                For Each p In _procs : ProcessControl.Suspend(p, value) : Next
            End SyncLock
        End Set
    End Property

    ''' <summary>Called between blocks by the parts that run inside this program.</summary>
    Public Sub Breathe()
        _gate.Wait(Token)
        Token.ThrowIfCancellationRequested()
    End Sub

    Friend Sub Add(p As Diagnostics.Process)
        SyncLock _procs
            _procs.Add(p)
            If LowPriority Then ProcessControl.Background(p)
            If Paused Then ProcessControl.Suspend(p, True)
        End SyncLock
    End Sub
    Friend Sub Remove(p As Diagnostics.Process)
        SyncLock _procs : _procs.Remove(p) : End SyncLock
    End Sub

    ''' <summary>Copies with progress (total = bytes expected, 0 = unknown), pause and cancel.</summary>
    Public Sub Copy(src As Stream, dst As Stream, total As Long)
        Dim buf(131071) As Byte, done = 0L
        Do
            Breathe()
            Dim n = src.Read(buf, 0, buf.Length)
            If n = 0 Then Exit Do
            dst.Write(buf, 0, n)
            done += n
            Report(If(total > 0, done * 100.0 / total, -1))
        Loop
    End Sub
End Class

Friend Module ProcessControl
    <Runtime.InteropServices.DllImport("ntdll.dll")>
    Private Function NtSuspendProcess(h As IntPtr) As Integer
    End Function
    <Runtime.InteropServices.DllImport("ntdll.dll")>
    Private Function NtResumeProcess(h As IntPtr) As Integer
    End Function
    Public Sub Suspend(p As Diagnostics.Process, stopIt As Boolean)
        If Not OperatingSystem.IsWindows() Then Return
        Try
            If p.HasExited Then Return
            If stopIt Then NtSuspendProcess(p.Handle) Else NtResumeProcess(p.Handle)
        Catch ex As Exception When TypeOf ex Is InvalidOperationException OrElse TypeOf ex Is ComponentModel.Win32Exception
        End Try
    End Sub
    <Runtime.InteropServices.StructLayout(Runtime.InteropServices.LayoutKind.Sequential)>
    Private Structure IoCounters
        Public ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes As ULong
    End Structure
    <Runtime.InteropServices.DllImport("kernel32.dll")>
    Private Function GetProcessIoCounters(h As IntPtr, ByRef c As IoCounters) As Boolean
    End Function
    Public Function BytesRead(p As Diagnostics.Process) As Long
        Dim c As New IoCounters()
        Return If(Not p.HasExited AndAlso GetProcessIoCounters(p.Handle, c), CLng(c.ReadBytes), 0)
    End Function

    Private Delegate Function EnumProc(h As IntPtr, l As IntPtr) As Boolean
    <Runtime.InteropServices.DllImport("user32.dll")>
    Private Function EnumWindows(f As EnumProc, l As IntPtr) As Boolean
    End Function
    <Runtime.InteropServices.DllImport("user32.dll")>
    Private Function IsWindowVisible(h As IntPtr) As Boolean
    End Function
    <Runtime.InteropServices.DllImport("user32.dll")>
    Private Function GetWindowThreadProcessId(h As IntPtr, ByRef pid As Integer) As Integer
    End Function
    <Runtime.InteropServices.DllImport("user32.dll")>
    Private Function GetClientRect(h As IntPtr, ByRef r As Rect) As Boolean
    End Function
    <Runtime.InteropServices.StructLayout(Runtime.InteropServices.LayoutKind.Sequential)>
    Private Structure Rect
        Public L, T, R, B As Integer
    End Structure
    ''' <summary>Does the program show a real window? (Delphi-like programs always have an empty one of no size.)</summary>
    Public Function ShowsWindow(pid As Integer) As Boolean
        Dim found = False
        EnumWindows(Function(h, l)
                        Dim owner = 0, r As New Rect()
                        GetWindowThreadProcessId(h, owner)
                        If owner = pid AndAlso IsWindowVisible(h) AndAlso GetClientRect(h, r) AndAlso r.R > 40 AndAlso r.B > 40 Then found = True
                        Return Not found
                    End Function, IntPtr.Zero)
        Return found
    End Function

    Public Sub Background(p As Diagnostics.Process)
        Try
            p.PriorityClass = Diagnostics.ProcessPriorityClass.Idle
        Catch ex As Exception When TypeOf ex Is InvalidOperationException OrElse TypeOf ex Is ComponentModel.Win32Exception
        End Try
    End Sub
End Module
