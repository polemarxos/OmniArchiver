Imports System.IO
Imports System.Text.RegularExpressions

''' <summary>The password did not open it.</summary>
Public Class WrongPasswordException
    Inherits Exception
End Class

''' <summary>Where the helper programs are: tools\7zip, tools\arc, tools\zpaq, tools\pea, tools\paq, tools\omni.</summary>
Public Module Toolbox
    Public Property Root As String = ""
    Public Function Tool(name As String) As String
        Dim rel = If(name = "omni", "omni\engine.dll", If(name = "arc", "arc\Arc.exe", If(name = "zpaq", "zpaq\zpaq64.exe", If(name = "pea", "pea\pea.exe", If(name = "lpaq8", "paq\lpaq8.exe", "paq\paq8o.exe")))))
        Return Path.Combine(Root, rel.Replace("\"c, Path.DirectorySeparatorChar))
    End Function
    Public Function Has(name As String) As Boolean
        Return Root <> "" AndAlso File.Exists(Tool(name))
    End Function

    ''' <summary>A folder and names inside it, for programs that store names as they are given. Files from different folders get a second home.</summary>
    Public Function Together(w As Work, sources As IReadOnlyList(Of String)) As (Dir As String, Names As List(Of String), Made As Boolean)
        Dim clean = sources.Select(Function(s) s.TrimEnd("\"c, "/"c)).ToList(), parents = clean.Select(Function(s) Path.GetDirectoryName(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        If parents.Count = 1 Then Return (parents(0), clean.Select(Function(s) Path.GetFileName(s)).ToList(), False)
        Dim root1 = Temp.NewFolder()
        Mirror.Copy(w, clean, root1)
        Return (root1, clean.Select(Function(s) Path.GetFileName(s)).ToList(), True)
    End Function
End Module

''' <summary>A kind of archive that 7-Zip doesn't know but that can be listed and unpacked file by file.</summary>
Public MustInherit Class Outsider
    Public MustOverride ReadOnly Property Kind As String
    Public MustOverride Function List(w As Work, file As String, password As String) As ArcInfo
    ''' <summary>"items" Nothing = everything. Names of folders bring their contents.</summary>
    Public MustOverride Sub Extract(w As Work, file As String, password As String, dest As String, items As IReadOnlyList(Of String), info As ArcInfo)
    Public MustOverride Sub Test(w As Work, file As String, password As String, info As ArcInfo)
    ''' <summary>Is this the password? "probe" is a small locked file.</summary>
    Public MustOverride Function Fits(w As Work, file As String, password As String, probe As ArcItem, info As ArcInfo) As Boolean

    Public Shared Function ForFile(file As String) As Outsider
        Dim ext = Path.GetExtension(file).ToLowerInvariant(), head(7) As Byte
        Using s = New FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite) : s.ReadAtLeast(head, 8, False) : End Using
        Dim start = Text.Encoding.Latin1.GetString(head)
        If ext = Omni.Ending OrElse start.StartsWith("OMNI", StringComparison.Ordinal) Then Return New OmniOutsider()
        If ext = ".ace" Then Return New AceOutsider()
        If start.StartsWith("ArC" & ChrW(1), StringComparison.Ordinal) OrElse ext = ".arc" OrElse ext = ".wrc" Then Return New ArcOutsider()
        If start.StartsWith("7kSt", StringComparison.Ordinal) OrElse start.StartsWith("zPQ", StringComparison.Ordinal) OrElse ext = ".zpaq" Then Return New ZpaqOutsider()
        If ext = ".exe" Then
            If AceFile.Find(file) >= 0 Then Return New AceOutsider()
            If ArcOutsider.InExe(file) Then Return New ArcOutsider()
        End If
        Return Nothing
    End Function

    Protected Shared Function Chosen(items As IReadOnlyList(Of String), info As ArcInfo) As List(Of ArcItem)
        If items Is Nothing Then Return info.Items
        Return info.Items.Where(Function(i) items.Any(Function(p) Archive.IsUnder(i.Path, p))).ToList()
    End Function

    ''' <summary>These programs write where the archive says, so names that lead out of the folder are refused before anything runs.</summary>
    Protected Shared Sub OnlyInside(names As IEnumerable(Of String))
        Dim bad = names.FirstOrDefault(Function(n) n.Split("\"c, "/"c).Contains("..") OrElse n.StartsWith("\"c) OrElse n.StartsWith("/"c) OrElse (n.Length > 1 AndAlso n(1) = ":"c))
        If bad IsNot Nothing Then Throw New UserException(T("Το αρχείο θέλει να γράψει έξω από τον φάκελο που διάλεξες, και αυτό δεν είναι ασφαλές: ", "The archive wants to write outside the folder you chose, which is not safe: ") & bad)
    End Sub

    Protected Shared Function LastError(r As ToolRun) As String
        Dim l = r.Output.Split(ControlChars.Lf).Select(Function(x) x.Trim()).LastOrDefault(Function(x) x.Contains("ERROR", StringComparison.OrdinalIgnoreCase))
        Return T("Το αρχείο είναι χαλασμένο ή δεν υποστηρίζεται.", "The archive is damaged or not supported.") & If(l = "", "", vbCrLf & l)
    End Function
End Class

Public Class AceOutsider
    Inherits Outsider
    Public Overrides ReadOnly Property Kind As String = "ACE"

    Private Shared Function Open(file As String) As AceFile
        Try
            Return New AceFile(file)
        Catch ex As AceException
            Throw New UserException(T("Δεν είναι αρχείο ACE ή είναι χαλασμένο.", "This is not an ACE archive, or it is damaged."))
        End Try
    End Function
    Public Overrides Function List(w As Work, file As String, password As String) As ArcInfo
        Dim a = Open(file)
        If a.Incomplete AndAlso a.Members.Count = 0 Then Throw New UserException(T("Το αρχείο δεν είναι ολόκληρο: λείπει κομμάτι του.", "The archive is not complete: a piece is missing."))
        If a.Incomplete Then w.Warnings.Add(T("Το αρχείο ACE δεν είναι ολόκληρο: λείπει κομμάτι του (.c00, .c01…).", "The ACE archive is not complete: a piece is missing (.c00, .c01…)."))
        Return New ArcInfo With {.Type = "ACE", .Solid = a.Solid, .IsVolume = a.MultiVolume, .Comment = a.Comment, .Items = a.Members.Select(Function(m) m.Item).ToList()}
    End Function

    Public Overrides Sub Extract(w As Work, file As String, password As String, dest As String, items As IReadOnlyList(Of String), info As ArcInfo)
        Dim pick = Chosen(items, info).Select(Function(i) i.Path).ToHashSet(StringComparer.OrdinalIgnoreCase), bad As New List(Of String)
        Dim place = Function(m As AceMember) Path.Combine(dest, m.Item.Path.Replace("\"c, Path.DirectorySeparatorChar))
        Open(file).Extract(w, password, Function(m)
                                            If Not pick.Contains(m.Item.Path) Then Return Nothing
                                            Directory.CreateDirectory(Path.GetDirectoryName(place(m)))
                                            Return IO.File.Create(place(m))
                                        End Function,
                           Sub(m)
                               If Not pick.Contains(m.Item.Path) Then Return
                               If m.Item.IsDir Then Directory.CreateDirectory(place(m)) : Return
                               If m.Item.Modified > New Date(1980, 1, 1) Then IO.File.SetLastWriteTime(place(m), m.Item.Modified)
                               If OperatingSystem.IsWindows() AndAlso (m.Attributes And 7) <> 0 Then IO.File.SetAttributes(place(m), CType(m.Attributes And 7, FileAttributes))
                           End Sub,
                           Sub(m, why)
                               If Not pick.Contains(m.Item.Path) Then Return
                               bad.Add(m.Item.Path) : Temp.Remove(place(m))
                           End Sub)
        Archive.Damaged(bad)
    End Sub
    Public Overrides Sub Test(w As Work, file As String, password As String, info As ArcInfo)
        Dim bad As New List(Of String)
        Open(file).Extract(w, password, Function(m) Stream.Null, Nothing, Sub(m, why) bad.Add(m.Item.Path))
        Archive.Damaged(bad)
    End Sub

    Private Class Enough
        Inherits Exception
    End Class
    Public Overrides Function Fits(w As Work, file As String, password As String, probe As ArcItem, info As ArcInfo) As Boolean
        Dim ok = False
        Try
            Open(file).Extract(w, password, Function(m) If(m.Item.Path = probe.Path, Stream.Null, Nothing),
                               Sub(m)
                                   If m.Item.Path = probe.Path Then ok = True : Throw New Enough()
                               End Sub, Sub(m, why) Throw New Enough())
        Catch ex As Enough
        End Try
        Return ok
    End Function
End Class

Public Class ArcOutsider
    Inherits Outsider
    Public Overrides ReadOnly Property Kind As String = "ARC"
    Private Shared ReadOnly Row As New Regex("^(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d) (\S{7})\s+([\d,]+)\s+([\d,]+)\s+([0-9a-fA-F]{8})([ *])(.+)$", RegexOptions.Compiled)

    ''' <summary>A self-extracting .exe of FreeArc ends with the archive's own signature block.</summary>
    Public Shared Function InExe(file As String) As Boolean
        Using s = New FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            Dim buf(CInt(Math.Min(65536, s.Length)) - 1) As Byte
            s.Position = s.Length - buf.Length
            s.ReadExactly(buf)
            Return buf.AsSpan().IndexOf(New Byte() {65, 114, 67, 1}.AsSpan()) >= 0
        End Using
    End Function

    Private Shared Function Call1(w As Work, args As IEnumerable(Of String), password As String, size As Long) As ToolRun
        Dim a = args.ToList()
        ' "-op-" = never ask, an unseen question would wait forever
        a.InsertRange(1, {"-cfg-", "-sctUTF-8", "-sclUTF-8", "-op-"})
        If password <> "" Then a.Insert(4, "-op" & password)
        Dim r = Seven.Launch(w, Toolbox.Tool("arc"), a, "", reads:=size)
        If r.Code = 21 OrElse r.Output.Contains("bad password", StringComparison.OrdinalIgnoreCase) Then Throw New WrongPasswordException()
        Return r
    End Function

    Public Overrides Function List(w As Work, file As String, password As String) As ArcInfo
        Dim r = Call1(w, {"v", "--", file}, password, 0), info As New ArcInfo With {.Type = "ARC", .Solid = True}
        If r.Code <> 0 Then
            If password <> "" Then Throw New WrongPasswordException()
            Throw New UserException(T("Δεν είναι αρχείο ARC του FreeArc ή είναι χαλασμένο. Το παλιό ARC της δεκαετίας του '80 δεν υποστηρίζεται.", "This is not a FreeArc ARC archive, or it is damaged. The old ARC of the 1980s is not supported."))
        End If
        For Each l In r.Output.Split(ControlChars.Lf)
            Dim m = Row.Match(l.TrimEnd(ControlChars.Cr))
            If Not m.Success Then Continue For
            Dim i As New ArcItem With {.Path = m.Groups(7).Value.Replace("/"c, "\"c).TrimEnd("\"c), .IsDir = m.Groups(2).Value.Contains("D"c), .Size = Long.Parse(m.Groups(3).Value.Replace(",", "")),
                .Crc = m.Groups(5).Value.ToUpperInvariant(), .Encrypted = m.Groups(6).Value = "*", .Method = "FreeArc"}
            Date.TryParseExact(m.Groups(1).Value, "yyyy-MM-dd HH:mm:ss", Globalization.CultureInfo.InvariantCulture, Globalization.DateTimeStyles.None, i.Modified)
            info.Items.Add(i)
        Next
        OnlyInside(info.Items.Select(Function(i) i.Path))
        Return info
    End Function

    Public Overrides Sub Extract(w As Work, file As String, password As String, dest As String, items As IReadOnlyList(Of String), info As ArcInfo)
        Directory.CreateDirectory(dest)
        Dim size = New FileInfo(file).Length, r As ToolRun
        If items Is Nothing Then
            r = Call1(w, {"x", "-y", "-dp" & dest, "--", file}, password, size)
        Else
            r = Seven.WithList(Chosen(items, info).Select(Function(i) i.Path), Function(f) Call1(w, {"x", "-y", "-dp" & dest, "--", file, "@" & f}, password, size))
        End If
        If r.Code <> 0 Then Throw New UserException(LastError(r))
    End Sub
    Public Overrides Sub Test(w As Work, file As String, password As String, info As ArcInfo)
        Dim r = Call1(w, {"t", "--", file}, password, New FileInfo(file).Length)
        If r.Code <> 0 Then Throw New UserException(LastError(r))
    End Sub
    Public Overrides Function Fits(w As Work, file As String, password As String, probe As ArcItem, info As ArcInfo) As Boolean
        If password = "" Then Return False
        Try
            Return Seven.WithList({probe.Path}, Function(f) Call1(w, {"t", "--", file, "@" & f}, password, 0)).Code = 0
        Catch ex As WrongPasswordException
            Return False
        End Try
    End Function
End Class

Public Class ZpaqOutsider
    Inherits Outsider
    Public Overrides ReadOnly Property Kind As String = "ZPAQ"
    Private Shared ReadOnly Row As New Regex("^- (\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)\s+(\d+) (.{5}) (.+)$", RegexOptions.Compiled)
    Private ReadOnly _real As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)

    ''' <summary>A locked archive starts with random bytes instead of one of the two known marks.</summary>
    Public Shared Function IsLocked(file As String) As Boolean
        Dim b(3) As Byte
        Using s = New FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            If s.ReadAtLeast(b, 4, False) < 4 Then Return False
        End Using
        Dim t1 = Text.Encoding.Latin1.GetString(b)
        Return t1 <> "7kSt" AndAlso Not t1.StartsWith("zPQ", StringComparison.Ordinal)
    End Function

    Private Shared Function Call1(w As Work, args As IEnumerable(Of String), password As String, size As Long) As ToolRun
        Dim r = Seven.Launch(w, Toolbox.Tool("zpaq"), args.Concat(If(password = "", {}, {"-key", password})), "", reads:=size)
        If r.Code <> 0 AndAlso (r.Output.Contains("password incorrect") OrElse r.Output.Contains("contains no data")) Then Throw New WrongPasswordException()
        Return r
    End Function

    Public Overrides Function List(w As Work, file As String, password As String) As ArcInfo
        If password = "" AndAlso IsLocked(file) Then Throw New WrongPasswordException()
        Dim r = Call1(w, {"l", file}, password, 0), info As New ArcInfo With {.Type = "ZPAQ", .Solid = True}
        _real.Clear()
        For Each l In r.Output.Split(ControlChars.Lf)
            Dim m = Row.Match(l.TrimEnd(ControlChars.Cr))
            If Not m.Success Then Continue For
            Dim name = m.Groups(4).Value.TrimEnd("/"c), i As New ArcItem With {.Path = name.Replace("/"c, "\"c).Replace(":\", "\").TrimStart("\"c), .IsDir = m.Groups(4).Value.EndsWith("/"c), .Method = "ZPAQ", .Encrypted = password <> ""}
            If Not i.IsDir Then i.Size = Long.Parse(m.Groups(2).Value)
            Dim at As Date
            If Date.TryParseExact(m.Groups(1).Value, "yyyy-MM-dd HH:mm:ss", Globalization.CultureInfo.InvariantCulture, Globalization.DateTimeStyles.AssumeUniversal, at) Then i.Modified = at
            If i.Path = "" Then Continue For
            _real(i.Path) = name : info.Items.Add(i)
        Next
        If r.Code <> 0 AndAlso info.Items.Count = 0 Then Throw New UserException(LastError(r))
        If info.Items.Any(Function(i) i.Path.Split("\"c).Contains("..")) Then OnlyInside(info.Items.Select(Function(i) i.Path))
        Return info
    End Function

    Public Overrides Sub Extract(w As Work, file As String, password As String, dest As String, items As IReadOnlyList(Of String), info As ArcInfo)
        Directory.CreateDirectory(dest)
        Dim size = New FileInfo(file).Length
        If items Is Nothing Then
            Go(Call1(w, {"x", file, "-force", "-to", dest & "\"}, password, size))
        Else
            ' a folder that the archive doesn't name itself is known by the files in it
            Dim names = items.SelectMany(Function(p) If(_real.ContainsKey(p), {_real(p)}, Chosen({p}, info).Select(Function(i) _real(i.Path)).ToArray())).ToList()
            For k = 0 To names.Count - 1 Step 60
                Go(Call1(w, {"x", file, "-force", "-only"}.Concat(names.Skip(k).Take(60)).Concat({"-to", dest & "\"}), password, size))
            Next
        End If
    End Sub
    Private Shared Sub Go(r As ToolRun)
        If r.Code <> 0 Then Throw New UserException(LastError(r))
    End Sub
    Public Overrides Sub Test(w As Work, file As String, password As String, info As ArcInfo)
        Go(Call1(w, {"x", file, "-test"}, password, New FileInfo(file).Length))
    End Sub
    Public Overrides Function Fits(w As Work, file As String, password As String, probe As ArcItem, info As ArcInfo) As Boolean
        Return True ' without the right one there is not even a list
    End Function
End Class

''' <summary>PEA, PAQ8O and LPAQ8 give no list of their contents, so they are unpacked first and then shown.</summary>
Public Module Sealed
    Public Function Knows(file As String) As Boolean
        Dim e = Path.GetExtension(file).ToLowerInvariant()
        Return e = ".pea" OrElse e.StartsWith(".paq", StringComparison.Ordinal) OrElse e.StartsWith(".lpaq", StringComparison.Ordinal)
    End Function

    Public Function IsLocked(file As String) As Boolean
        If Not file.EndsWith(".pea", StringComparison.OrdinalIgnoreCase) Then Return False
        Dim b(20) As Byte
        Using s = New FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            If s.ReadAtLeast(b, 21, False) < 21 OrElse b(0) <> &HEA Then Throw New UserException(T("Δεν είναι αρχείο PEA.", "This is not a PEA archive."))
        End Using
        Return b(18) >= &H31 ' the numbers of the ciphers; below are plain checksums
    End Function

    ''' <summary>The PAQ programs know only the letters of the computer's own alphabet, so they get plain names in a folder of their own.</summary>
    Private Function Plain(w As Work, tool As String, file As String, size As Long, args As String(), after As Action(Of String)) As ToolRun
        Dim dir = Temp.NewFolder(), o = Path.Combine(dir, "o")
        Try
            Directory.CreateDirectory(o)
            Mirror.One(file, Path.Combine(dir, "in"))
            Dim r = Seven.Launch(w, Toolbox.Tool(tool), args, dir, reads:=size, prints:=tool = "paq8o")
            If r.Code = 0 AndAlso Directory.EnumerateFileSystemEntries(o).Any() Then after(o)
            Return r
        Finally
            Temp.Remove(dir)
        End Try
    End Function

    ''' <summary>Unpacks into an empty folder. WrongPasswordException when the password doesn't fit.</summary>
    Public Sub Unpack(w As Work, file As String, password As String, dest As String)
        Dim size = New FileInfo(file).Length, ext = Path.GetExtension(file).ToLowerInvariant()
        If ext = ".pea" Then
            Dim inner = Path.Combine(dest, "pea"), locked = IsLocked(file)
            If locked AndAlso password = "" Then Throw New WrongPasswordException()
            Dim a As New List(Of String) From {"UNPEA", file, inner, "RESETDATE", "SETATTR", "EXTRACT2DIR", "HIDDEN"}
            If locked Then a.AddRange({password, "NOKEYFILE"})
            Dim r = Seven.Launch(w, Toolbox.Tool("pea"), a, dest, reads:=size, windowIsError:=True)
            If r.Code <> 0 OrElse Not Directory.Exists(inner) Then
                If locked AndAlso (Not Directory.Exists(inner) OrElse Not Directory.EnumerateFiles(inner, "*", SearchOption.AllDirectories).Any()) Then Temp.Remove(inner) : Throw New WrongPasswordException()
                Throw New UserException(T("Το αρχείο PEA είναι χαλασμένο ή του λείπει κομμάτι.", "The PEA archive is damaged or a piece is missing."))
            End If
            For Each e In New DirectoryInfo(inner).GetFileSystemInfos()
                If TypeOf e Is DirectoryInfo Then Directory.Move(e.FullName, Path.Combine(dest, e.Name & "~")) Else IO.File.Move(e.FullName, Path.Combine(dest, e.Name & "~"))
            Next
            Directory.Delete(inner)
            For Each e In New DirectoryInfo(dest).GetFileSystemInfos()
                Dim name = e.FullName.TrimEnd("~"c)
                If TypeOf e Is DirectoryInfo Then Directory.Move(e.FullName, name) Else IO.File.Move(e.FullName, name)
            Next
            Return
        End If
        Dim head(4095) As Byte, n As Integer
        Using s = New FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite) : n = s.ReadAtLeast(head, head.Length, False) : End Using
        Dim start = Text.Encoding.Latin1.GetString(head, 0, n)
        If start.StartsWith("pQ" & ChrW(8), StringComparison.Ordinal) Then
            Dim total = BitConverter.ToUInt32({head(7), head(6), head(5), head(4)}, 0)
            Archive.NeedSpace(dest, total)
            Dim out = Path.Combine(dest, Path.GetFileNameWithoutExtension(file)), r = Plain(w, "lpaq8", file, size, {"d", "in", "o\out"}, Sub(o) IO.File.Move(Path.Combine(o, "out"), out))
            If r.Code <> 0 OrElse Not IO.File.Exists(out) OrElse New FileInfo(out).Length <> total Then Throw New UserException(T("Το αρχείο είναι χαλασμένο ή δεν φτάνει η μνήμη.", "The file is damaged, or there is not enough memory."))
        ElseIf start.StartsWith("paq8o -", StringComparison.Ordinal) Then
            ' the names are in the head, each with its size; it ends with Ctrl-Z
            Dim stop1 = start.IndexOf(ChrW(26)), names = Regex.Matches(If(stop1 < 0, start, start.Substring(0, stop1)), "^(\d+)\t([^\r\n]+)", RegexOptions.Multiline)
            If names.Any(Function(m) m.Groups(2).Value.Contains("..") OrElse m.Groups(2).Value.Contains(":"c) OrElse m.Groups(2).Value.StartsWith("\"c) OrElse m.Groups(2).Value.StartsWith("/"c)) Then Throw New UserException(T("Το αρχείο θέλει να γράψει έξω από τον φάκελο, και αυτό δεν είναι ασφαλές.", "The archive wants to write outside the folder, which is not safe."))
            Dim r = Plain(w, "paq8o", file, size, {"-d", "in", "o"}, Sub(o)
                                                                                For Each e In New DirectoryInfo(o).GetFileSystemInfos()
                                                                                    If TypeOf e Is DirectoryInfo Then Directory.Move(e.FullName, Path.Combine(dest, e.Name)) Else IO.File.Move(e.FullName, Path.Combine(dest, e.Name))
                                                                                Next
                                                                            End Sub)
            If r.Code <> 0 OrElse Not Directory.EnumerateFileSystemEntries(dest).Any() Then Throw New UserException(T("Το αρχείο είναι χαλασμένο ή δεν φτάνει η μνήμη.", "The file is damaged, or there is not enough memory."))
        Else
            Throw New UserException(T("Αυτή η παραλλαγή του PAQ δεν υποστηρίζεται. Κάθε έκδοση του PAQ διαβάζει μόνο τα δικά της αρχεία, και εδώ υπάρχουν οι PAQ8O και LPAQ8.", "This variant of PAQ is not supported. Every PAQ version reads only its own files, and the ones here are PAQ8O and LPAQ8."))
        End If
    End Sub
End Module
