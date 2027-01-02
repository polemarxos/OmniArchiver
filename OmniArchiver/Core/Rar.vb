Imports System.IO

''' <summary>A shortcut that the self-extracting file makes: type D = desktop, P = Start menu, T = start of Windows.</summary>
Public Class RarShortcut
    Public Property Kind As String = "D"
    Public Property File As String = ""
    Public Property Folder As String = ""
    Public Property About As String = ""
    Public Property Name As String = ""
    Public Property Icon As String = ""
End Class

''' <summary>What WinRAR lets one choose for an archive and for a self-extracting file.</summary>
Public Class RarOptions
    ' the archive
    Public Property Solid As Boolean
    ''' <summary>Recovery record in percent, 0 = none.</summary>
    Public Property Recovery As Integer
    ''' <summary>"" = as WinRAR thinks best, else like "64m" or "1g".</summary>
    Public Property Dictionary As String = ""
    Public Property SameOnce As Boolean
    Public Property Blake As Boolean
    Public Property Lock As Boolean
    ' where to
    ''' <summary>0 = inside Program Files, 1 = beside the file, 2 = a full path.</summary>
    Public Property Place As Integer = 1
    Public Property Folder As String = ""
    Public Property KeepFolder As Boolean
    ' programs
    Public Property RunAfter As String = ""
    Public Property RunBefore As String = ""
    Public Property Wait As Boolean
    Public Property CodeShift As String = ""
    ' how it runs
    Public Property Temporary As Boolean
    Public Property OnlyThisUser As Boolean
    Public Property Question As String = ""
    Public Property QuestionTitle As String = ""
    ''' <summary>0 = shows everything, 2 = no start window, 1 = nothing at all (the numbers of WinRAR).</summary>
    Public Property Silent As Integer
    ''' <summary>"" = everything, "U" = missing and older files, "F" = only older files.</summary>
    Public Property Update As String = ""
    ''' <summary>0 = ask, 1 = replace, 2 = skip.</summary>
    Public Property Replace As Integer
    ' what it says
    Public Property Title As String = ""
    Public Property Message As String = ""
    Public Property DoneTitle As String = ""
    Public Property DoneMessage As String = ""
    Public Property LicenceTitle As String = ""
    Public Property Licence As String = ""
    ' how it looks
    Public Property Logo As String = ""
    Public Property LargeLogo As String = ""
    Public Property Icon As String = ""
    ' the rest
    Public Property SfxModule As String = "Default.SFX"
    Public Property Delete As String = ""
    Public Property Shortcuts As New List(Of RarShortcut)
    Public Property Admin As Boolean

    ''' <summary>Only WinRAR.exe can put these into the module.</summary>
    Public ReadOnly Property NeedsWinRar As Boolean
        Get
            Return Admin OrElse Logo <> "" OrElse LargeLogo <> "" OrElse Icon <> ""
        End Get
    End Property

    Private Shared Function Lines(text As String) As IEnumerable(Of String)
        Return text.Replace(vbCr, "").Split(ControlChars.Lf).Select(Function(l) l.TrimEnd())
    End Function
    Private Shared Function One(text As String) As String
        Return String.Join(" ", Lines(text)).Trim()
    End Function
    ''' <summary>Several lines between brackets; a "}" at the start of a line would end them too early.</summary>
    Private Shared Iterator Function Block(text As String) As IEnumerable(Of String)
        Yield "{"
        For Each l In Lines(text.Trim()) : Yield If(l.StartsWith("}"c), " " & l, l) : Next
        Yield "}"
    End Function
    Private Shared Function Field(text As String) As String
        Dim t = One(text)
        Return If(t.Contains(","c) OrElse t.Contains(""""c), """" & t.Replace("""", """""") & """", t)
    End Function

    ''' <summary>The commands that the self-extracting file reads from the comment of its archive, "" = none.</summary>
    Public Function Script() As String
        Dim l As New List(Of String), run = Lines(RunAfter).Where(Function(x) x.Trim() <> "").ToList()
        If Folder.Trim() <> "" Then
            l.Add("Path=" & If(Place = 1, ".\", "") & One(Folder).TrimStart(If(Place = 2, ChrW(0), "\"c)))
            If KeepFolder Then l.Add("SavePath")
        End If
        l.AddRange(run.Select(Function(x) "Setup=" & x.Trim()))
        l.AddRange(Lines(RunBefore).Where(Function(x) x.Trim() <> "").Select(Function(x) "Presetup=" & x.Trim()))
        Dim shift As Integer
        If Wait Then l.Add("SetupCode" & If(Integer.TryParse(CodeShift.Trim(), shift), "=" & shift, ""))
        If Temporary Then
            ' the parts stand between commas, so a comma in the question has to look like one without being one
            Dim parts = {If(OnlyThisUser, "@set:user", ""), One(Question).Replace(","c, "‚"c), If(Question.Trim() = "", "", One(QuestionTitle).Replace(","c, "‚"c))}.Where(Function(x) x <> "").ToList()
            l.Add("TempMode" & If(parts.Count = 0, "", "=" & String.Join(",", parts)))
        End If
        If Silent > 0 Then l.Add("Silent=" & Silent)
        If Replace > 0 Then l.Add("Overwrite=" & Replace)
        If Update <> "" Then l.Add("Update=" & Update)
        If Title.Trim() <> "" Then l.Add("Title=" & One(Title))
        If Message.Trim() <> "" Then l.Add("Text") : l.AddRange(Block(Message))
        If DoneMessage.Trim() <> "" Then l.Add("TextDone" & If(DoneTitle.Trim() = "", "", "=" & One(DoneTitle))) : l.AddRange(Block(DoneMessage))
        If Licence.Trim() <> "" Then l.Add("License=" & If(LicenceTitle.Trim() = "", T("Άδεια χρήσης", "License"), One(LicenceTitle))) : l.AddRange(Block(Licence))
        l.AddRange(Lines(Delete).Where(Function(x) x.Trim() <> "").Select(Function(x) "Delete=" & x.Trim()))
        For Each s In Shortcuts.Where(Function(x) x.File.Trim() <> "")
            l.Add(("Shortcut=" & String.Join(",", {s.Kind, Field(s.File), Field(s.Folder), Field(s.About), Field(s.Name), Field(s.Icon)})).TrimEnd(","c))
        Next
        Return If(l.Count = 0, "", ";The comment below contains SFX script commands" & vbCrLf & vbCrLf & String.Join(vbCrLf, l) & vbCrLf)
    End Function

    ''' <summary>What can't work, in words, or "".</summary>
    Public Function Problem() As String
        Dim f = Folder.Trim(), full = f.StartsWith("\"c) OrElse f.StartsWith("%"c) OrElse (f.Length > 1 AndAlso f(1) = ":"c)
        If Place = 2 AndAlso f <> "" AndAlso Not full Then Return T("Γράψε ολόκληρη διαδρομή, π.χ. C:\Παιχνίδια.", "Type a full path, for example C:\Games.")
        If Place <> 2 AndAlso full Then Return T("Για ολόκληρη διαδρομή διάλεξε «Σε δική μου διαδρομή».", "For a full path choose ""In a path of my own"".")
        If Temporary AndAlso RunAfter.Trim() = "" Then Return T("Ο προσωρινός φάκελος σβήνεται στο τέλος, οπότε χρειάζεται και πρόγραμμα να τρέξει μετά την αποσυμπίεση.", "The temporary folder is deleted at the end, so it also needs a program to run after extracting.")
        Dim n As Integer
        If Wait AndAlso CodeShift.Trim() <> "" AndAlso Not Integer.TryParse(CodeShift.Trim(), n) Then Return T("Η προσαρμογή κωδικού εξόδου θέλει αριθμό.", "The exit code adjustment has to be a number.")
        For Each p In {Logo, LargeLogo, Icon}
            If p <> "" AndAlso Not File.Exists(p) Then Return T("Δεν υπάρχει πια: ", "It no longer exists: ") & p
        Next
        If LargeLogo <> "" AndAlso Logo = "" Then Return T("Το μεγάλο λογότυπο θέλει και το κανονικό.", "The large logo also needs the normal one.")
        If Shortcuts.Any(Function(s) s.File.Trim() = "") Then Return T("Κάποια συντόμευση δεν λέει ποιο αρχείο ανοίγει.", "A shortcut doesn't say which file it opens.")
        Return ""
    End Function

    Public Function Copy() As RarOptions
        Return Text.Json.JsonSerializer.Deserialize(Of RarOptions)(Text.Json.JsonSerializer.Serialize(Me))
    End Function
End Class

''' <summary>
''' Rar.exe is not free and may not come with this program. The user brings a copy of their own, once: from WinRAR's
''' official setup file, or from a folder that has it. An installed WinRAR works too.
''' </summary>
Public NotInheritable Class RarTool
    Public Const Page As String = "https://www.rarlab.com/download.htm"
    Private Shared ReadOnly Wanted As String() = {"Rar.exe", "WinRAR.exe", "Default.SFX", "Default32.SFX", "WinCon.SFX", "WinCon32.SFX", "RarFiles.lst", "License.txt", "Order.htm"}
    ''' <summary>Tests put another folder here.</summary>
    Public Shared Property Home As String = ""
    Public Shared Property Installed As Boolean = True

    Private Shared Function Places() As List(Of String)
        If Home <> "" Then Return New List(Of String) From {Home}
        Dim l As New List(Of String)
        If Toolbox.Root <> "" Then l.Add(Path.Combine(Toolbox.Root, "rar"))
        l.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmniArchiver", "rar"))
        Return l
    End Function

    ''' <summary>The folder for the user's copy: inside the program, or if Windows doesn't let us write there, in the user's own data.</summary>
    Public Shared Function Folder() As String
        For Each p In Places()
            Try
                Directory.CreateDirectory(p)
                Dim probe = Path.Combine(p, "~" & Guid.NewGuid().ToString("N"))
                File.WriteAllText(probe, "") : File.Delete(probe)
                Return p
            Catch ex As Exception When TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is IOException
            End Try
        Next
        Throw New UserException(T("Δεν μπορώ να γράψω στον φάκελο του προγράμματος.", "The program's folder can't be written to."))
    End Function

    ''' <summary>Looks again each time, so a file that was just put there counts at once.</summary>
    Public Shared Function Find() As String
        For Each p In Places()
            If File.Exists(Path.Combine(p, "Rar.exe")) Then Return Path.Combine(p, "Rar.exe")
        Next
        If Installed Then
            For Each v In {"ProgramW6432", "ProgramFiles", "ProgramFiles(x86)"}
                Dim p = Environment.GetEnvironmentVariable(v)
                If p <> "" AndAlso File.Exists(Path.Combine(p, "WinRAR", "Rar.exe")) Then Return Path.Combine(p, "WinRAR", "Rar.exe")
            Next
        End If
        Return ""
    End Function
    Public Shared Function Ready() As Boolean
        Return Find() <> ""
    End Function
    ''' <summary>One of the files that stand beside Rar.exe, "" = not there.</summary>
    Public Shared Function Beside(name As String) As String
        Dim f = Find(), p = If(f = "", "", Path.Combine(Path.GetDirectoryName(f), name))
        Return If(p <> "" AndAlso File.Exists(p), p, "")
    End Function
    Public Shared Function CanMakeExe() As Boolean
        Return Beside("Default.SFX") <> ""
    End Function
    Public Shared Function IsInstalled() As Boolean
        Dim f = Find()
        Return f <> "" AndAlso Not Places().Any(Function(p) f.StartsWith(p, StringComparison.OrdinalIgnoreCase))
    End Function
    Public Shared Function Version() As String
        Dim f = Find()
        If f = "" Then Return ""
        Dim v = FileVersionInfo.GetVersionInfo(f)
        Return v.FileMajorPart & "." & v.FileMinorPart.ToString("00")
    End Function

    Private Shared Function FromRoshal(file As String) As Boolean
        Dim v = FileVersionInfo.GetVersionInfo(file)
        Return (v.CompanyName & v.LegalCopyright).Contains("Roshal", StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>Takes WinRAR's setup file, or a Rar.exe with what stands beside it, and puts a copy into the folder.</summary>
    Public Shared Sub Add(w As Work, file1 As String)
        Dim from = Path.GetDirectoryName(file1), temp1 = ""
        Dim wrong = T("Αυτό δεν είναι το αρχείο εγκατάστασης του WinRAR ούτε το Rar.exe. Διάλεξε το αρχείο που κατέβασες από τη σελίδα του, π.χ. winrar-x64-730el.exe.", "This is neither WinRAR's setup file nor Rar.exe. Choose the file you downloaded from its page, for example winrar-x64-730.exe.")
        If Not Path.GetExtension(file1).Equals(".exe", StringComparison.OrdinalIgnoreCase) OrElse Not FromRoshal(file1) Then Throw New UserException(wrong)
        Try
            If Not File.Exists(Path.Combine(from, "Rar.exe")) OrElse Not {"rar.exe", "winrar.exe"}.Contains(Path.GetFileName(file1).ToLowerInvariant()) Then
                temp1 = Temp.NewFolder() : from = temp1
                Dim r = Seven.Run(w, {"x", "-y", "-o" & temp1, "--", file1}.Concat(Wanted))
                If Not File.Exists(Path.Combine(temp1, "Rar.exe")) Then Throw New UserException(wrong & If(r.Code > 1, vbCrLf & Seven.Explain(r), ""))
            End If
            Dim rar = Path.Combine(from, "Rar.exe"), v = FileVersionInfo.GetVersionInfo(rar)
            If Not FromRoshal(rar) Then Throw New UserException(wrong)
            If v.FileMajorPart < 5 Then Throw New UserException(T("Αυτό το RAR είναι πολύ παλιό. Χρειάζεται έκδοση 5 ή νεότερη.", "This RAR is too old. Version 5 or newer is needed."))
            Dim dest = Folder()
            If Path.GetFullPath(from).TrimEnd("\"c).Equals(Path.GetFullPath(dest).TrimEnd("\"c), StringComparison.OrdinalIgnoreCase) Then Return
            ' the user's licence, if there is one; Rar.exe last, because it makes the rest count
            For Each n In Wanted.Skip(1).Append("rarreg.key").Append("Rar.exe")
                If File.Exists(Path.Combine(from, n)) Then File.Copy(Path.Combine(from, n), Path.Combine(dest, n), True)
            Next
        Finally
            If temp1 <> "" Then Temp.Remove(temp1)
        End Try
    End Sub

    Public Shared Sub Remove()
        For Each p In Places() : Temp.Remove(p) : Next
    End Sub

    ''' <summary>Rar.exe's switches for an archive, without names.</summary>
    Public Shared Function Switches(q As PackRequest) As List(Of String)
        Dim o = If(q.Rar, New RarOptions()), a As New List(Of String) From {"-m" & {0, 1, 3, 4, 5}(q.Level)}
        If o.Solid Then a.Add("-s")
        If o.Recovery > 0 Then a.Add("-rr" & o.Recovery & "p")
        If o.Dictionary <> "" Then a.Add("-md" & o.Dictionary)
        If o.SameOnce Then a.Add("-oi")
        If o.Blake Then a.Add("-htb")
        If o.Lock Then a.Add("-k")
        If q.VolumeBytes > 0 Then a.Add("-v" & q.VolumeBytes & "b")
        Return a
    End Function

    Public Shared Function Create(w As Work, q As PackRequest, sources As IEnumerable(Of String), list As String, target As String, mark As String) As ToolRun
        Dim exe = Find(), o = If(q.Rar, New RarOptions()), dir = ""
        If exe = "" Then Throw New UserException(T("Λείπει το Rar.exe. Βάλ' το από Ρυθμίσεις > RAR.", "Rar.exe is missing. Add it in Settings > RAR."))
        ' Rar.exe reads the list and the comment in UTF-16; -cfg- leaves WinRAR's own settings out
        File.WriteAllLines(list, sources, Text.Encoding.Unicode)
        Dim a As New List(Of String) From {"a", "-cfg-", "-ep1", "-r", "-y", "-sculc", "-idcd", "-x*\" & mark & "*"}
        a.AddRange(Switches(q))
        If q.Password <> "" Then a.Add(If(q.HideNames, "-hp", "-p") & q.Password)
        Try
            If q.FormatId = "rarsfx" Then
                Dim wrong = o.Problem()
                If wrong <> "" Then Throw New UserException(wrong)
                Dim m = Beside(o.SfxModule)
                If m = "" Then Throw New UserException(T("Λείπει το ", "Missing: ") & o.SfxModule & T(" δίπλα στο Rar.exe. Δώσε στο πρόγραμμα ολόκληρο το αρχείο εγκατάστασης του WinRAR, από Ρυθμίσεις > RAR.", ", beside Rar.exe. Give the program WinRAR's whole setup file, in Settings > RAR."))
                dir = Temp.NewFolder()
                If o.NeedsWinRar Then m = Dress(w, o, exe, m, dir)
                a.Add("-sfx" & m)
                Dim script = o.Script(), note = Path.Combine(dir, "comment.txt")
                If script <> "" Then File.WriteAllText(note, script, Text.Encoding.Unicode) : a.Add("-z" & note)
            End If
            Dim r = Seven.Launch(w, exe, a.Concat({"--", target, "@" & list}), "")
            If r.Code = 10 Then r.Code = 1
            Return r
        Finally
            If dir <> "" Then Temp.Remove(dir)
        End Try
    End Function

    ''' <summary>
    ''' Icon, logo and administrator rights: only WinRAR.exe can set them. It gets a tiny archive to turn into a program,
    ''' and what stands before the archive in it is the module with everything in place, also good for archives in pieces.
    ''' </summary>
    Private Shared Function Dress(w As Work, o As RarOptions, rar As String, sfx As String, dir As String) As String
        Dim win = Beside("WinRAR.exe")
        If win = "" Then Throw New UserException(T("Για εικονίδιο, λογότυπο και δικαιώματα διαχειριστή χρειάζεται και το WinRAR.exe. Δώσε στο πρόγραμμα ολόκληρο το αρχείο εγκατάστασης του WinRAR, από Ρυθμίσεις > RAR.", "Icon, logo and administrator rights also need WinRAR.exe. Give the program WinRAR's whole setup file, in Settings > RAR."))
        Dim seed = Path.Combine(dir, "seed.txt"), small = Path.Combine(dir, "seed.rar"), made = Path.Combine(dir, "seed.exe"), quiet As New Work()
        File.WriteAllText(seed, "seed")
        Seven.Launch(quiet, rar, {"a", "-cfg-", "-ep1", "-idq", "--", small, seed}, "")
        Dim a As New List(Of String) From {"s", "-cfg-", "-ibck", "-inul", "-sfx" & sfx}
        If o.Icon <> "" Then a.Add("-iicon" & o.Icon)
        If o.Logo <> "" Then a.Add("-iimg" & o.Logo)
        If o.LargeLogo <> "" Then a.Add("-iimg" & o.LargeLogo)
        If o.Admin Then a.Add("-iadm")
        Dim r = Seven.Launch(quiet, win, a.Concat({"--", small}), "", windowIsError:=True)
        w.Token.ThrowIfCancellationRequested()
        Dim failed = T("Το WinRAR δεν έβαλε το εικονίδιο ή το λογότυπο. Το εικονίδιο πρέπει να είναι .ico και το λογότυπο .png.", "WinRAR didn't put in the icon or the logo. The icon has to be .ico and the logo .png.")
        If r.Code <> 0 OrElse Not File.Exists(made) Then Throw New UserException(failed)
        Dim bytes = File.ReadAllBytes(made), at = bytes.AsSpan().LastIndexOf(New Byte() {&H52, &H61, &H72, &H21, &H1A, 7, 1, 0})
        If at <= 0 Then Throw New UserException(failed)
        Dim own = Path.Combine(dir, "own.sfx")
        File.WriteAllBytes(own, bytes.AsSpan(0, at).ToArray())
        Return own
    End Function

    Public Shared Function Test(w As Work, file As String, password As String) As ToolRun
        Return Seven.Launch(w, Find(), {"t", "-cfg-", "-y", "-idcd", If(password = "", "-p-", "-p" & password), "--", file}, "")
    End Function
End Class
