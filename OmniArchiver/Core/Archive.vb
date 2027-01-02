Imports System.IO
Imports System.IO.Compression
Imports System.Text.RegularExpressions

''' <summary>An open archive: its list, its password and everything that can be done with it.</summary>
Public Class Archive
    ''' <summary>The file the user knows.</summary>
    Public Property SourcePath As String = ""
    ''' <summary>What 7-Zip reads: the same file, or the tar that was inside a .tar.gz, .tar.zst….</summary>
    Public Property WorkPath As String = ""
    Public Property Info As New ArcInfo()
    Public Property Password As String = ""
    Public Property HiddenNames As Boolean
    ''' <summary>Why it can't be changed, "" = it can.</summary>
    Public Property LockedWhy As String = ""
    Private _verified As Boolean
    ''' <summary>Set for the kinds that 7-Zip doesn't know.</summary>
    Private _other As Outsider
    Public ReadOnly Property IsOmni As Boolean
        Get
            Return TypeOf _other Is OmniOutsider
        End Get
    End Property

    Public ReadOnly Property Name As String
        Get
            Return Path.GetFileName(SourcePath)
        End Get
    End Property

    Public Shared Function Open(w As Work, file As String, Optional password As String = "") As Archive
        file = Formats.FirstVolume(Path.GetFullPath(file))
        If Not IO.File.Exists(file) Then Throw New UserException(T("Δεν υπάρχει πια: ", "It no longer exists: ") & file)
        Dim a As New Archive With {.SourcePath = file, .WorkPath = file, .Password = password}
        w.Stage = T("Άνοιγμα", "Opening") : w.FileName = Path.GetFileName(file) : w.Report(-1)
        If Sealed.Knows(file) Then
            a.UnpackSealed(w)
        ElseIf Formats.IsBrotli(file) OrElse Formats.IsPackedTar(file) Then
            a.UnpackTar(w)
        Else
            a._other = Outsider.ForFile(file)
        End If
        a.Read(w)
        If Sealed.Knows(file) Then a.Info.Type = Path.GetExtension(file).TrimStart("."c).ToUpperInvariant()
        a.LockedWhy = a.WhyLocked()
        Return a
    End Function

    ''' <summary>Unpacks the outer layer of a .tar.gz and the like, so that the files inside can be shown.</summary>
    Private Sub UnpackTar(w As Work)
        Dim dir = Temp.NewFolder(), isTar = Formats.IsPackedTar(SourcePath)
        Dim inner = Path.Combine(dir, If(isTar, Formats.BaseName(SourcePath) & ".tar", Path.GetFileNameWithoutExtension(SourcePath)))
        w.Stage = T("Ανάγνωση", "Reading")
        If Formats.IsBrotli(SourcePath) Then
            Try
                Using src = IO.File.OpenRead(SourcePath), br As New BrotliStream(src, CompressionMode.Decompress), dst = IO.File.Create(inner)
                    Dim buf(131071) As Byte
                    Do
                        w.Breathe()
                        Dim n = br.Read(buf, 0, buf.Length)
                        If n = 0 Then Exit Do
                        dst.Write(buf, 0, n)
                        w.Report(src.Position * 100.0 / Math.Max(1, src.Length))
                    Loop
                End Using
            Catch ex As Exception When TypeOf ex Is InvalidDataException OrElse TypeOf ex Is InvalidOperationException
                Throw New UserException(T("Δεν είναι αρχείο Brotli ή είναι χαλασμένο.", "This is not a Brotli file, or it is damaged."))
            End Try
            If Not isTar Then
                ' one single file: put in a tar so that everything else works the same
                Dim tar = Path.Combine(dir, "~.tar")
                Check(Seven.Run(w, {"a", "-ttar", "--", tar, inner}))
                Temp.Remove(inner)
                inner = tar
            End If
        Else
            Dim r As ToolRun = Nothing, total = 0L
            Dim outer = Seven.List(w, SourcePath, "", r)
            If outer Is Nothing Then Throw New UserException(Seven.Explain(r))
            total = outer.TotalSize
            Using dst = IO.File.Create(inner)
                r = Seven.Run(w, {"x", "-so", "--", SourcePath}, output:=Sub(s) w.Copy(s, dst, total))
            End Using
            If r.Code > 1 Then Throw New UserException(Seven.Explain(r))
            Dim probe As ToolRun = Nothing
            ' called .tgz but no tar inside: show the packed file as it is
            If Seven.List(w, inner, "", probe) Is Nothing Then Temp.Remove(inner) : Return
        End If
        WorkPath = inner
    End Sub

    ''' <summary>PEA and PAQ: unpacked to a tar of their contents (or the tar that was inside), so everything else works the same.</summary>
    Private Sub UnpackSealed(w As Work)
        Dim dir = Temp.NewFolder(), into = Path.Combine(dir, "in")
        w.Stage = T("Ανάγνωση", "Reading")
        Dim go = Function(p As String) As Boolean
                     Temp.Remove(into)
                     Directory.CreateDirectory(into)
                     Try
                         Sealed.Unpack(w, SourcePath, p, into)
                         Return True
                     Catch ex As WrongPasswordException
                         Return False
                     End Try
                 End Function
        If Not Sealed.IsLocked(SourcePath) Then
            go("")
        ElseIf Password = "" OrElse Not go(Password) Then
            WithPasswords(w, go)
        End If
        Dim inside = Directory.GetFileSystemEntries(into)
        If inside.Length = 1 AndAlso inside(0).EndsWith(".tar", StringComparison.OrdinalIgnoreCase) AndAlso File.Exists(inside(0)) Then
            WorkPath = Path.Combine(dir, "~.tar")
            File.Move(inside(0), WorkPath)
        Else
            WorkPath = Path.Combine(dir, "~.tar")
            Check(Seven.WithList(inside, Function(f) Seven.Run(w, {"a", "-ttar", "-i@" & f, "--", WorkPath})))
        End If
        Temp.Remove(into)
    End Sub

    Private Sub Read(w As Work)
        If _other IsNot Nothing Then
            Dim got As ArcInfo = Nothing
            Dim go = Function(p As String) As Boolean
                         Try
                             got = _other.List(w, SourcePath, p)
                             Return True
                         Catch ex As WrongPasswordException
                             Return False
                         End Try
                     End Function
            If Not go(Password) Then HiddenNames = True : WithPasswords(w, go) : _verified = True
            Info = got
            If IsOmni AndAlso Info.AnyEncrypted Then HiddenNames = True
            Info.PhysicalSize = Packer.Pieces(SourcePath).Sum(Function(f) New FileInfo(f).Length)
            Return
        End If
        Dim r As ToolRun = Nothing
        Dim found = Seven.List(w, WorkPath, Password, r)
        If r.BadPassword Then
            HiddenNames = True
            found = Nothing
            WithPasswords(w, Function(p)
                                 found = Seven.List(w, WorkPath, p, r)
                                 Return Not r.BadPassword
                             End Function)
            _verified = found IsNot Nothing
        End If
        If found Is Nothing Then Throw New UserException(Seven.Explain(r))
        Info = found
        If Info.PhysicalSize = 0 OrElse WorkPath <> SourcePath Then Info.PhysicalSize = New FileInfo(SourcePath).Length
    End Sub

    ''' <summary>Tries the saved passwords, then asks until one fits or the user gives up.</summary>
    Private Sub WithPasswords(w As Work, fits As Func(Of String, Boolean))
        If w.KnownPasswords IsNot Nothing Then
            For Each p In w.KnownPasswords.Invoke()
                If p <> "" AndAlso (IsOmni OrElse Not p.Contains(""""c)) AndAlso fits(p) Then Password = p : Return
            Next
        End If
        Dim wrong = Password <> ""
        Do
            If w.AskPassword Is Nothing Then Throw New UserException(If(wrong, T("Λάθος κωδικός.", "Wrong password."), T("Χρειάζεται κωδικός.", "A password is needed.")))
            Dim p = w.AskPassword.Invoke(Name, wrong)
            If p Is Nothing Then Throw New OperationCanceledException()
            If fits(p) Then Password = p : Return
            wrong = True
        Loop
    End Sub

    ''' <summary>Before unpacking or adding: makes sure the password is the right one, so nothing half-made is written.</summary>
    Public Sub EnsurePassword(w As Work)
        If _verified OrElse Not Info.AnyEncrypted Then Return
        Dim locked = Info.Items.Where(Function(i) i.Encrypted AndAlso Not i.IsDir).ToList()
        If locked.Count = 0 Then Return
        ' in a solid archive the first one is the quickest to reach
        Dim probe = If(Info.Solid, If(locked.FirstOrDefault(Function(i) i.Size > 0), locked(0)), locked.Where(Function(i) i.Size > 0).DefaultIfEmpty(locked(0)).MinBy(Function(i) i.Size))
        Dim fits = Function(p As String) As Boolean
                       If _other IsNot Nothing Then Return _other.Fits(New Quiet(w).Inner, SourcePath, p, probe, Info)
                       Dim r = Seven.WithList({probe.Path}, Function(f) Seven.Run(New Quiet(w).Inner, {"t", "-i@" & f, "--", WorkPath}, p))
                       Return Not r.BadPassword
                   End Function
        w.Report(-1)
        If Password = "" OrElse Not fits(Password) Then WithPasswords(w, fits)
        _verified = True
    End Sub

    ''' <summary>A step whose own progress must not move the bar.</summary>
    Private Class Quiet
        Public ReadOnly Inner As New Work()
        Public Sub New(outer As Work)
            outer.Token.Register(Sub() Inner.Cancel())
        End Sub
    End Class

    Private Function WhyLocked() As String
        If IsOmni Then Return If((New FileInfo(SourcePath).Attributes And FileAttributes.ReadOnly) <> 0, T("Το αρχείο είναι «μόνο για ανάγνωση».", "The file is read-only."), "")
        If WorkPath <> SourcePath Then Return T("Αυτό το είδος δεν αλλάζει επί τόπου. Κάνε το ZIP ή 7z με τη «Μετατροπή».", "This kind can't be changed in place. Turn it into ZIP or 7z with ""Convert"".")
        If Info.IsVolume Then Return T("Είναι κομμένο σε κομμάτια και δεν αλλάζει. Κάνε το ένα αρχείο με τη «Μετατροπή».", "It is split into pieces and can't be changed. Turn it into one file with ""Convert"".")
        If SourcePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) OrElse TypeSwitch() = "" Then
            Return T("Το είδος {0} μόνο ανοίγει, δεν αλλάζει. Κάνε το ZIP ή 7z με τη «Μετατροπή».", "{0} files can be opened but not changed. Turn it into ZIP or 7z with ""Convert"".").Replace("{0}", Info.Type.ToUpperInvariant())
        End If
        If (New FileInfo(SourcePath).Attributes And FileAttributes.ReadOnly) <> 0 Then Return T("Το αρχείο είναι «μόνο για ανάγνωση».", "The file is read-only.")
        Return ""
    End Function

    Private Function TypeSwitch() As String
        Select Case Info.Type.ToLowerInvariant()
            Case "zip", "7z", "tar", "wim" : Return "-t" & Info.Type.ToLowerInvariant()
        End Select
        Return ""
    End Function

    Friend Shared Sub Check(r As ToolRun)
        If r.Code > 1 Then Throw New UserException(Seven.Explain(r))
    End Sub

    ' ---------------------------------------------------------------- unpacking

    Friend Function Load(Optional some As IEnumerable(Of ArcItem) = Nothing) As Load1
        Return Load1.Of1(If(some, Info.Items).Where(Function(i) Not i.IsDir).Select(Function(i) (i.Path, i.Size)))
    End Function
    ''' <summary>The kind of archive, as far as it matters for the time: "LZMA2:24 BCJ" and "LZMA2:26" are the same.</summary>
    Friend Function SpeedKey() As String
        Dim m = If(Info.Items.Where(Function(i) Not i.IsDir AndAlso i.Method <> "").MaxBy(Function(i) i.Size)?.Method, "")
        Return "unpack:" & (Info.Type & ":" & Regex.Match(m, "^[\w.]*").Value & If(Info.Level = "", "", ":" & Info.Level) & If(Info.Solid, ":s", "") & If(Info.AnyEncrypted, ":p", "")).ToLowerInvariant().Replace("|"c, " "c)
    End Function

    ''' <summary>Unpacks everything. Returns the folder or file to show afterwards.</summary>
    Public Function Extract(w As Work, dest As String, place As ExtractPlace, policy As Overwrite) As String
        EnsurePassword(w)
        w.Stage = T("Αποσυμπίεση", "Extracting")
        Dim target = dest, show = dest
        Dim tops = Info.Items.Select(Function(i) i.Path.Split("\"c)(0)).Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToList()
        If place = ExtractPlace.Folder OrElse (place = ExtractPlace.Smart AndAlso tops.Count > 1) Then
            Dim name = Formats.BaseName(SourcePath)
            target = Path.Combine(dest, name)
            If File.Exists(target) OrElse (Directory.Exists(target) AndAlso Directory.EnumerateFileSystemEntries(target).Any()) Then target = Formats.Free(dest, name, "")
            show = target
        ElseIf tops.Count = 1 Then
            show = Path.Combine(dest, tops(0))
        End If
        policy = Decide(w, policy, Info.Items.Where(Function(i) Not i.IsDir).Select(Function(i) Path.Combine(target, Native(i.Path))))
        Dim made = Not Directory.Exists(target)
        Make(target)
        NeedSpace(target, Info.TotalSize)
        Try
            If _other Is Nothing Then
                Finish(w, w.Timed(SpeedKey(), Load(), Function() Seven.Run(w, ExtractArgs(target, policy).Concat({"--", WorkPath}), Password), Function(x) x.Code = 0))
            Else
                Dim stage = Path.Combine(target, "~omniarchiver-" & Guid.NewGuid().ToString("N").Substring(0, 8))
                Try
                    Outside(Sub() w.Timed(SpeedKey(), Load(), Function()
                                                                 _other.Extract(w, SourcePath, Password, stage, Nothing, Info)
                                                                 Return True
                                                             End Function))
                Finally
                    ' also after damage: the good files are kept
                    If Directory.Exists(stage) AndAlso Not w.Token.IsCancellationRequested Then
                        CarryMark(stage)
                        For Each e In New DirectoryInfo(stage).GetFileSystemInfos() : Merge(e, Path.Combine(target, e.Name), policy) : Next
                    End If
                    Temp.Remove(stage)
                End Try
            End If
        Catch ex As OperationCanceledException When made
            Temp.Remove(target)
            Throw
        End Try
        Return If(File.Exists(show) OrElse Directory.Exists(show), show, target)
    End Function

    Private Shared Sub Outside(job As Action)
        Try
            job()
        Catch ex As WrongPasswordException
            Throw New UserException(T("Λάθος κωδικός.", "Wrong password."))
        End Try
    End Sub

    ''' <summary>7-Zip passes on the mark "came from the internet" by itself; for the other kinds it is done here.</summary>
    Private Sub CarryMark(folder As String)
        If Not OperatingSystem.IsWindows() Then Return
        Try
            Dim mark = File.ReadAllText(SourcePath & ":Zone.Identifier")
            For Each f In Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories) : File.WriteAllText(f & ":Zone.Identifier", mark) : Next
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is NotSupportedException
            ' no mark, or a drive without such marks
        End Try
    End Sub

    Friend Shared Sub Damaged(bad As List(Of String))
        If bad.Count = 0 Then Return
        Throw New UserException(T("Το αρχείο είναι χαλασμένο. Δοκίμασε να το ξανακατεβάσεις.", "The archive is damaged. Try to download it again.") & vbCrLf & T("Χαλασμένα: ", "Damaged: ") & String.Join(", ", bad.Take(4)) & If(bad.Count > 4, "…", ""))
    End Sub

    Private Shared Function ExtractArgs(dest As String, policy As Overwrite) As String()
        Dim list = New List(Of String) From {"x", If(policy = Overwrite.Skip, "-aos", If(policy = Overwrite.KeepBoth, "-aou", "-aoa")), "-snl-", "-o" & dest}
        ' files from the internet keep the mark that makes Windows careful with them
        If OperatingSystem.IsWindows() Then list.Add("-snz1")
        Return list.ToArray()
    End Function

    Private Shared Function Native(p As String) As String
        Return p.Replace("\"c, Path.DirectorySeparatorChar)
    End Function

    Private Shared Function Decide(w As Work, policy As Overwrite, files As IEnumerable(Of String)) As Overwrite
        If policy <> Overwrite.Ask Then Return policy
        Dim there = files.Where(Function(f) File.Exists(f)).ToList()
        If there.Count = 0 Then Return Overwrite.Replace
        If w.AskOverwrite Is Nothing Then Return Overwrite.KeepBoth
        policy = w.AskOverwrite.Invoke(there.Count, Path.GetFileName(there(0)))
        If policy = Overwrite.Ask Then Throw New OperationCanceledException()
        Return policy
    End Function

    Friend Shared Sub Make(folder As String)
        Try
            Directory.CreateDirectory(folder)
        Catch ex As UnauthorizedAccessException
            Throw New UserException(T("Τα Windows δεν επιτρέπουν γράψιμο εδώ: ", "Windows doesn't allow writing here: ") & folder)
        End Try
    End Sub

    Public Shared Sub NeedSpace(folder As String, bytes As Long)
        Dim free As Long
        Try
            free = New DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))).AvailableFreeSpace
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is UnauthorizedAccessException
            Return ' network folders don't say
        End Try
        If free < bytes Then Throw New UserException(T("Δεν χωράει στον δίσκο: χρειάζονται ", "Not enough room on the drive: it needs ") & Fmt.Size(bytes) & T(" και υπάρχουν ", " and there are ") & Fmt.Size(free) & ".")
    End Sub

    ''' <summary>After unpacking or testing: damaged files are named, the good ones stay.</summary>
    Private Shared Sub Finish(w As Work, r As ToolRun)
        If r.Code = 0 Then Return
        If r.BadPassword Then Throw New UserException(Seven.Explain(r))
        Dim bad = Regex.Matches(r.Output, "ERROR: (?:CRC Failed|Data Error|Headers Error|Unsupported Method|Unexpected end of data)[^:\r\n]*: ([^\r\n]+)").Select(Function(m) m.Groups(1).Value).Distinct().ToList()
        If bad.Count > 0 Then
            Throw New UserException(Seven.Explain(r) & vbCrLf & T("Χαλασμένα: ", "Damaged: ") & String.Join(", ", bad.Take(4)) & If(bad.Count > 4, T(" και άλλα ", " and ") & (bad.Count - 4) & T("", " more"), "") &
                                    "." & vbCrLf & T("Τα υπόλοιπα αρχεία είναι εντάξει.", "The other files are fine."))
        End If
        If r.Code > 1 Then Throw New UserException(Seven.Explain(r))
        w.Warnings.Add(T("Το 7-Zip έδωσε μια προειδοποίηση, αλλά τα αρχεία βγήκαν.", "7-Zip gave a warning, but the files are there."))
    End Sub

    ''' <summary>Unpacks only some files or folders; "folder" is where they are inside the archive, and is not repeated outside.</summary>
    Public Function ExtractItems(w As Work, items As IReadOnlyList(Of String), folder As String, dest As String, policy As Overwrite) As List(Of String)
        EnsurePassword(w)
        w.Stage = T("Αποσυμπίεση", "Extracting")
        Make(dest)
        Dim want = Info.Items.Where(Function(i) items.Any(Function(p) IsUnder(i.Path, p))).ToList()
        NeedSpace(dest, want.Sum(Function(i) i.Size))
        Dim skip = If(folder = "", 0, folder.Length + 1)
        policy = Decide(w, policy, want.Where(Function(i) Not i.IsDir).Select(Function(i) Path.Combine(dest, Native(i.Path.Substring(skip)))))
        Dim stage = Path.Combine(dest, "~omniarchiver-" & Guid.NewGuid().ToString("N").Substring(0, 8)), result As New List(Of String)
        Try
            If _other Is Nothing Then
                Finish(w, Seven.WithList(items, Function(f) w.Timed(SpeedKey() & ":part", Load(want), Function() Seven.Run(w, ExtractArgs(stage, Overwrite.Replace).Concat({"-i@" & f, "--", WorkPath}), Password), Function(x) x.Code = 0)))
            Else
                Outside(Sub() w.Timed(SpeedKey() & ":part", Load(want), Function()
                                                                            _other.Extract(w, SourcePath, Password, stage, items, Info)
                                                                            Return True
                                                                        End Function))
                CarryMark(stage)
            End If
            Dim from = stage
            For i = 1 To If(folder = "", 0, folder.Split("\"c).Length)
                from = Directory.GetDirectories(from).First() ' only this one was unpacked, maybe under a name Windows accepts
            Next
            For Each e In New DirectoryInfo(from).GetFileSystemInfos()
                Merge(e, Path.Combine(dest, e.Name), policy)
                result.Add(Path.Combine(dest, e.Name))
            Next
        Finally
            Temp.Remove(stage)
        End Try
        Return result
    End Function

    Private Shared Sub Merge(e As FileSystemInfo, target As String, policy As Overwrite)
        Dim d = TryCast(e, DirectoryInfo)
        If d IsNot Nothing Then
            If Not Directory.Exists(target) AndAlso Not File.Exists(target) Then d.MoveTo(target) : Return
            Directory.CreateDirectory(target)
            For Each c In d.GetFileSystemInfos() : Merge(c, Path.Combine(target, c.Name), policy) : Next
        ElseIf Not File.Exists(target) Then
            File.Move(e.FullName, target)
        ElseIf policy = Overwrite.Replace Then
            File.Move(e.FullName, target, True)
        ElseIf policy = Overwrite.KeepBoth Then
            File.Move(e.FullName, Formats.Free(Path.GetDirectoryName(target), Path.GetFileNameWithoutExtension(target), Path.GetExtension(target)))
        End If
    End Sub

    Public Shared Function IsUnder(p As String, top As String) As Boolean
        Return p.Equals(top, StringComparison.OrdinalIgnoreCase) OrElse (p.Length > top.Length AndAlso p(top.Length) = "\"c AndAlso p.StartsWith(top, StringComparison.OrdinalIgnoreCase))
    End Function

    Public Sub Test(w As Work)
        EnsurePassword(w)
        w.Stage = T("Έλεγχος", "Testing")
        If _other IsNot Nothing Then Outside(Sub() w.Timed(SpeedKey() & ":test", Load(), Function()
                                                                                                    _other.Test(w, SourcePath, Password, Info)
                                                                                                    Return True
                                                                                                End Function)) : Return
        Finish(w, w.Timed(SpeedKey() & ":test", Load(), Function() Seven.Run(w, {"t", "--", WorkPath}, Password), Function(x) x.Code = 0))
    End Sub

    ' ---------------------------------------------------------------- changes (zip, 7z, tar, wim)

    ''' <summary>Changes that the .omni engine makes by itself.</summary>
    Private Sub EditOmni(w As Work, change As Action)
        If LockedWhy <> "" Then Throw New UserException(LockedWhy)
        Outside(change)
        Read(w)
    End Sub

    Private Function Edit(w As Work, command As String, more As IEnumerable(Of String), Optional dir As String = "") As ToolRun
        If LockedWhy <> "" Then Throw New UserException(LockedWhy)
        Dim args As New List(Of String) From {command, TypeSwitch()}
        If HiddenNames Then args.Add("-mhe=on")
        If command = "a" AndAlso Password <> "" AndAlso Info.Type = "zip" Then args.Add(If(Info.Items.Any(Function(i) i.Method.Contains("ZipCrypto")), "-mem=ZipCrypto", "-mem=AES256"))
        If Info.Type = "zip" Then args.Add("-mcu=on")
        args.AddRange(more)
        Dim r = Seven.Run(w, args, Password, dir)
        Check(r)
        Read(w)
        Return r
    End Function

    ''' <summary>Puts files and folders into a folder of the archive ("" = the top). Files of the same name are replaced.</summary>
    Public Sub Add(w As Work, sources As IReadOnlyList(Of String), folder As String)
        EnsurePassword(w)
        w.Stage = T("Προσθήκη", "Adding")
        If IsOmni Then Packer.NoTwins(sources) : EditOmni(w, Sub() Omni.Add(w, SourcePath, Password, Info, sources, folder)) : Return
        If folder = "" Then
            Packer.NoTwins(sources)
            Seven.WithList(sources, Function(f) Edit(w, "a", {"-i@" & f, "--", WorkPath}))
        Else
            ' 7-Zip stores the names it is given, so the files get a second home under the right folder
            Dim root = Temp.NewFolder()
            Try
                Dim into = Path.Combine(root, Native(folder))
                Directory.CreateDirectory(into)
                Mirror.Copy(w, sources, into)
                Edit(w, "a", {"--", WorkPath, Native(folder.Split("\"c)(0))}, root)
            Finally
                Temp.Remove(root)
            End Try
        End If
    End Sub

    Public Sub Delete(w As Work, items As IReadOnlyList(Of String))
        If HiddenNames Then EnsurePassword(w)
        w.Stage = T("Διαγραφή", "Deleting")
        If IsOmni Then EditOmni(w, Sub() Omni.Delete(w, SourcePath, Password, items)) : Return
        Seven.WithList(items, Function(f) Edit(w, "d", {"-i@" & f, "--", WorkPath}))
    End Sub

    Public Sub Rename(w As Work, item As String, newName As String)
        newName = newName.Trim()
        If newName = "" OrElse newName.IndexOfAny("\/:*?""<>|".ToCharArray()) >= 0 OrElse newName = "." OrElse newName = ".." Then Throw New UserException(T("Αυτό το όνομα δεν γίνεται. Μην βάζεις \ / : * ? "" < > |", "This name is not possible. Don't use \ / : * ? "" < > |"))
        Dim cut = item.LastIndexOf("\"c), target = If(cut < 0, "", item.Substring(0, cut + 1)) & newName
        If target = item Then Return
        If Not target.Equals(item, StringComparison.OrdinalIgnoreCase) AndAlso Info.Items.Any(Function(i) IsUnder(i.Path, target)) Then Throw New UserException(T("Υπάρχει ήδη αρχείο με αυτό το όνομα.", "There is already a file with this name."))
        w.Stage = T("Μετονομασία", "Renaming")
        If IsOmni Then EditOmni(w, Sub() Omni.Rename(w, SourcePath, Password, item, target)) : Return
        Edit(w, "rn", {"--", WorkPath, Native(item), Native(target)})
    End Sub

    ''' <summary>Only for .omni. "" takes the comment away.</summary>
    Public Sub SetComment(w As Work, text As String)
        w.Stage = T("Σχόλιο", "Comment")
        If Not IsOmni Then Throw New UserException(T("Σχόλιο γράφεται μόνο στα .omni.", "Only .omni archives can get a comment here."))
        EditOmni(w, Sub() Omni.SetComment(w, SourcePath, Password, text))
    End Sub

    Public Sub NewFolder(w As Work, folder As String, name As String)
        name = name.Trim()
        If name = "" OrElse name.IndexOfAny("\/:*?""<>|".ToCharArray()) >= 0 Then Throw New UserException(T("Αυτό το όνομα δεν γίνεται.", "This name is not possible."))
        Dim full = If(folder = "", name, folder & "\" & name)
        If Info.Items.Any(Function(i) IsUnder(i.Path, full)) Then Throw New UserException(T("Υπάρχει ήδη.", "It is already there."))
        Dim root = Temp.NewFolder()
        Try
            Directory.CreateDirectory(Path.Combine(root, Native(full)))
            If IsOmni Then EditOmni(w, Sub() Omni.Add(w, SourcePath, Password, Info, {Path.Combine(root, Native(full))}, folder)) : Return
            Edit(w, "a", {"--", WorkPath, Native(full.Split("\"c)(0))}, root)
        Finally
            Temp.Remove(root)
        End Try
    End Sub
End Class

''' <summary>A second copy of some files in a temporary folder: hard links where possible, so it takes no time and no room.</summary>
Friend Module Mirror
    <Runtime.InteropServices.DllImport("kernel32.dll", CharSet:=Runtime.InteropServices.CharSet.Unicode, SetLastError:=True)>
    Private Function CreateHardLinkW(newName As String, oldName As String, reserved As IntPtr) As Boolean
    End Function

    Public Sub One(source As String, target As String)
        If OperatingSystem.IsWindows() AndAlso CreateHardLinkW(target, source, IntPtr.Zero) Then Return
        File.Copy(source, target, True)
    End Sub

    Public Sub Copy(w As Work, sources As IEnumerable(Of String), into As String)
        For Each s In sources
            Dim target = Path.Combine(into, Path.GetFileName(s.TrimEnd("\"c, "/"c)))
            If Directory.Exists(s) Then
                Directory.CreateDirectory(target)
                Copy(w, Directory.EnumerateFileSystemEntries(s), target)
            Else
                w.Breathe()
                One(s, target)
            End If
        Next
    End Sub
End Module
