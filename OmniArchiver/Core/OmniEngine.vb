Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Text

''' <summary>The OmniArchiver compression engine (engine.dll) for VB.NET. Names and paths travel as UTF-8.</summary>
Public Module OmniEngine
    Public Const Extension As String = ".omni"
    Private Const D As String = "engine"
    Private Const U As UnmanagedType = UnmanagedType.LPUTF8Str

    <DllImport(D)> Private Function oa_open(<MarshalAs(U)> path As String, <MarshalAs(U)> password As String, err As Byte(), n As Integer) As IntPtr
    End Function
    <DllImport(D)> Private Sub oa_close(h As IntPtr)
    End Sub
    <DllImport(D)> Private Function oa_count(h As IntPtr) As Integer
    End Function
    <DllImport(D)> Private Function oa_encrypted(h As IntPtr) As Integer
    End Function
    <DllImport(D)> Private Function oa_item(h As IntPtr, i As Integer, name As Byte(), n As Integer, ByRef folder As Integer, ByRef size As Long, ByRef packed As Long, ByRef modified As Long) As Integer
    End Function
    <DllImport(D)> Private Function oa_job() As IntPtr
    End Function
    <DllImport(D)> Private Sub oa_job_free(j As IntPtr)
    End Sub
    <DllImport(D)> Private Sub oa_stop(j As IntPtr)
    End Sub
    <DllImport(D)> Private Function oa_progress(j As IntPtr, ByRef total As Long, ByRef done As Long, ByRef written As Long, current As Byte(), n As Integer) As Integer
    End Function
    <DllImport(D)> Private Function oa_result(j As IntPtr, err As Byte(), n As Integer, notes As Byte(), w As Integer) As Integer
    End Function
    <DllImport(D)> Private Function oa_write(j As IntPtr, <MarshalAs(U)> target As String, old As IntPtr, keep As Byte(), files As Byte(), level As Integer, solid As Integer, check As Integer, recovery As Integer, threads As Integer, <MarshalAs(U)> password As String, <MarshalAs(U)> comment As String) As Integer
    End Function
    <DllImport(D)> Private Function oa_extract(j As IntPtr, h As IntPtr, which As UInteger(), count As Integer, <MarshalAs(U)> folder As String, <MarshalAs(U)> strip As String, existing As Integer, threads As Integer) As Integer
    End Function
    <DllImport(D)> Private Function oa_repair(j As IntPtr, <MarshalAs(U)> damaged As String, <MarshalAs(U)> target As String) As Long
    End Function

    ''' <summary>Code: password, damaged, notours, newer, old, open, memory, write, create, replace, norecord, toomuch, stopped.</summary>
    Public Class EngineException
        Inherits Exception
        Public ReadOnly Property Code As String
        Public Sub New(code As String)
            MyBase.New(code)
            Me.Code = code
        End Sub
    End Class

    Public Enum Level
        Store = 0
        Fast = 1
        Normal = 2
        Best = 3
    End Enum
    Public Enum Solid
        No = 0
        Yes = 1
        LargestBlocks = 2
    End Enum
    Public Structure Options
        Public Level As Level
        Public Solid As Solid
        ''' <summary>Unpack every block at once and compare it. Leave it on.</summary>
        Public Check As Boolean
        ''' <summary>Recovery record, percent (0 = none).</summary>
        Public Recovery As Integer
        ''' <summary>0 = all cores.</summary>
        Public Threads As Integer
        Public Password As String
    End Structure
    Public Function Defaults() As Options
        Return New Options With {.Level = Level.Fast, .Solid = Solid.Yes, .Check = True, .Password = ""}
    End Function

    Public Class Entry
        Public Property Index As Integer
        Public Property Name As String
        Public Property IsFolder As Boolean
        Public Property Size As Long
        Public Property Packed As Long
        Public Property Modified As Date?
    End Class

    Private Function Text(b As Byte()) As String
        Dim e = Array.IndexOf(b, CByte(0))
        Return Encoding.UTF8.GetString(b, 0, If(e < 0, b.Length, e))
    End Function

    ''' <summary>Progress and stop of one running job. Read it from a timer of the window.</summary>
    Public Class Job
        Friend H As IntPtr
        Private ReadOnly _gate As New Object
        Friend Sub Begin()
            SyncLock _gate : H = oa_job() : If Stopped Then oa_stop(H)
            End SyncLock
        End Sub
        Friend Sub Finish()
            SyncLock _gate : oa_job_free(H) : H = IntPtr.Zero : End SyncLock
        End Sub
        Public Property Stopped As Boolean
        Public Sub RequestStop()
            SyncLock _gate
                Stopped = True
                If H <> IntPtr.Zero Then oa_stop(H)
            End SyncLock
        End Sub
        Public Function Progress() As (Percent As Double, Total As Long, Done As Long, Written As Long, Current As String)
            SyncLock _gate
                If H = IntPtr.Zero Then Return (0, 0, 0, 0, "")
                Dim c(4095) As Byte, t, d, w As Long, p = oa_progress(H, t, d, w, c, c.Length)
                Return (Math.Min(100, p / 10.0), t, d, w, Text(c))
            End SyncLock
        End Function
    End Class

    Private Function Run(j As Job, body As Func(Of IntPtr, Boolean)) As List(Of String)
        j.Begin()
        Try
            Dim ok = body(j.H), e(1023) As Byte, n(32767) As Byte
            oa_result(j.H, e, e.Length, n, n.Length)
            If Not ok Then Throw New EngineException(Text(e))
            Return Text(n).Split({vbLf(0)}, StringSplitOptions.RemoveEmptyEntries).ToList()
        Finally
            j.Finish()
        End Try
    End Function

    ''' <summary>Makes an archive, or adds to one (same names are replaced). files: path on the disk, name inside with "/". Returns files that could not be read.</summary>
    Public Function Pack(target As String, files As IEnumerable(Of (Disk As String, Name As String)), o As Options, j As Job) As List(Of String)
        Dim all = files.ToList(), b = Encoding.UTF8.GetBytes(String.Concat(all.Select(Function(f) f.Disk & vbLf & f.Name & vbLf)) & ChrW(0))
        If Not File.Exists(target) Then Return Run(j, Function(h) oa_write(h, target, IntPtr.Zero, Nothing, b, o.Level, o.Solid, If(o.Check, 1, 0), o.Recovery, o.Threads, If(o.Password, ""), "") = 0)
        Using a As New Archive(target, o.Password)
            Dim names As New HashSet(Of String)(all.Select(Function(f) f.Name), StringComparer.OrdinalIgnoreCase)
            Return a.Rewrite(a.Entries.Select(Function(e) Not names.Contains(e.Name)).ToArray(), b, o, j)
        End Using
    End Function

    ''' <summary>Writes a repaired copy; returns how many sectors of 4 KB were replaced.</summary>
    Public Function Repair(damaged As String, target As String, j As Job) As Long
        Dim n = 0L
        Run(j, Function(h)
                   n = oa_repair(h, damaged, target)
                   Return n >= 0
               End Function)
        Return n
    End Function

    Public NotInheritable Class Archive
        Implements IDisposable
        Private _h As IntPtr
        Private ReadOnly _path As String
        Public ReadOnly Property Entries As New List(Of Entry)
        Public ReadOnly Property Encrypted As Boolean
        Public Sub New(path As String, Optional password As String = "")
            Dim e(255) As Byte : _path = path : _h = oa_open(path, If(password, ""), e, e.Length)
            If _h = IntPtr.Zero Then Throw New EngineException(Text(e))
            Encrypted = oa_encrypted(_h) <> 0
            Dim b(65600) As Byte
            For i = 0 To oa_count(_h) - 1
                Dim f As Integer, s, p, m As Long, k = oa_item(_h, i, b, b.Length, f, s, p, m), x As New Entry With {.Index = i, .Name = Encoding.UTF8.GetString(b, 0, k), .IsFolder = f <> 0, .Size = s, .Packed = p}
                If m > 0 AndAlso m < 2650467744000000000L Then x.Modified = Date.FromFileTime(m)
                Entries.Add(x)
            Next
        End Sub
        ''' <summary>which = Nothing: everything. existing: 0 keep the old file, 1 replace, 2 keep both. Returns the files with a problem.</summary>
        Public Function Extract(folder As String, j As Job, Optional which As IEnumerable(Of Entry) = Nothing, Optional strip As String = "", Optional existing As Integer = 1, Optional threads As Integer = 0) As List(Of String)
            Dim w = which?.Select(Function(e) CUInt(e.Index)).ToArray()
            Return Run(j, Function(h) oa_extract(h, _h, w, If(w?.Length, 0), folder, strip, existing, threads) <> 1)
        End Function
        Public Function Test(j As Job) As List(Of String)
            Return Extract("", j)
        End Function
        ''' <summary>Removes entries. The archive is written anew; close and open it afterwards.</summary>
        Public Sub Delete(which As IEnumerable(Of Entry), o As Options, j As Job)
            Dim gone As New HashSet(Of Integer)(which.Select(Function(e) e.Index))
            Rewrite(Entries.Select(Function(e) Not gone.Contains(e.Index)).ToArray(), {0}, o, j)
        End Sub
        Friend Function Rewrite(keep As Boolean(), files As Byte(), o As Options, j As Job) As List(Of String)
            Dim k = keep.Select(Function(x) CByte(If(x, 1, 0))).ToArray()
            Return Run(j, Function(h) oa_write(h, _path, _h, If(k.Length = 0, Nothing, k), files, o.Level, o.Solid, If(o.Check, 1, 0), o.Recovery, o.Threads, If(o.Password, ""), "") = 0)
        End Function
        Public Sub Dispose() Implements IDisposable.Dispose
            If _h <> IntPtr.Zero Then oa_close(_h)
            _h = IntPtr.Zero
        End Sub
    End Class
End Module
