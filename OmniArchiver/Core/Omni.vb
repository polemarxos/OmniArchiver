Imports System.Diagnostics
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Threading

''' <summary>OmniArchiver's own format, .omni. The engine (tools\omni\engine.dll) is called through OmniEngine.</summary>
Public Module Omni
    Public Const Ending As String = ".omni"
    Private _ready As Boolean
    ''' <summary>For files added to an archive that doesn't say how it was made (engine 0.4.0).</summary>
    Public Property AddLevel As Integer = 1
    Public Property AddSolid As Integer = 1
    Public Property Threads As Integer

    Public Function LevelNames() As String()
        Return {T("Χωρίς συμπίεση", "No compression"), T("Γρήγορη", "Fast"), T("Κανονική", "Normal"), T("Μέγιστη", "Highest")}
    End Function
    Public Function Warning() As String
        Return T("Δοκιμαστικό: η μορφή μπορεί ακόμη να αλλάξει. Μην κρατάς μόνο σε .omni αρχεία που χρειάζεσαι.", "Experimental: the format may still change. Don't keep files you need only in .omni.")
    End Function
    Public Function LevelNote(level As Integer) As String
        If level = 0 Then Return T("Μόνο τα βάζει μαζί σε ένα αρχείο.", "Only puts them together in one file.")
        If level = 1 Then Return T("Η αποσυμπίεση είναι πολύ πιο γρήγορη από τη συμπίεση, εκτός από τις φωτογραφίες JPG.", "Extracting is much faster than compressing, except for JPG photos.")
        Return T("Και η αποσυμπίεση θα θέλει περίπου όσο χρόνο η συμπίεση.", "Extracting will take about as long as compressing.")
    End Function

    Private Sub Ready()
        If Not Toolbox.Has("omni") Then Throw New UserException(T("Λείπει από τον φάκελο tools το πρόγραμμα ", "This program is missing from the tools folder: ") & "engine.dll" & T(". Κάνε ξανά εγκατάσταση.", ". Please install again."))
        If _ready Then Return
        NativeLibrary.SetDllImportResolver(GetType(OmniEngine).Assembly, Function(name, asm, path1) If(name = "engine", NativeLibrary.Load(Toolbox.Tool("omni")), IntPtr.Zero))
        _ready = True
    End Sub

    ''' <summary>The engine's short codes in plain words.</summary>
    Public Function Explain(code As String) As String
        Select Case code
            Case "password" : Return T("Λάθος κωδικός.", "Wrong password.")
            Case "damaged" : Return T("Το αρχείο είναι χαλασμένο. Αν φτιάχτηκε με recovery record, δοκίμασε Εργαλεία → «Επισκευή .omni».", "The archive is damaged. If it was made with a recovery record, try Tools → ""Repair .omni"".")
            Case "notours" : Return T("Δεν είναι αρχείο .omni.", "This is not an .omni archive.")
            Case "newer" : Return T("Φτιάχτηκε με νεότερη έκδοση του OmniArchiver. Κάνε πρώτα ενημέρωση.", "It was made with a newer OmniArchiver. Update the program first.")
            Case "old" : Return T("Φτιάχτηκε με παλιά δοκιμαστική μορφή .omni, που δεν ανοίγει πια.", "It was made with an old experimental .omni format that can't be opened any more.")
            Case "open" : Return T("Το αρχείο δεν διαβάζεται. Ίσως είναι ανοιχτό σε άλλο πρόγραμμα.", "The file can't be read. Maybe it is open in another program.")
            Case "memory" : Return T("Δεν φτάνει η μνήμη. Κλείσε άλλα προγράμματα ή διάλεξε λιγότερους πυρήνες ή μικρότερη συμπίεση.", "Not enough memory. Close other programs, or choose fewer cores or a lower compression.")
            Case "write" : Return T("Το γράψιμο σταμάτησε. Μάλλον γέμισε ο δίσκος.", "Writing stopped. The disk is probably full.")
            Case "create" : Return T("Δεν γίνεται να γραφτεί αρχείο εκεί. Διάλεξε άλλον φάκελο.", "A file can't be written there. Choose another folder.")
            Case "replace" : Return T("Το παλιό αρχείο δεν αντικαταστάθηκε. Ίσως είναι ανοιχτό σε άλλο πρόγραμμα. Δεν άλλαξε τίποτα.", "The old file could not be replaced. Maybe it is open in another program. Nothing was changed.")
            Case "norecord" : Return T("Δεν έχει recovery record, οπότε δεν επισκευάζεται. Το recovery record μπαίνει όταν φτιάχνεται το αρχείο.", "It has no recovery record, so it can't be repaired. The record is added when the archive is made.")
            Case "toomuch" : Return T("Η ζημιά είναι μεγαλύτερη από όσο διορθώνει το recovery record.", "The damage is more than the recovery record can repair.")
            Case "notfound" : Return T("Δεν βρέθηκε πια μέσα στο αρχείο.", "It is no longer in the archive.")
            Case "name" : Return T("Αυτό το όνομα δεν γίνεται.", "This name is not possible.")
            Case "exists" : Return T("Υπάρχει ήδη αρχείο με αυτό το όνομα.", "There is already a file with this name.")
        End Select
        Return T("Η μηχανή .omni σταμάτησε: ", "The .omni engine stopped: ") & code
    End Function

    ''' <summary>One call of the engine with progress, pause and cancel.</summary>
    Private Function Run(Of R)(w As Work, body As Func(Of OmniEngine.Job, R)) As R
        Ready()
        w.Breathe()
        Dim j As New OmniEngine.Job(), stage = w.Stage, gate As New Object(), gentle = False, ended As New ManualResetEvent(False)
        Dim gently = Sub(on1 As Boolean)
                         If on1 = gentle OrElse Not OperatingSystem.IsWindows() Then Return
                         gentle = on1
                         Using p = Process.GetCurrentProcess() : p.PriorityClass = If(on1, ProcessPriorityClass.BelowNormal, ProcessPriorityClass.Normal) : End Using
                     End Sub
        Dim look = Sub()
                       If Not Monitor.TryEnter(gate) Then Return
                       Try
                           gently(w.LowPriority)
                           If w.Paused <> j.Paused Then
                               If w.Paused Then j.Pause() Else j.Resume()
                           End If
                           Dim p = j.Progress()
                           If p.Current <> "" Then w.FileName = p.Current.Replace("/"c, "\"c)
                           Select Case j.Phase()
                               Case OmniEngine.Phase.RecoveryRecord : w.Stage = T("Γράφεται το recovery record", "Writing the recovery record")
                               Case OmniEngine.Phase.Packing, OmniEngine.Phase.ArchivedBlocks, OmniEngine.Phase.Repairing : w.Stage = stage
                           End Select
                           w.PartLeft = j.RemainingSeconds() : w.Report(Math.Min(99.9, p.Percent))
                       Catch ex As ComponentModel.Win32Exception
                           ' Windows didn't let the priority be changed: it goes on as it was
                       Finally
                           Monitor.Exit(gate)
                       End Try
                   End Sub
        Dim watch As New Timer(Sub() look(), Nothing, 150, 150)
        Try
            Using w.Token.Register(Sub() j.RequestStop()) : Return body(j) : End Using
        Catch ex As OmniEngine.EngineException
            If ex.Code = "stopped" OrElse w.Token.IsCancellationRequested Then Throw New OperationCanceledException()
            If ex.Code = "password" Then Throw New WrongPasswordException()
            Throw New UserException(Explain(ex.Code))
        Finally
            watch.Dispose(ended) : ended.WaitOne() : ended.Dispose() : w.PartLeft = -1
            gently(False)
            w.Stage = stage
        End Try
    End Function

    Friend Function Open(file As String, password As String) As OmniEngine.Archive
        Ready()
        Try
            Return New OmniEngine.Archive(file, password)
        Catch ex As OmniEngine.EngineException
            If ex.Code = "password" Then Throw New WrongPasswordException()
            Throw New UserException(Explain(ex.Code))
        End Try
    End Function

    Friend Function Extract(w As Work, a As OmniEngine.Archive, dest As String, which As IEnumerable(Of OmniEngine.Entry)) As List(Of String)
        Return Run(w, Function(j) a.Extract(dest, j, which, threads:=Threads))
    End Function

    ' ------------------------------------------------------------ making and changing

    ''' <summary>
    ''' Every file and folder with its name inside. Links to folders are left out, because they can go round in circles.
    ''' Folders that can't be read go to "missed"; the engine itself says which files it could not read.
    ''' </summary>
    Private Function Collect(w As Work, sources As IEnumerable(Of String), prefix As String, leaveOut As String, missed As List(Of String)) As List(Of (Disk As String, Name As String))
        Dim all As New List(Of (Disk As String, Name As String))
        Dim take As Action(Of String, String) = Nothing, stage = w.Stage
        w.Stage = T("Βρίσκω τα αρχεία", "Finding the files")
        take = Sub(p, name)
                   w.Breathe()
                   If leaveOut <> "" AndAlso Path.GetFileName(p).StartsWith(leaveOut, StringComparison.Ordinal) Then Return
                   Try
                       If Directory.Exists(p) Then
                           If New DirectoryInfo(p).LinkTarget IsNot Nothing Then missed.Add(p) : Return
                           Dim inside = Directory.GetFileSystemEntries(p)
                           all.Add((p, name)) : w.FileName = all.Count.ToString("N0", Fmt.Culture()) & If(all.Count = 1, T(" αρχείο", " file"), T(" αρχεία", " files"))
                           For Each e In inside : take(e, name & "/" & Path.GetFileName(e)) : Next
                       Else
                           all.Add((p, name))
                       End If
                   Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                       missed.Add(p)
                   End Try
               End Sub
        For Each s In sources
            Dim p = s.TrimEnd("\"c, "/"c)
            take(p, prefix & Path.GetFileName(p))
        Next
        w.Stage = stage
        Return all
    End Function

    ''' <summary>A new archive. Code 1 = some files could not be read, each in a line that starts with WARNING.</summary>
    Friend Function Create(w As Work, q As PackRequest, sources As IReadOnlyList(Of String), target As String, leaveOut As String) As ToolRun
        Dim missed As New List(Of String), files = Collect(w, sources, "", leaveOut, missed)
        If files.Count = 0 Then Throw New UserException(T("Κανένα αρχείο δεν διαβάζεται.", "None of the files can be read."))
        Dim o = OmniEngine.Defaults()
        o.Level = CType(Math.Max(0, Math.Min(3, q.Level)), OmniEngine.Level) : o.Solid = CType(q.Solid, OmniEngine.Solid) : o.Recovery = q.Recovery : o.Threads = q.Threads : o.Password = q.Password
        missed.AddRange(Run(w, Function(j) OmniEngine.Pack(target, files, o, j)))
        If missed.Count > 0 AndAlso missed.Count >= files.Where(Function(f) Not Directory.Exists(f.Disk)).Count() Then Throw New UserException(T("Κανένα αρχείο δεν διαβάζεται. Ίσως είναι ανοιχτά σε άλλο πρόγραμμα.", "None of the files can be read. Maybe they are open in another program."))
        Return New ToolRun With {.Code = If(missed.Count = 0, 0, 1), .Output = String.Join(vbLf, missed.Select(Function(m) "WARNING: " & m))}
    End Function

    ''' <summary>The level, solid and recovery record that the archive has already.</summary>
    Private Function OwnOptions(a As OmniEngine.Archive, file As String, password As String) As OmniEngine.Options
        Dim o = OmniEngine.Defaults()
        o.Level = CType(AddLevel, OmniEngine.Level) : o.Solid = CType(AddSolid, OmniEngine.Solid) : o.Threads = Threads : o.Password = password
        RoomFor(file)
        Return a.OwnOptions(o)
    End Function
    ''' <summary>Every change writes the archive anew, and then it takes the old one's place.</summary>
    Private Sub RoomFor(file As String)
        Archive.NeedSpace(Path.GetDirectoryName(file), New FileInfo(file).Length)
    End Sub

    ''' <summary>"folder" is where they go inside, "" = the top. Files of the same name are replaced.</summary>
    Friend Sub Add(w As Work, file As String, password As String, info As ArcInfo, sources As IEnumerable(Of String), folder As String)
        Dim missed As New List(Of String), files = Collect(w, sources, If(folder = "", "", folder.Replace("\"c, "/"c) & "/"), "", missed)
        Dim there = info.Items.GroupBy(Function(i) i.Path, StringComparer.OrdinalIgnoreCase).ToDictionary(Function(g) g.Key, Function(g) g.First().IsDir, StringComparer.OrdinalIgnoreCase)
        For Each f In files
            Dim isDir As Boolean
            If there.TryGetValue(f.Name.Replace("/"c, "\"c), isDir) AndAlso isDir <> Directory.Exists(f.Disk) Then Throw New UserException(T("Μέσα υπάρχει ήδη φάκελος ή αρχείο με αυτό το όνομα: ", "There is already a folder or a file with this name inside: ") & f.Name)
        Next
        If files.Count > 0 Then
            Dim o As OmniEngine.Options
            Using a = Open(file, password) : o = OwnOptions(a, file, password) : End Using
            missed.AddRange(Run(w, Function(j) OmniEngine.Pack(file, files, o, j)))
        End If
        If missed.Count > 0 Then w.Warnings.Add(T("Δεν διαβάστηκαν και δεν μπήκαν: ", "These could not be read and were not added: ") & String.Join(", ", missed.Take(4).Select(Function(m) Path.GetFileName(m))) & If(missed.Count > 4, "…", ""))
    End Sub

    Friend Sub Delete(w As Work, file As String, password As String, items As IReadOnlyList(Of String))
        Using a = Open(file, password)
            Dim o = OwnOptions(a, file, password)
            Dim gone = a.Entries.Where(Function(e) items.Any(Function(p) Archive.IsUnder(e.Name.Replace("/"c, "\"c), p))).ToList()
            Run(w, Function(j)
                       a.Delete(gone, o, j)
                       Return 0
                   End Function)
        End Using
    End Sub

    ''' <summary>Full paths inside the archive. A folder takes its contents along, nothing is packed again.</summary>
    Friend Sub Rename(w As Work, file As String, password As String, item As String, target As String)
        RoomFor(file)
        Using a = Open(file, password)
            Run(w, Function(j)
                       a.Rename(item.Replace("\"c, "/"c), target.Replace("\"c, "/"c), j)
                       Return 0
                   End Function)
        End Using
    End Sub
    Friend Sub SetComment(w As Work, file As String, password As String, text As String)
        RoomFor(file)
        Using a = Open(file, password)
            Run(w, Function(j)
                       a.SetComment(text.Replace(vbCrLf, vbLf).Trim(), j)
                       Return 0
                   End Function)
        End Using
    End Sub

    ''' <summary>A repaired copy next to the damaged file. Made = "" when nothing was wrong.</summary>
    Public Function Repair(w As Work, file As String) As (Made As String, Sectors As Long)
        w.Stage = T("Επισκευή", "Repairing") : w.FileName = Path.GetFileName(file) : w.Report(-1)
        Dim dir = Path.GetDirectoryName(Path.GetFullPath(file)), target = Formats.Free(dir, Path.GetFileNameWithoutExtension(file) & T(" (επισκευή)", " (repaired)"), Ending)
        Archive.NeedSpace(dir, New FileInfo(file).Length)
        Dim n = Run(w, Function(j) OmniEngine.Repair(file, target, j))
        If n > 0 Then Return (target, n)
        ' nothing replaced in the data: was the end of the file all right too?
        Try
            Using Open(file, "") : End Using
        Catch ex As WrongPasswordException
        Catch ex As UserException
            Return (target, 0)
        End Try
        Temp.Remove(target)
        Return ("", 0)
    End Function
End Module

Public Class OmniOutsider
    Inherits Outsider
    Public Overrides ReadOnly Property Kind As String = "OMNI"

    Public Overrides Function List(w As Work, file As String, password As String) As ArcInfo
        Using a = Omni.Open(file, password)
            Dim info As New ArcInfo With {.Type = "OMNI", .Recovery = a.Recovery, .Comment = a.Comment.Replace(vbCrLf, vbLf).Replace(vbLf, vbCrLf), .Solid = a.Solid.GetValueOrDefault() <> OmniEngine.Solid.No}
            If a.Level.HasValue Then info.Level = Omni.LevelNames()(a.Level.Value)
            info.Items = a.Entries.Select(Function(e) New ArcItem With {.Path = e.Name.Replace("/"c, "\"c), .IsDir = e.IsFolder, .Size = e.Size, .Packed = e.Packed, .Modified = e.Modified.GetValueOrDefault(), .Encrypted = a.Encrypted AndAlso Not e.IsFolder}).ToList()
            Return info
        End Using
    End Function

    Public Overrides Sub Extract(w As Work, file As String, password As String, dest As String, items As IReadOnlyList(Of String), info As ArcInfo)
        Directory.CreateDirectory(dest)
        Using a = Omni.Open(file, password)
            Dim some As List(Of OmniEngine.Entry) = Nothing
            If items IsNot Nothing Then
                Dim pick = Chosen(items, info).Select(Function(i) i.Path).ToHashSet(StringComparer.Ordinal)
                some = a.Entries.Where(Function(e) pick.Contains(e.Name.Replace("/"c, "\"c))).ToList()
            End If
            Bad(Omni.Extract(w, a, dest, some))
        End Using
    End Sub
    Public Overrides Sub Test(w As Work, file As String, password As String, info As ArcInfo)
        Using a = Omni.Open(file, password) : Bad(Omni.Extract(w, a, "", Nothing)) : End Using
    End Sub
    Public Overrides Function Fits(w As Work, file As String, password As String, probe As ArcItem, info As ArcInfo) As Boolean
        Try
            Using Omni.Open(file, password) : Return True : End Using
        Catch ex As WrongPasswordException
            Return False
        End Try
    End Function

    Private Shared Sub Bad(names As List(Of String))
        If names.Count = 0 Then Return
        Throw New UserException(Omni.Explain("damaged") & vbCrLf & T("Με πρόβλημα: ", "With a problem: ") & String.Join(", ", names.Take(4)) & If(names.Count > 4, T(" και άλλα ", " and ") & (names.Count - 4) & T("", " more"), "") & "." & vbCrLf & T("Τα υπόλοιπα αρχεία είναι εντάξει.", "The other files are fine."))
    End Sub
End Class
