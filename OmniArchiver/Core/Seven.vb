Imports System.Diagnostics
Imports System.Globalization
Imports System.IO
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading.Tasks

Public Class ToolRun
    Public Property Code As Integer
    Public Property Output As String = ""
    Public ReadOnly Property BadPassword As Boolean
        Get
            Return Code <> 0 AndAlso (Output.Contains("Wrong password") OrElse Output.Contains("Enter password") OrElse Output.Contains("password is incorrect"))
        End Get
    End Property
End Class

''' <summary>Runs 7-Zip's command line program and reads its answers (always in English).</summary>
Public Module Seven
    Public Property Exe As String = ""
    Private ReadOnly Utf8 As New UTF8Encoding(False)

    Public Function Run(w As Work, args As IEnumerable(Of String), Optional password As String = "", Optional dir As String = "",
                        Optional input As Action(Of Stream) = Nothing, Optional output As Action(Of Stream) = Nothing) As ToolRun
        If password.Contains(""""c) Then Throw New UserException(T("Ο κωδικός δεν μπορεί να έχει διπλά εισαγωγικά ("").", "The password can't contain double quotes ("")."))
        Dim all = args.ToList()
        all.InsertRange(1, {"-sccUTF-8", "-scsUTF-8", "-spd", If(output Is Nothing, "-bsp1", "-bsp0")})
        If password <> "" Then all.Insert(1, "-p" & password)
        Return Launch(w, Exe, all, dir, input, output)
    End Function

    Public Function Launch(w As Work, program As String, args As IEnumerable(Of String), dir As String,
                           Optional input As Action(Of Stream) = Nothing, Optional output As Action(Of Stream) = Nothing,
                           Optional reads As Long = 0, Optional windowIsError As Boolean = False, Optional prints As Boolean = False) As ToolRun
        If Not File.Exists(program) Then Throw New UserException(T("Λείπει από τον φάκελο tools το πρόγραμμα ", "This program is missing from the tools folder: ") & Path.GetFileName(program) & T(". Κάνε ξανά εγκατάσταση.", ". Please install again."))
        Dim psi As New ProcessStartInfo(program) With {.UseShellExecute = False, .CreateNoWindow = True, .WorkingDirectory = If(dir = "", Path.GetTempPath(), dir),
            .RedirectStandardInput = True, .RedirectStandardOutput = True, .RedirectStandardError = True, .StandardOutputEncoding = Utf8, .StandardErrorEncoding = Utf8}
        For Each a In args : psi.ArgumentList.Add(a) : Next
        w.Breathe()
        Using p = Process.Start(psi)
            w.Add(p)
            Dim failed = False, seen As New Stopwatch(), told = prints, top = 0.0
            ' what the program prints and what it has read: the larger one counts, unless it prints every step (alone)
            Dim lift = Sub(percent As Double, alone As Boolean)
                           SyncLock seen
                               If alone Then told = True
                               If percent > top Then top = percent : w.Report(percent)
                           End SyncLock
                       End Sub
            ' "reads" = how much the program will read in all; "windowIsError" = it only opens a window to complain; "prints" = it tells itself how far it is, and reads more than once
            Dim watch = If(Not OperatingSystem.IsWindows() OrElse (reads <= 0 AndAlso Not windowIsError), Nothing,
                           New Threading.Timer(Sub()
                                                   Try
                                                       If reads > 0 AndAlso Not told Then
                                                           Dim done = ProcessControl.BytesRead(p)
                                                           If done > 0 Then lift(Math.Min(99, done * 100.0 / reads), False)
                                                       End If
                                                       ' a complaint waits for a click; a window that only flashes by is none
                                                       If windowIsError Then
                                                           If Not ProcessControl.ShowsWindow(p.Id) Then
                                                               seen.Reset()
                                                           ElseIf Not seen.IsRunning Then
                                                               seen.Start()
                                                           ElseIf seen.ElapsedMilliseconds > 1500 Then
                                                               failed = True : p.Kill(True)
                                                           End If
                                                       End If
                                                   Catch ex As Exception
                                                       ' only a look at the progress: whatever goes wrong here must not end the program
                                                   End Try
                                               End Sub, Nothing, 60, 60))
            Try
                Using w.Token.Register(Sub()
                                           Try
                                               p.Kill(True)
                                           Catch ex As Exception
                                           End Try
                                       End Sub)
                    Dim err = p.StandardError.ReadToEndAsync(), feeding As Task = Task.CompletedTask
                    If input Is Nothing Then
                        p.StandardInput.Close()
                    Else
                        feeding = Task.Run(Sub()
                                               Using s = p.StandardInput.BaseStream : input(s) : End Using
                                           End Sub)
                    End If
                    Dim text = ""
                    If output Is Nothing Then text = ReadOutput(p.StandardOutput, w, input Is Nothing, If(reads > 0, lift, Nothing)) Else output(p.StandardOutput.BaseStream)
                    p.WaitForExit()
                    w.Token.ThrowIfCancellationRequested()
                    Dim r As New ToolRun With {.Code = If(failed, -1, p.ExitCode), .Output = text & vbLf & err.Result}
                    Try
                        feeding.GetAwaiter().GetResult()
                    Catch ex As IOException When r.Code <> 0
                        ' the program stopped listening because of its own error, which is reported below
                    End Try
                    Return r
                End Using
            Catch ex As Exception When w.Token.IsCancellationRequested
                Throw New OperationCanceledException()
            Finally
                watch?.Dispose()
                Try
                    If Not p.HasExited Then p.Kill(True)
                Catch ex As InvalidOperationException
                End Try
                w.Remove(p)
            End Try
        End Using
    End Function

    Private ReadOnly Progress As New Regex("^\s*(\d{1,3})%(?:\s+\d+)?(?:\s+[-+UTDR=.]\s+(.+?))?\s*$", RegexOptions.Compiled)

    ' FreeArc writes " 0.8%", ZPAQ "14.54% 0:00:08 + C:/a/b.bin 59334019" or "… > C:/out/b.bin"
    Private ReadOnly Others As New Regex("^\s*(?:(\d{1,3}(?:\.\d+)?)%\s*)?(?:\d+:\d\d:\d\d\s+)?(?:[+>]\s+(.+?)(?:\s+\d+(?:\s+->\s+\d+)?)?|\[\d+\.\.\d+\].*)?\s*$", RegexOptions.Compiled)
    Private ReadOnly PaqStart As New Regex("^.+ (\d+) ->  *(\d+)$", RegexOptions.Compiled)
    Private ReadOnly Scan As New Regex("^\s*(\d+)M\s+(?:(\d+)\s+)?Scan\b", RegexOptions.Compiled)

    ''' <summary>7-Zip rewrites one line with backspaces; every piece like " 42% 3 + name" is a progress report, the rest is text.</summary>
    Private Function ReadOutput(r As StreamReader, w As Work, show As Boolean, lift As Action(Of Double, Boolean)) As String
        Dim text As New StringBuilder(), line As New StringBuilder(), buf(8191) As Char
        Dim stage = w.Stage, before = w.FileName, scanning = False, other = lift IsNot Nothing
        Dim found = Sub(percent As Double)
                        If scanning Then scanning = False : w.Stage = stage : w.FileName = before
                        w.Report(percent)
                    End Sub
        ' a big folder takes time before the first percent: meanwhile it shows how many files have been found
        Dim scans = Function(s As String) As Boolean
                        Dim m = If(other OrElse Not s.Contains(" Scan", StringComparison.Ordinal), Match.Empty, Scan.Match(s))
                        If Not m.Success Then Return False
                        If show Then
                            scanning = True : w.Stage = T("Βρίσκω τα αρχεία", "Finding the files")
                            If m.Groups(2).Success Then w.FileName = Long.Parse(m.Groups(2).Value).ToString("N0", Fmt.Culture()) & T(" αρχεία, ", " files, ") & Fmt.Size(Long.Parse(m.Groups(1).Value) << 20)
                        End If
                        Return True
                    End Function
        Dim size = 0L
        ' for the other programs; True = the piece was only about progress
        Dim reports = Function(s As String) As Boolean
                          If Not other OrElse Not show OrElse s.Length > 2000 Then Return False
                          ' PAQ8O: "name 600000 ->      4096", then only the place it has come to
                          Dim start = PaqStart.Match(s), place = 0L
                          If start.Success Then size = Long.Parse(start.Groups(1).Value) : place = Long.Parse(start.Groups(2).Value)
                          If size > 0 AndAlso (start.Success OrElse (s.Length = 12 AndAlso Long.TryParse(s, NumberStyles.AllowLeadingWhite, CultureInfo.InvariantCulture, place))) Then lift(Math.Min(99.9, place * 100.0 / size), True) : Return True
                          Dim m = Others.Match(s)
                          If Not m.Success OrElse Not (m.Groups(1).Success OrElse m.Groups(2).Success) Then Return False
                          If m.Groups(1).Success Then lift(Math.Min(99.9, Double.Parse(m.Groups(1).Value, CultureInfo.InvariantCulture)), Not s.Contains(":"c))
                          If m.Groups(2).Success Then
                              Dim name = m.Groups(2).Value.Replace("/"c, "\"c), cut = name.IndexOf("\~omniarchiver-", StringComparison.Ordinal)
                              If cut >= 0 Then cut = name.IndexOf("\"c, cut + 1)
                              w.FileName = name.Substring(cut + 1)
                          End If
                          Return True
                      End Function
        Dim flush = Sub()
                        If line.Length = 0 Then Return
                        Dim s = line.ToString()
                        line.Clear()
                        If scans(s) OrElse reports(s) Then Return
                        Dim m = If(s.Contains("%"c), Progress.Match(s), Match.Empty)
                        If m.Success Then
                            If show Then
                                found(Integer.Parse(m.Groups(1).Value))
                                If m.Groups(2).Success Then w.FileName = m.Groups(2).Value
                            End If
                        Else
                            text.Append(s)
                        End If
                    End Sub
        Do
            Dim n = r.Read(buf, 0, buf.Length)
            If n = 0 Then Exit Do
            For i = 0 To n - 1
                Dim c = buf(i)
                If c = ControlChars.Back OrElse c = ControlChars.Cr Then
                    flush()
                ElseIf c = ControlChars.Lf Then
                    flush() : text.Append(ControlChars.Lf)
                Else
                    line.Append(c)
                End If
            Next
            ' 7-Zip waits between reports, so what has arrived is shown at once
            If line.Length > 0 AndAlso line.Length < 600 AndAlso show Then
                Dim s = line.ToString(), m = If(other, Match.Empty, Progress.Match(s))
                If m.Success Then
                    found(Integer.Parse(m.Groups(1).Value))
                ElseIf Not scans(s) AndAlso s.EndsWith("%"c) Then
                    reports(s)
                End If
            End If
        Loop
        flush()
        Return text.ToString()
    End Function

    ''' <summary>Runs work with a temporary list of names.</summary>
    Public Function WithList(names As IEnumerable(Of String), work As Func(Of String, ToolRun)) As ToolRun
        Dim f = Path.Combine(Temp.Root, "list-" & Guid.NewGuid().ToString("N") & ".txt")
        Try
            File.WriteAllLines(f, names.Select(Function(n) If(Path.DirectorySeparatorChar = "\"c, n, n.Replace("\"c, "/"c))), Utf8)
            Return work(f)
        Finally
            Temp.Remove(f)
        End Try
    End Function

    Public Function List(w As Work, archive As String, password As String, ByRef run As ToolRun) As ArcInfo
        run = Seven.Run(w, {"l", "-slt", "--", archive}, password)
        If run.BadPassword Then Return Nothing
        If run.Code > 1 AndAlso Not run.Output.Contains(vbLf & "----------") Then Return Nothing
        Return Parse(run.Output, Path.GetFileName(archive))
    End Function

    Public Function Parse(text As String, fileName As String) As ArcInfo
        Dim info As New ArcInfo(), lines = text.Split(ControlChars.Lf).Select(Function(l) l.TrimEnd(ControlChars.Cr)).ToArray()
        Dim body = Array.FindIndex(lines, Function(l) l.StartsWith("----------", StringComparison.Ordinal))
        If body < 0 Then body = lines.Length
        For i = 0 To body - 1
            Dim s = lines(i)
            If s.StartsWith("Comment =", StringComparison.Ordinal) Then
                Dim first = s.Substring(9).Trim()
                If first = "" AndAlso i + 1 < body AndAlso lines(i + 1) = "{" Then
                    Dim last = Array.IndexOf(lines, "}", i + 2)
                    If last > 0 Then first = String.Join(vbCrLf, lines.Skip(i + 2).Take(last - i - 2)) : i = last
                End If
                info.Comment = first
                Continue For
            End If
            ' a split archive lists its outer layer first, the inner one last
            If s.StartsWith("Type = ", StringComparison.Ordinal) Then
                If s = "Type = Split" Then info.IsVolume = True Else info.Type = s.Substring(7)
            ElseIf s = "Solid = +" Then
                info.Solid = True
            ElseIf s = "Multivolume = +" OrElse (s.StartsWith("Volumes = ", StringComparison.Ordinal) AndAlso s <> "Volumes = 1") Then
                info.IsVolume = True
            ElseIf s.StartsWith("Physical Size = ", StringComparison.Ordinal) Then
                Long.TryParse(s.Substring(16), info.PhysicalSize)
            End If
        Next
        Dim cur As ArcItem = Nothing
        For i = body + 1 To lines.Length - 1
            Dim k = lines(i).IndexOf(" = ", StringComparison.Ordinal)
            If k < 0 Then Continue For
            Dim key = lines(i).Substring(0, k), value = lines(i).Substring(k + 3), fresh = i = body + 1 OrElse lines(i - 1) = ""
            If fresh AndAlso (key = "Path" OrElse cur Is Nothing) Then
                cur = New ArcItem With {.Path = If(key = "Path", value.Replace("/"c, "\"c).Trim("\"c), Path.GetFileNameWithoutExtension(fileName))}
                ' "./docs/a.txt" and "." of tar files
                While cur.Path.StartsWith(".\", StringComparison.Ordinal) : cur.Path = cur.Path.Substring(2) : End While
                If cur.Path <> "." AndAlso cur.Path <> "" Then info.Items.Add(cur)
                If key = "Path" Then Continue For
            End If
            If cur Is Nothing Then Continue For
            Select Case key
                Case "Folder" : If value = "+" Then cur.IsDir = True
                Case "Size" : Long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, cur.Size)
                Case "Packed Size" : If value <> "" Then Long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, cur.Packed)
                Case "Modified"
                    If value.Length >= 19 Then Date.TryParseExact(value.Substring(0, 19), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, cur.Modified)
                Case "Attributes" : If value.StartsWith("D", StringComparison.Ordinal) Then cur.IsDir = True
                Case "CRC" : cur.Crc = value
                Case "Encrypted" : If value = "+" Then cur.Encrypted = True
                Case "Method" : cur.Method = value
            End Select
        Next
        Return info
    End Function

    ''' <summary>What went wrong, in plain words.</summary>
    Public Function Explain(r As ToolRun) As String
        Dim o = r.Output
        If r.BadPassword Then Return T("Λάθος κωδικός.", "Wrong password.")
        If o.Contains("Missing volume", StringComparison.OrdinalIgnoreCase) OrElse o.Contains("Unexpected end of archive", StringComparison.OrdinalIgnoreCase) Then
            Return T("Το αρχείο δεν είναι ολόκληρο: λείπει κομμάτι του ή δεν κατέβηκε μέχρι το τέλος.", "The archive is not complete: a piece is missing or the download stopped early.")
        End If
        If o.Contains("No space left", StringComparison.OrdinalIgnoreCase) OrElse o.Contains("not enough space", StringComparison.OrdinalIgnoreCase) Then Return T("Γέμισε ο δίσκος.", "The disk is full.")
        If o.Contains("Unsupported Method", StringComparison.OrdinalIgnoreCase) Then Return T("Το αρχείο έχει μέθοδο συμπίεσης που δεν υποστηρίζεται.", "The archive uses a compression method that is not supported.")
        If o.Contains("CRC Failed") OrElse o.Contains("Data Error") OrElse o.Contains("Headers Error") Then Return T("Το αρχείο είναι χαλασμένο. Δοκίμασε να το ξανακατεβάσεις.", "The archive is damaged. Try to download it again.")
        If o.Contains("Can not open the file as", StringComparison.OrdinalIgnoreCase) OrElse o.Contains("Cannot open the file as", StringComparison.OrdinalIgnoreCase) Then Return T("Δεν είναι συμπιεσμένο αρχείο ή είναι χαλασμένο.", "This is not an archive, or it is damaged.")
        If o.Contains("Access is denied", StringComparison.OrdinalIgnoreCase) OrElse o.Contains("Permission denied", StringComparison.OrdinalIgnoreCase) Then Return T("Τα Windows δεν επιτρέπουν την πρόσβαση εκεί. Διάλεξε άλλον φάκελο.", "Windows doesn't allow access there. Choose another folder.")
        If o.Contains("being used by another process", StringComparison.OrdinalIgnoreCase) Then Return T("Το αρχείο είναι ανοιχτό σε άλλο πρόγραμμα.", "The file is open in another program.")
        If r.Code = 8 OrElse o.Contains("Can't allocate required memory") Then Return T("Δεν φτάνει η μνήμη. Δοκίμασε μικρότερη συμπίεση.", "Not enough memory. Try a lower compression level.")
        Dim line = o.Split(ControlChars.Lf).Select(Function(l) l.Trim()).FirstOrDefault(Function(l) l.StartsWith("ERROR: ", StringComparison.Ordinal) AndAlso l.Length > 7)
        Return If(line Is Nothing, T("Το 7-Zip σταμάτησε με κωδικό ", "7-Zip stopped with code ") & r.Code & ".", line.Substring(7))
    End Function
End Module

''' <summary>This run's own folder for temporary files.</summary>
Public Module Temp
    Private ReadOnly Base As String = Path.Combine(Path.GetTempPath(), "OmniArchiver")
    Private _root As String = ""

    Public ReadOnly Property Root As String
        Get
            If _root = "" Then _root = Path.Combine(Base, Guid.NewGuid().ToString("N").Substring(0, 10))
            Directory.CreateDirectory(_root)
            Return _root
        End Get
    End Property

    Public Function NewFolder() As String
        Return Directory.CreateDirectory(Path.Combine(Root, Guid.NewGuid().ToString("N").Substring(0, 8))).FullName
    End Function

    Public Sub Remove(p As String)
        Try
            If File.Exists(p) Then
                File.SetAttributes(p, FileAttributes.Normal) : File.Delete(p)
            ElseIf Directory.Exists(p) Then
                For Each f In New DirectoryInfo(p).EnumerateFiles("*", New EnumerationOptions With {.RecurseSubdirectories = True, .AttributesToSkip = FileAttributes.ReparsePoint})
                    If (f.Attributes And FileAttributes.ReadOnly) <> 0 Then f.Attributes = FileAttributes.Normal
                Next
                Directory.Delete(p, True)
            End If
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            ' still open somewhere: CleanOld removes it another day
        End Try
    End Sub

    Public Sub Clear()
        If _root <> "" Then Remove(_root)
    End Sub

    Public Sub CleanOld()
        Try
            If Not Directory.Exists(Base) Then Return
            For Each d In Directory.GetDirectories(Base)
                If d <> _root AndAlso Directory.GetLastWriteTimeUtc(d) < Date.UtcNow.AddDays(-3) Then Remove(d)
            Next
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
        End Try
    End Sub
End Module
