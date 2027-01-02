Imports System.IO
Imports System.IO.Compression

Public Class PackRequest
    Public Property Sources As New List(Of String)
    ''' <summary>The new archive. With Separate only its folder counts.</summary>
    Public Property Target As String = ""
    Public Property FormatId As String = "zip"
    ''' <summary>0 = only put together … 4 = as small as possible.</summary>
    Public Property Level As Integer = 2
    Public Property Password As String = ""
    Public Property HideNames As Boolean = True
    ''' <summary>Size of each piece, 0 = one file.</summary>
    Public Property VolumeBytes As Long
    ''' <summary>One archive for each file or folder.</summary>
    Public Property Separate As Boolean
    Public Property Test As Boolean
    ''' <summary>.omni and 7z: 0 = every file by itself, 1 = alike files together, 2 = the same in the largest blocks.</summary>
    Public Property Solid As Integer = 1
    ''' <summary>.omni: recovery record in percent, 0 = none.</summary>
    Public Property Recovery As Integer
    ''' <summary>.omni: how many cores, 0 = all.</summary>
    Public Property Threads As Integer
    ''' <summary>After a successful test the originals go to the Recycle Bin.</summary>
    Public Property RemoveSources As Boolean
    ''' <summary>Only for rar and for exe made with RAR. Nothing = the usual.</summary>
    Public Property Rar As RarOptions
End Class

''' <summary>Makes new archives.</summary>
Public Module Packer
    Public ReadOnly Property SfxModule As String
        Get
            Return Path.Combine(Path.GetDirectoryName(Seven.Exe), "7z.sfx")
        End Get
    End Property

    ''' <summary>Returns the files that were made.</summary>
    Public Function Create(w As Work, q As PackRequest) As List(Of String)
        Dim made As New List(Of String)
        If q.Sources.Count = 0 Then Throw New UserException(T("Δεν έχεις βάλει αρχεία.", "You have not added any files."))
        For Each s In q.Sources
            If Not File.Exists(s) AndAlso Not Directory.Exists(s) Then Throw New UserException(T("Δεν υπάρχει πια: ", "It no longer exists: ") & s)
        Next
        If q.Password.Any(Function(c) AscW(c) > 126) AndAlso Not {"7z", "sfx", "omni"}.Contains(q.FormatId) Then
            Throw New UserException(T("Για αυτό το είδος βάλε κωδικό με λατινικά γράμματα, αριθμούς και σύμβολα.", "For this format use a password with Latin letters, digits and symbols."))
        End If
        Dim f = Formats.ById(q.FormatId)
        If q.Separate Then
            Dim dir = Path.GetDirectoryName(q.Target)
            w.ForEachPart(q.Sources.Count, Sub(i)
                                        Dim s = q.Sources(i).TrimEnd("\"c, "/"c)
                                        made.AddRange(One(w, q, f, {s}, Formats.Free(dir, If(Directory.Exists(s), Path.GetFileName(s), Path.GetFileNameWithoutExtension(s)), f.Ext)))
                                    End Sub, Function(i) SizeOf1(q.Sources(i)))
        Else
            made.AddRange(One(w, q, f, q.Sources, q.Target))
        End If
        If q.RemoveSources Then
            w.Stage = T("Τα αρχικά πάνε στον Κάδο", "Moving the originals to the Recycle Bin") : w.Report(-1)
            Trash.Send(q.Sources.Where(Function(s) Not made.Any(Function(m) Archive.IsUnder(m, s.TrimEnd("\"c)))).ToList())
        End If
        Return made
    End Function

    ''' <summary>Two files with the same name from different folders can't stand side by side in an archive.</summary>
    Public Sub NoTwins(sources As IEnumerable(Of String))
        Dim twin = sources.GroupBy(Function(s) Path.GetFileName(s.TrimEnd("\"c, "/"c)), StringComparer.OrdinalIgnoreCase).FirstOrDefault(Function(g) g.Count() > 1)
        If twin IsNot Nothing Then Throw New UserException(T("Υπάρχουν δύο με το ίδιο όνομα: «", "Two of them have the same name: """) & twin.Key & T("». Μετονόμασε το ένα.", """. Rename one of them."))
    End Sub

    ''' <summary>Everything that changes the speed a lot.</summary>
    Private Function Name1(q As PackRequest) As String
        Return q.FormatId & ":" & q.Level & If(q.FormatId = "omni", ":" & q.Solid & ":" & q.Threads & If(q.Recovery > 0, ":r", ""), If(q.Solid = 0, ":each", "")) & If(q.Password = "", "", ":p")
    End Function

    Private Function One(w As Work, q As PackRequest, f As PackFormat, sources As IReadOnlyList(Of String), target As String) As List(Of String)
        NoTwins(sources)
        Dim folder = Path.GetDirectoryName(target), mark = "~omniarchiver-" & Guid.NewGuid().ToString("N").Substring(0, 8), stage = Path.Combine(folder, mark)
        ' these can't leave a folder out, so when the archive goes inside a folder it packs, it is made elsewhere first
        If Outsiders.Contains(q.FormatId) AndAlso sources.Any(Function(s) Archive.IsUnder(Path.GetFullPath(folder), Path.GetFullPath(s).TrimEnd("\"c, "/"c))) Then stage = Path.Combine(Temp.Root, mark)
        Archive.Make(folder)
        Try
            Archive.Make(stage)
            If OperatingSystem.IsWindows() Then File.SetAttributes(stage, FileAttributes.Directory Or FileAttributes.Hidden)
            Dim whole = w.PartNow, testing = q.Test OrElse q.RemoveSources
            ' the strong levels of .omni and PAQ and ZPAQ take about as long to read back as to make
            Dim share = If(q.FormatId.Contains("paq", StringComparison.Ordinal), 0.55, If(q.FormatId = "omni" AndAlso q.Level >= 2, 0.7, 0.85))
            w.Stage = T("Βρίσκω τα αρχεία", "Finding the files")
            Dim load = Load1.OfDisk(w, sources), key = Name1(q)
            Dim made1 = Speeds.Expect("pack:" & key, load).Seconds, read1 = Speeds.Expect("test:" & key, load).Seconds
            If made1 > 0 AndAlso read1 > 0 Then share = Math.Clamp(made1 / (made1 + read1), 0.05, 0.98)
            If testing Then w.Part(whole.From, whole.From + (whole.UpTo - whole.From) * share)
            w.Stage = T("Συμπίεση", "Compressing") : w.Report(0) : w.FileName = Path.GetFileName(sources(0).TrimEnd("\"c, "/"c))
            Dim temp1 = Path.Combine(stage, Path.GetFileName(target)), missed = 0
            Dim r = Seven.WithList(sources, Function(list) w.Timed("pack:" & key, load, Function() Make(w, q, f, sources, list, temp1, mark), Function(x) x.Code = 0))
            If r.Code > 1 Then Throw New UserException(Seven.Explain(r))
            If r.Code = 1 Then
                missed = Text.RegularExpressions.Regex.Matches(r.Output, "^(WARNING: |Cannot open )", Text.RegularExpressions.RegexOptions.Multiline).Count
                If q.RemoveSources Then Throw New UserException(T("Κάποια αρχεία δεν διαβάστηκαν (ίσως είναι ανοιχτά σε άλλο πρόγραμμα), γι' αυτό δεν άλλαξα τίποτα.", "Some files could not be read (maybe they are open in another program), so nothing was changed."))
                w.Warnings.Add(T("Κάποια αρχεία δεν διαβάστηκαν και δεν μπήκαν. Ίσως είναι ανοιχτά σε άλλο πρόγραμμα.", "Some files could not be read and are not in the archive. Maybe they are open in another program."))
            End If
            Dim files = Directory.GetFiles(stage).OrderBy(Function(x) x, StringComparer.OrdinalIgnoreCase).ToList()
            If files.Count = 0 Then Throw New UserException(T("Δεν δημιουργήθηκε αρχείο.", "No archive was made."))
            If testing Then
                w.Part(whole.From + (whole.UpTo - whole.From) * share, whole.UpTo)
                If q.FormatId = "rarsfx" Then
                    w.Stage = T("Έλεγχος του νέου αρχείου", "Testing the new archive")
                    Dim seen = w.Timed("test:" & key, load, Function() RarTool.Test(w, files(0), q.Password), Function(x) x.Code = 0)
                    If seen.Code <> 0 Then Throw New UserException(T("Το νέο αρχείο δεν πέρασε τον έλεγχο: ", "The new archive failed the test: ") & Seven.Explain(seen))
                Else
                    w.Timed("test:" & key, load, Function()
                                                     TestNew(w, files(0), q.Password)
                                                     Return True
                                                 End Function)
                End If
                w.Part(whole.From, whole.UpTo)
            End If
            Dim made As New List(Of String)
            If files.Count = 1 Then
                ' asked for pieces but it fits in one: a plain archive
                If File.Exists(target) Then Trash.Send({target})
                File.Move(files(0), target)
                made.Add(target)
            Else
                For Each x In files
                    Dim t1 = Path.Combine(folder, Path.GetFileName(x))
                    If File.Exists(t1) Then Trash.Send({t1})
                    File.Move(x, t1)
                    made.Add(t1)
                Next
            End If
            Return made
        Finally
            Temp.Remove(stage)
        End Try
    End Function

    Private Sub TestNew(w As Work, file As String, password As String)
        Dim quiet As New Work() With {.LowPriority = w.LowPriority}
        w.Stage = T("Έλεγχος του νέου αρχείου", "Testing the new archive")
        If Formats.IsPackedTar(file) OrElse Sealed.Knows(file) OrElse {".arc", ".zpaq", Omni.Ending}.Contains(Path.GetExtension(file).ToLowerInvariant()) Then
            Dim a = Archive.Open(w, file, password)
            a.Test(w)
            If a.WorkPath <> a.SourcePath Then Temp.Remove(Path.GetDirectoryName(a.WorkPath))
        Else
            Dim r = Seven.Run(w, {"t", "--", file}, password)
            If r.Code <> 0 Then Throw New UserException(T("Το νέο αρχείο δεν πέρασε τον έλεγχο: ", "The new archive failed the test: ") & Seven.Explain(r))
        End If
    End Sub

    ''' <summary>7-Zip's switches for zip, 7z, sfx, tar and wim. Also used for the command shown to the user.</summary>
    Public Function Switches(q As PackRequest) As List(Of String)
        Dim a As New List(Of String), mx = "-mx=" & {0, 1, 5, 7, 9}(q.Level)
        Select Case q.FormatId
            Case "zip"
                a.AddRange({"-tzip", mx, "-mcu=on"})
                If q.Password <> "" Then a.Add("-mem=AES256")
            Case "7z", "sfx"
                a.AddRange({"-t7z", mx})
                If q.Solid = 0 Then a.Add("-ms=off")
                If q.Password <> "" Then a.Add("-mhe=" & If(q.HideNames, "on", "off"))
                If q.FormatId = "sfx" Then a.Add("-sfx" & SfxModule)
            Case "tar", "wim" : a.Add("-t" & q.FormatId)
        End Select
        If q.VolumeBytes > 0 AndAlso {"zip", "7z"}.Contains(q.FormatId) Then a.Add("-v" & q.VolumeBytes & "b")
        Return a
    End Function

    Private Function Make(w As Work, q As PackRequest, f As PackFormat, sources As IReadOnlyList(Of String), list As String, target As String, mark As String) As ToolRun
        If q.FormatId = "rar" OrElse q.FormatId = "rarsfx" Then Return RarTool.Create(w, q, sources, list, target, mark)
        If q.FormatId = "omni" Then Return Omni.Create(w, q, sources, target, mark)
        If Outsiders.Contains(q.FormatId) Then Return MakeOutside(w, q, sources, list, target)
        If Not f.Id.StartsWith("tar.", StringComparison.Ordinal) Then
            Return Seven.Run(w, {"a"}.Concat(Switches(q)).Concat({"-ssw", "-xr!" & mark, "-i@" & list, "--", target}), q.Password)
        End If
        ' one tar with everything flows straight into the compressor, without a temporary file
        Dim total = sources.Sum(Function(s) SizeOf1(s)), second As ToolRun = Nothing
        Dim feed = Function(into As Stream) Seven.Run(w, {"a", "-ttar", "-so", "-ssw", "-xr!" & mark, "-i@" & list, "--", "~"}, output:=Sub(s) w.Copy(s, into, total))
        Dim first As ToolRun = Nothing
        Select Case f.Id
            Case "tar.zst"
                Using o = File.Create(target), z As New ZstdSharp.CompressionStream(o, {1, 1, 3, 12, 19}(q.Level))
                    z.SetParameter(ZstdSharp.Unsafe.ZSTD_cParameter.ZSTD_c_nbWorkers, Math.Min(16, Environment.ProcessorCount))
                    first = feed(z)
                End Using
            Case "tar.br"
                Using o = File.Create(target), z As New BrotliStream(o, New BrotliCompressionOptions With {.Quality = {1, 2, 5, 9, 11}(q.Level)})
                    first = feed(z)
                End Using
            Case Else
                Dim kind = If(f.Id = "tar.gz", "gzip", If(f.Id = "tar.xz", "xz", "bzip2"))
                second = Seven.Run(w, {"a", "-t" & kind, "-mx=" & {1, 1, 5, 7, 9}(q.Level), "-si" & Formats.BaseName(target) & ".tar", "--", target}, input:=Sub(s) first = feed(s))
        End Select
        w.Token.ThrowIfCancellationRequested()
        Return If(second IsNot Nothing AndAlso second.Code > first.Code, second, first)
    End Function

    Private ReadOnly Outsiders As String() = {"arc", "zpaq", "pea", "lpaq8", "paq8o"}

    Private Function MakeOutside(w As Work, q As PackRequest, sources As IReadOnlyList(Of String), list As String, target As String) As ToolRun
        If q.Password.Contains(""""c) Then Throw New UserException(T("Ο κωδικός δεν μπορεί να έχει διπλά εισαγωγικά ("").", "The password can't contain double quotes ("")."))
        Dim total = sources.Sum(Function(s) SizeOf1(s)), tar = ""
        ' PAQ packs one file, and PEA keeps only names of the computer's own alphabet: a tar around them keeps everything
        If q.FormatId.Contains("paq8", StringComparison.Ordinal) OrElse (q.FormatId = "pea" AndAlso Not AllAscii(sources)) Then
            tar = Path.Combine(Temp.NewFolder(), "files.tar")
            Dim whole = w.PartNow, most = whole.From + (whole.UpTo - whole.From) * If(q.FormatId = "pea", 0.1, 0.02)
            w.Part(whole.From, most)
            Dim r = Seven.Run(w, {"a", "-ttar", "-ssw", "-i@" & list, "--", tar})
            w.Part(most, whole.UpTo) : w.Report(0) : w.FileName = Path.GetFileName(target)
            If r.Code > 1 Then Return r
            total = New FileInfo(tar).Length
        End If
        Dim home As (Dir As String, Names As List(Of String), Made As Boolean) = ("", Nothing, False)
        Try
            Select Case q.FormatId
                Case "arc", "zpaq"
                    home = Toolbox.Together(w, sources)
                    If q.FormatId = "zpaq" Then
                        Return Seven.Launch(w, Toolbox.Tool("zpaq"), {"a", target}.Concat(home.Names).Concat({"-method", {"0", "1", "2", "4", "5"}(q.Level)}).Concat(If(q.Password = "", {}, {"-key", q.Password})), home.Dir, reads:=total)
                    End If
                    File.WriteAllLines(list, home.Names, New Text.UTF8Encoding(False))
                    Dim a As New List(Of String) From {"a", "-cfg-", "-sctUTF-8", "-sclUTF-8", "-m" & {0, 1, 4, 5, 9}(q.Level)}
                    If q.Password <> "" Then a.Add(If(q.HideNames, "-hp", "-p") & q.Password)
                    Return Seven.Launch(w, Toolbox.Tool("arc"), a.Concat({"--", target, "@" & list}), home.Dir, reads:=total)
                Case "pea"
                    Dim a As New List(Of String) From {"PEA", target.Substring(0, target.Length - 4), "0", "PCOMPRESS" & {0, 1, 2, 3, 3}(q.Level), "CRC32", "CRC32", If(q.Password = "", "NOALGO", "TRIATS"), "HIDDEN"}
                    If q.Password <> "" Then a.AddRange({q.Password, "NOKEYFILE"})
                    a.Add("FROMCL")
                    Return Seven.Launch(w, Toolbox.Tool("pea"), a.Concat(If(tar <> "", {tar}, sources)), "", reads:=total, windowIsError:=True)
                Case "lpaq8"
                    Return Plain(w, "lpaq8", {{"1", "3", "6", "7", "8"}(q.Level), "files.tar", "out.lpaq8"}, tar, target, total)
                Case Else ' paq8o adds its own ending
                    Return Plain(w, "paq8o", {"-" & {"1", "3", "5", "6", "7"}(q.Level), "out", "files.tar"}, tar, target, total)
            End Select
        Finally
            If home.Made Then Temp.Remove(home.Dir)
            If tar <> "" Then Temp.Remove(Path.GetDirectoryName(tar))
        End Try
    End Function

    ''' <summary>The PAQ programs know only the computer's own alphabet: plain names here, the real one afterwards.</summary>
    Private Function Plain(w As Work, tool As String, args As String(), tar As String, target As String, total As Long) As ToolRun
        Dim dir = Path.GetDirectoryName(tar), made = Path.Combine(dir, "out." & tool)
        Dim r = Seven.Launch(w, Toolbox.Tool(tool), args, dir, reads:=total, prints:=tool = "paq8o")
        If r.Code = 0 AndAlso File.Exists(made) Then File.Move(made, target)
        Return r
    End Function

    Private Function AllAscii(sources As IEnumerable(Of String)) As Boolean
        Return sources.All(Function(s) Path.GetFileName(s.TrimEnd("\"c)).All(Function(c) AscW(c) < 127) AndAlso
            (File.Exists(s) OrElse Directory.EnumerateFileSystemEntries(s, "*", SearchOption.AllDirectories).All(Function(x) x.Substring(s.Length).All(Function(c) AscW(c) < 127))))
    End Function

    Public Function SizeOf1(p As String) As Long
        If File.Exists(p) Then Return New FileInfo(p).Length
        If Not Directory.Exists(p) Then Return 0
        Return New DirectoryInfo(p).EnumerateFiles("*", New EnumerationOptions With {.RecurseSubdirectories = True, .IgnoreInaccessible = True, .AttributesToSkip = FileAttributes.ReparsePoint}).Sum(Function(x) x.Length)
    End Function

    ''' <summary>Another format: unpack, pack, test. The old archive goes to the Recycle Bin only if asked and only after the test.</summary>
    Public Function Convert(w As Work, file As String, q As PackRequest) As List(Of String)
        Dim whole = w.PartNow, most = whole.UpTo - whole.From
        w.Part(whole.From, whole.From + most * 0.35)
        Dim a = Archive.Open(w, file), folder = Path.GetDirectoryName(a.SourcePath)
        Archive.NeedSpace(folder, a.Info.TotalSize)
        Dim stage = Path.Combine(folder, "~omniarchiver-" & Guid.NewGuid().ToString("N").Substring(0, 8))
        Dim key = Name1(New PackRequest With {.FormatId = q.FormatId, .Level = q.Level, .Password = q.Password}), cut = 0.35
        Dim out = Speeds.Expect(a.SpeedKey(), a.Load()).Seconds, into = Speeds.Expect("pack:" & key, a.Load()).Seconds, back = Speeds.Expect("test:" & key, a.Load()).Seconds
        If out > 0 AndAlso into > 0 Then cut = Math.Clamp(out / (out + into + Math.Max(0, back)), 0.01, 0.95)
        w.Part(whole.From, whole.From + most * cut)
        Try
            a.Extract(w, stage, ExtractPlace.Here, Overwrite.Replace)
            Dim inside = Directory.GetFileSystemEntries(stage).ToList()
            If inside.Count = 0 Then Throw New UserException(T("Το αρχείο είναι άδειο.", "The archive is empty."))
            Dim q2 As New PackRequest With {.Sources = inside, .FormatId = q.FormatId, .Level = q.Level, .Password = q.Password, .HideNames = q.HideNames, .Test = True}
            Dim ext = Formats.ById(q.FormatId).Ext
            q2.Target = Formats.Free(folder, Formats.BaseName(file), ext)
            w.Part(whole.From + most * cut, whole.UpTo)
            Dim made = Create(w, q2)
            If q.RemoveSources Then Trash.Send(Pieces(a.SourcePath))
            Return made
        Finally
            Temp.Remove(stage)
        End Try
    End Function

    ''' <summary>All the files of a split archive, or just the one.</summary>
    Public Function Pieces(first As String) As List(Of String)
        Dim dir = Path.GetDirectoryName(first), name = Path.GetFileName(first), rx = ""
        Dim m = Text.RegularExpressions.Regex.Match(name, "^(.*\.part)\d+(\.rar)$", Text.RegularExpressions.RegexOptions.IgnoreCase)
        If m.Success Then
            rx = "^" & Text.RegularExpressions.Regex.Escape(m.Groups(1).Value) & "\d+\.rar$"
        ElseIf name.EndsWith(".001", StringComparison.Ordinal) Then
            rx = "^" & Text.RegularExpressions.Regex.Escape(name.Substring(0, name.Length - 3)) & "\d{3}$"
        ElseIf name.EndsWith(".rar", StringComparison.OrdinalIgnoreCase) OrElse name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) Then
            rx = "^" & Text.RegularExpressions.Regex.Escape(name.Substring(0, name.Length - 3)) & If(name.EndsWith("p"c) OrElse name.EndsWith("P"c), "z\d{2,3}$", "r\d{2,3}$")
        End If
        If name.EndsWith(".ace", StringComparison.OrdinalIgnoreCase) Then rx = "^" & Text.RegularExpressions.Regex.Escape(name.Substring(0, name.Length - 3)) & "c\d{2,3}$"
        m = Text.RegularExpressions.Regex.Match(name, "^(.*\.)\d{6}\.pea$", Text.RegularExpressions.RegexOptions.IgnoreCase)
        If m.Success Then rx = "^" & Text.RegularExpressions.Regex.Escape(m.Groups(1).Value) & "\d{6}\.pea$"
        Dim all As New List(Of String) From {first}
        If rx <> "" Then all.AddRange(Directory.GetFiles(dir).Where(Function(f) f <> first AndAlso Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f), rx, Text.RegularExpressions.RegexOptions.IgnoreCase)))
        Return all
    End Function
End Module

''' <summary>The Recycle Bin.</summary>
Public Module Trash
    <Runtime.InteropServices.StructLayout(Runtime.InteropServices.LayoutKind.Sequential, CharSet:=Runtime.InteropServices.CharSet.Unicode)>
    Private Structure SHFILEOPSTRUCT
        Public hwnd As IntPtr
        Public wFunc As UInteger
        Public pFrom As IntPtr
        Public pTo As IntPtr
        Public fFlags As UShort
        Public fAnyOperationsAborted As Integer
        Public hNameMappings As IntPtr
        Public lpszProgressTitle As IntPtr
    End Structure
    <Runtime.InteropServices.DllImport("shell32.dll", CharSet:=Runtime.InteropServices.CharSet.Unicode)>
    Private Function SHFileOperationW(ByRef op As SHFILEOPSTRUCT) As Integer
    End Function

    ''' <summary>Windows still asks when something is too big for the bin and would be lost.</summary>
    Public Sub Send(files As IReadOnlyList(Of String))
        If Not OperatingSystem.IsWindows() Then
            For Each f In files
                If Directory.Exists(f) Then Directory.Delete(f, True) Else File.Delete(f)
            Next
            Return
        End If
        Dim runner As New Threading.Thread(Sub()
                                          For i = 0 To files.Count - 1 Step 200
                                              Dim from = Runtime.InteropServices.Marshal.StringToHGlobalUni(String.Join(ControlChars.NullChar, files.Skip(i).Take(200).Select(Function(f) f.TrimEnd("\"c))) & ControlChars.NullChar & ControlChars.NullChar)
                                              Try
                                                  Dim op As New SHFILEOPSTRUCT With {.wFunc = 3, .pFrom = from, .fFlags = &H40 Or &H10 Or &H4 Or &H400 Or &H4000}
                                                  SHFileOperationW(op)
                                              Finally
                                                  Runtime.InteropServices.Marshal.FreeHGlobal(from)
                                              End Try
                                          Next
                                      End Sub)
        runner.SetApartmentState(Threading.ApartmentState.STA)
        runner.Start()
        runner.Join()
        If files.Any(Function(f) File.Exists(f) OrElse Directory.Exists(f)) Then Throw New UserException(T("Κάτι δεν πήγε στον Κάδο Ανακύκλωσης. Ίσως είναι ανοιχτό σε άλλο πρόγραμμα.", "Something could not be moved to the Recycle Bin. Maybe it is open in another program."))
    End Sub
End Module
