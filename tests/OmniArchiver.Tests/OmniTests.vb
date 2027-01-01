Imports System.IO
Imports Xunit

''' <summary>.omni with the real engine. Without it (TOOLS_ROOT\omni\engine.dll) they do nothing.</summary>
Public Class OmniTests
    Implements IDisposable
    Private ReadOnly _dir As String = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "zn-omni-" & Guid.NewGuid().ToString("N").Substring(0, 8))).FullName
    Private ReadOnly _on As Boolean

    Public Sub New()
        Lang.Greek = False
        Seven.Exe = Environment.GetEnvironmentVariable("SEVEN_EXE")
        Toolbox.Root = If(Environment.GetEnvironmentVariable("TOOLS_ROOT"), "")
        _on = Toolbox.Has("omni")
        If Environment.GetEnvironmentVariable("CI") <> "" AndAlso Not _on Then Throw New InvalidOperationException("engine.dll is missing")
        Dim noise(700000) As Byte
        Call New Random(5).NextBytes(noise)
        Put("έγγραφα/Συνταγές/βασιλόπιτα.txt", Text.Encoding.UTF8.GetBytes("αλεύρι, βούτυρο" & vbLf))
        Put("έγγραφα/readme.txt", Text.Encoding.UTF8.GetBytes("outer"))
        Put("έγγραφα/sub/readme.txt", Text.Encoding.UTF8.GetBytes("inner"))
        Put("έγγραφα/numbers.csv", Text.Encoding.UTF8.GetBytes(String.Join(vbLf, Enumerable.Range(1, 60000).Select(Function(n) n & ";" & n * 7))))
        Put("έγγραφα/noise.bin", noise) : Put("έγγραφα/again.bin", noise) : Put("έγγραφα/nothing", Array.Empty(Of Byte)()) : Put("έγγραφα/日本 & 'x' %1.txt", {1, 2, 3})
        Directory.CreateDirectory(P("έγγραφα/άδειος/κι άλλος"))
        File.SetLastWriteTime(P("έγγραφα/readme.txt"), New Date(2019, 5, 4, 3, 2, 2))
        Put("single.txt", Text.Encoding.UTF8.GetBytes("one"))
    End Sub
    Public Sub Dispose() Implements IDisposable.Dispose
        Temp.Remove(_dir)
    End Sub
    Private Function P(rel As String) As String
        Return Path.Combine(_dir, rel.Replace("/"c, Path.DirectorySeparatorChar))
    End Function
    Private Sub Put(rel As String, data As Byte())
        Directory.CreateDirectory(Path.GetDirectoryName(P(rel))) : File.WriteAllBytes(P(rel), data)
    End Sub
    Private Function Pack(Optional change As Action(Of PackRequest) = Nothing, Optional name As String = "έξοδος") As String
        Dim q As New PackRequest With {.FormatId = "omni", .Level = 1, .Sources = New List(Of String) From {P("έγγραφα"), P("single.txt")}, .Target = P(name & ".omni")}
        change?.Invoke(q)
        Return Packer.Create(New Work(), q)(0)
    End Function

    ''' <summary>Every byte of every file, the empty folders and the dates.</summary>
    Private Shared Sub Same(a As String, b As String)
        Dim names = Function(d As String) Directory.GetFileSystemEntries(d, "*", SearchOption.AllDirectories).Select(Function(f) Path.GetRelativePath(d, f)).Order(StringComparer.Ordinal).ToList()
        Assert.Equal(names(a), names(b))
        For Each n In names(a).Where(Function(x) File.Exists(Path.Combine(a, x)))
            Assert.True(File.ReadAllBytes(Path.Combine(a, n)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(b, n))), n)
            Assert.True(Math.Abs((File.GetLastWriteTimeUtc(Path.Combine(a, n)) - File.GetLastWriteTimeUtc(Path.Combine(b, n))).TotalSeconds) < 2, n)
        Next
    End Sub
    Private Shared Sub NoLeftovers(d As String)
        Assert.Empty(Directory.GetFileSystemEntries(d, "*~omni*", SearchOption.AllDirectories)) : Assert.Empty(Directory.GetFiles(d, "*.part", SearchOption.AllDirectories))
    End Sub
    Private Shared Sub Spoil(f As String, at As Long, count As Integer)
        Using s = File.Open(f, FileMode.Open)
            Dim b(count - 1) As Byte
            s.Seek(at, SeekOrigin.Begin) : s.ReadExactly(b)
            For i = 0 To count - 1 : b(i) = CByte(b(i) Xor 255) : Next
            s.Seek(at, SeekOrigin.Begin) : s.Write(b, 0, count)
        End Using
    End Sub

    <Theory, InlineData(0, 1, 0, 0), InlineData(1, 1, 0, 0), InlineData(2, 1, 0, 0), InlineData(3, 1, 0, 0), InlineData(1, 0, 3, 1), InlineData(1, 2, 0, 2)>
    Public Sub Omni_gives_the_same_files_back(level As Integer, solid As Integer, recovery As Integer, threads As Integer)
        If Not _on Then Return
        Dim made = Pack(Sub(q)
                            q.Level = level : q.Solid = solid : q.Recovery = recovery : q.Threads = threads : q.Test = True
                        End Sub), w As New Work(), a = Archive.Open(w, made)
        Assert.Equal("OMNI", a.Info.Type) : Assert.Equal(9, a.Info.FileCount) : Assert.Equal(recovery, a.Info.Recovery) : Assert.Equal("", a.LockedWhy) : Assert.Equal(Omni.LevelNames()(level), a.Info.Level) : Assert.Equal(solid > 0, a.Info.Solid)
        Assert.Contains(a.Info.Items, Function(i) i.IsDir AndAlso i.Path = "έγγραφα\άδειος\κι άλλος")
        a.Extract(w, P("x"), ExtractPlace.Here, Overwrite.Ask)
        Same(P("έγγραφα"), P("x/έγγραφα")) : Assert.Equal("one", File.ReadAllText(P("x/single.txt")))
        a.Test(w)
        a.ExtractItems(w, {"έγγραφα\Συνταγές", "έγγραφα\numbers.csv"}, "έγγραφα", P("y"), Overwrite.Ask)
        Same(P("έγγραφα/Συνταγές"), P("y/Συνταγές")) : Assert.Equal(2, Directory.GetFileSystemEntries(P("y")).Length)
        Assert.Equal(File.ReadAllBytes(P("έγγραφα/numbers.csv")), File.ReadAllBytes(P("y/numbers.csv")))
        Assert.Empty(w.Warnings)
        NoLeftovers(_dir)
    End Sub

    <Theory, InlineData(""), InlineData("κωδικός ""1"" ñ")>
    Public Sub Omni_changes(password As String)
        If Not _on Then Return
        Dim made = Pack(Sub(q)
                            q.Recovery = 5 : q.Password = password
                        End Sub), w As New Work() With {.KnownPasswords = Function() {password}}, a = Archive.Open(w, made)
        Dim has = Function(n As String) a.Info.Items.Any(Function(i) i.Path = n)
        Put("νέα/α.txt", {65}) : Put("νέα/βαθιά/β.txt", {66}) : Put("other/readme.txt", {67, 68})
        a.Add(w, {P("νέα")}, "έγγραφα\sub") : Assert.True(has("έγγραφα\sub\νέα\βαθιά\β.txt"))
        a.Add(w, {P("νέα/α.txt")}, "") : Assert.True(has("α.txt"))
        a.Add(w, {P("other/readme.txt")}, "έγγραφα") ' the same name: the new one takes its place
        Assert.Single(a.Info.Items.Where(Function(i) i.Path = "έγγραφα\readme.txt"))
        a.NewFolder(w, "έγγραφα", "καινούριος") : Assert.True(has("έγγραφα\καινούριος"))
        a.Delete(w, {"έγγραφα\again.bin"}) : Assert.False(has("έγγραφα\again.bin")) : Assert.True(has("έγγραφα\noise.bin"))
        a.Delete(w, {"έγγραφα\Συνταγές"}) : Assert.DoesNotContain(a.Info.Items, Function(i) i.Path.StartsWith("έγγραφα\Συνταγές"))
        Directory.CreateDirectory(P("z/single.txt")) : Assert.Throws(Of UserException)(Sub() a.Add(w, {P("z/single.txt")}, ""))
        a.SetComment(w, "πρώτη" & vbCrLf & "δεύτερη ✓") : Assert.Equal("πρώτη" & vbCrLf & "δεύτερη ✓", a.Info.Comment)
        a.Rename(w, "single.txt", "μόνο ένα.txt") : Assert.True(has("μόνο ένα.txt")) : Assert.False(has("single.txt"))
        a.Rename(w, "έγγραφα\sub", "υπο") : Assert.True(has("έγγραφα\υπο\νέα\βαθιά\β.txt")) : Assert.DoesNotContain(a.Info.Items, Function(i) i.Path.StartsWith("έγγραφα\sub"))
        a.Rename(w, "έγγραφα\υπο", "ΥΠΟ") : Assert.True(has("έγγραφα\ΥΠΟ\readme.txt")) ' only the capitals
        Assert.Throws(Of UserException)(Sub() a.Rename(w, "έγγραφα\readme.txt", "numbers.csv")) : Assert.Throws(Of UserException)(Sub() a.Rename(w, "έγγραφα\readme.txt", "..\x"))
        a.Add(w, {P("single.txt")}, "") : Assert.Equal("πρώτη" & vbCrLf & "δεύτερη ✓", a.Info.Comment) ' it stays
        a.Delete(w, {"single.txt"}) : Assert.Equal("πρώτη" & vbCrLf & "δεύτερη ✓", a.Info.Comment)
        Assert.Equal(5, a.Info.Recovery) : Assert.Equal(password <> "", a.Info.AnyEncrypted) : Assert.Equal(password <> "", a.HiddenNames)
        ' what should be there now, made by hand
        Directory.Delete(P("έγγραφα/Συνταγές"), True) : File.Delete(P("έγγραφα/again.bin")) : File.Copy(P("other/readme.txt"), P("έγγραφα/readme.txt"), True) : Directory.CreateDirectory(P("έγγραφα/καινούριος"))
        Directory.Move(P("νέα"), P("έγγραφα/sub/νέα")) : Directory.Move(P("έγγραφα/sub"), P("έγγραφα/ΥΠΟ"))
        Dim b = Archive.Open(w, made)
        b.Extract(w, P("x"), ExtractPlace.Here, Overwrite.Ask) : b.Test(w)
        Same(P("έγγραφα"), P("x/έγγραφα")) : Assert.Equal("one", File.ReadAllText(P("x/μόνο ένα.txt"))) : Assert.Empty(w.Warnings)
        b.SetComment(w, "") : Assert.Equal("", b.Info.Comment)
        NoLeftovers(_dir)
    End Sub

    ''' <summary>Level, solid and recovery of the archive itself count, not the last choice in the window.</summary>
    <Fact>
    Public Sub Omni_keeps_its_own_settings_and_really_deletes()
        If Not _on Then Return
        Dim made = Pack(Sub(q)
                            q.Level = 0 : q.Solid = 0 : q.Recovery = 3
                        End Sub), w As New Work(), a = Archive.Open(w, made)
        Omni.AddLevel = 3 : Omni.AddSolid = 2
        Put("lines.txt", Text.Encoding.ASCII.GetBytes(String.Join(vbLf, Enumerable.Range(100000, 300000).Select(Function(n) n & ";" & CLng(n) * 7919))))
        Dim size = New FileInfo(made).Length
        a.Add(w, {P("lines.txt")}, "") : Assert.True(New FileInfo(made).Length > size + 3000000) ' not compressed, like the rest
        a.Delete(w, {"lines.txt"}) : Assert.True(New FileInfo(made).Length < size + 20000)
        Assert.Equal(Omni.LevelNames()(0), a.Info.Level) : Assert.False(a.Info.Solid) : Assert.Equal(3, a.Info.Recovery)
        Omni.AddLevel = 1 : Omni.AddSolid = 1
        ' solid: what was deleted is gone from the file
        Dim secret(300000) As Byte
        Call New Random(77).NextBytes(secret)
        Put("s/μυστικό.bin", secret) : Put("s/άλλο.bin", secret.Reverse().ToArray())
        Dim solid = Pack(Sub(q) q.Sources = New List(Of String) From {P("s")}, "solid"), part = secret.Skip(150000).Take(64).ToArray()
        Dim inside = Function() File.ReadAllBytes(solid).AsSpan().IndexOf(part) >= 0
        Assert.True(inside()) : size = New FileInfo(solid).Length
        Dim c = Archive.Open(w, solid)
        c.Delete(w, {"s\μυστικό.bin"}) : Assert.False(inside()) : Assert.True(New FileInfo(solid).Length < size - 280000)
        c.Test(w) : c.Extract(w, P("x"), ExtractPlace.Here, Overwrite.Ask)
        Assert.Equal(File.ReadAllBytes(P("s/άλλο.bin")), File.ReadAllBytes(P("x/s/άλλο.bin")))
    End Sub

    ''' <summary>Made with engine 0.4.0, which wrote neither level nor solid.</summary>
    <Fact>
    Public Sub Omni_of_the_older_engine()
        If Not _on Then Return
        Dim f = P("v04.omni"), w As New Work()
        File.Copy(Path.Combine(AppContext.BaseDirectory, "samples", "v04.omni"), f)
        Dim a = Archive.Open(w, f)
        Assert.Equal("", a.Info.Level) : Assert.Equal(5, a.Info.Recovery) : Assert.Equal(3, a.Info.FileCount)
        a.Extract(w, P("x"), ExtractPlace.Here, Overwrite.Ask)
        a.Delete(w, {"παλιά\β.bin"}) : a.Add(w, {P("single.txt")}, "παλιά") : a.Rename(w, "παλιά", "νέα") : a.SetComment(w, "ok") : a.Test(w)
        Assert.Equal(5, a.Info.Recovery) : Assert.Equal("ok", a.Info.Comment)
        a.Extract(w, P("y"), ExtractPlace.Here, Overwrite.Ask)
        File.Delete(P("x/παλιά/β.bin")) : File.Copy(P("single.txt"), P("x/παλιά/single.txt")) : Same(P("x/παλιά"), P("y/νέα"))
    End Sub

    Private Shared Sub PauseIt(job As Action(Of Work), cancel As Boolean)
        Dim w As New Work(), t = Threading.Tasks.Task.Run(Sub() job(w)), clock = Diagnostics.Stopwatch.StartNew()
        While clock.ElapsedMilliseconds < 30000 AndAlso w.Percent <= 0 AndAlso Not t.IsCompleted : Threading.Thread.Sleep(5) : End While
        Assert.False(t.IsCompleted)
        w.Paused = True
        Threading.Thread.Sleep(3000)
        Dim p1 = w.Percent
        Threading.Thread.Sleep(2500)
        Assert.Equal(p1, w.Percent) : Assert.False(t.IsCompleted)
        If cancel Then
            clock.Restart() : w.Cancel()
            Assert.ThrowsAny(Of OperationCanceledException)(Sub() t.GetAwaiter().GetResult()) : Assert.True(clock.ElapsedMilliseconds < 8000)
        Else
            w.Paused = False : t.GetAwaiter().GetResult()
        End If
    End Sub
    <Fact>
    Public Sub Omni_pause()
        If Not _on Then Return
        Dim big(12000000) As Byte
        Call New Random(2).NextBytes(big)
        For i = 0 To big.Length - 1 Step 3 : big(i) = 32 : Next
        Put("big/a.bin", big)
        Dim made = P("pause.omni"), q As New PackRequest With {.FormatId = "omni", .Level = 3, .Sources = New List(Of String) From {P("big")}, .Target = made}
        PauseIt(Sub(w) Packer.Create(w, q), True) : Assert.False(File.Exists(made))
        PauseIt(Sub(w) Packer.Create(w, q), False)
        PauseIt(Sub(w) Archive.Open(w, made).Extract(w, P("x"), ExtractPlace.Here, Overwrite.Ask), False)
        Same(P("big"), P("x/big")) : NoLeftovers(_dir)
    End Sub

    <Fact>
    Public Sub Omni_keeps_the_old_file_when_the_new_one_cannot_be_read()
        If Not _on OrElse Not OperatingSystem.IsWindows() Then Return
        Dim a = Archive.Open(New Work(), Pack()), w As New Work()
        Put("other/readme.txt", {67})
        Using File.Open(P("other/readme.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None)
            a.Add(w, {P("other/readme.txt")}, "έγγραφα")
        End Using
        Assert.Single(w.Warnings)
        a.ExtractItems(w, {"έγγραφα\readme.txt"}, "έγγραφα", P("x"), Overwrite.Ask)
        Assert.Equal("outer", File.ReadAllText(P("x/readme.txt")))
        ' a new archive: it says what is missing and the originals stay
        Using File.Open(P("single.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None)
            Assert.Throws(Of UserException)(Sub() Pack(Sub(q) q.RemoveSources = True, "μισό"))
        End Using
        Assert.True(File.Exists(P("single.txt"))) : Assert.False(File.Exists(P("μισό.omni")))
        ' nothing at all can be read: no empty archive
        Using File.Open(P("single.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None)
            Assert.Throws(Of UserException)(Sub() Pack(Sub(q) q.Sources = New List(Of String) From {P("single.txt")}, "άδειο"))
        End Using
        Assert.False(File.Exists(P("άδειο.omni")))
    End Sub

    <Fact>
    Public Sub Omni_password()
        If Not _on Then Return
        Dim made = Pack(Sub(q) q.Password = "κωδικός 1")
        Assert.Equal(-1, File.ReadAllBytes(made).AsSpan().IndexOf(Text.Encoding.UTF8.GetBytes("numbers")))
        Dim tries As New Queue(Of String)({"λάθος", "κωδικός 1"}), flags As New List(Of Boolean)
        Dim w As New Work() With {.AskPassword = Function(n, wrong)
                                                     flags.Add(wrong)
                                                     Return tries.Dequeue()
                                                 End Function}
        Dim a = Archive.Open(w, made)
        a.Extract(w, P("x"), ExtractPlace.Here, Overwrite.Ask)
        Assert.Equal({False, True}, flags) : Same(P("έγγραφα"), P("x/έγγραφα"))
        Assert.Contains("password", Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), made)).Message)
        Assert.Throws(Of OperationCanceledException)(Sub() Archive.Open(New Work() With {.AskPassword = Function(n, wrong) Nothing}, made))
    End Sub

    <Fact>
    Public Sub Omni_damage_and_repair()
        If Not _on Then Return
        Dim good = Pack(Sub(q) q.Recovery = 10), bad = P("bad.omni"), plain = Pack(name:="plain")
        Assert.Equal("", Omni.Repair(New Work(), good).Made) ' nothing wrong, no copy
        File.Copy(good, bad) : Spoil(bad, 200000, 9000)
        Dim ex = Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), bad).Extract(New Work(), P("x"), ExtractPlace.Here, Overwrite.Ask))
        Assert.Contains("Repair .omni", ex.Message) : Assert.Contains(".bin", ex.Message)
        Assert.Equal("outer", File.ReadAllText(P("x/έγγραφα/readme.txt"))) ' the healthy ones came out
        Dim r = Omni.Repair(New Work(), bad)
        Assert.True(r.Sectors >= 2) : Assert.Equal(File.ReadAllBytes(good), File.ReadAllBytes(r.Made))
        Archive.Open(New Work(), r.Made).Extract(New Work(), P("y"), ExtractPlace.Here, Overwrite.Ask) : Same(P("έγγραφα"), P("y/έγγραφα"))
        ' the end is cut off: the list can't be read, the repair brings it back
        File.Copy(good, bad, True)
        Using s = File.Open(bad, FileMode.Open) : s.SetLength(s.Length - 50) : End Using
        Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), bad))
        Assert.Equal(File.ReadAllBytes(good), File.ReadAllBytes(Omni.Repair(New Work(), bad).Made))
        ' too much, and no record at all
        File.Copy(good, bad, True) : Spoil(bad, 1000, CInt(New FileInfo(bad).Length \ 2))
        Assert.Contains("more than", Assert.Throws(Of UserException)(Sub() Omni.Repair(New Work(), bad)).Message)
        Assert.Contains("no recovery record", Assert.Throws(Of UserException)(Sub() Omni.Repair(New Work(), plain)).Message)
        Put("fake.omni", Text.Encoding.UTF8.GetBytes(New String("x"c, 500)))
        Assert.Contains("not an .omni", Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), P("fake.omni"))).Message)
        For Each v In {(CByte(1), "old experimental"), (CByte(99), "newer")}
            File.Copy(plain, bad, True)
            Using s = File.Open(bad, FileMode.Open) : s.Seek(4, SeekOrigin.Begin) : s.WriteByte(v.Item1) : End Using
            Assert.Contains(v.Item2, Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), bad)).Message)
        Next
        For Each code In {"password", "damaged", "notours", "newer", "old", "open", "memory", "write", "create", "replace", "norecord", "toomuch", "notfound", "name", "exists"} : Assert.DoesNotContain("engine stopped", Omni.Explain(code)) : Next
        NoLeftovers(_dir)
    End Sub

    <Fact>
    Public Sub Omni_cancel_leaves_nothing()
        If Not _on Then Return
        Dim big(20000000) As Byte
        Call New Random(2).NextBytes(big)
        For i = 0 To big.Length - 1 Step 3 : big(i) = 32 : Next
        Put("big/a.bin", big)
        Dim made = Pack(Sub(q) q.Sources = New List(Of String) From {P("big")}), before = File.ReadAllBytes(made)
        Dim stopAt = Sub(job As Action(Of Work))
                         Dim w As New Work(), clock = Diagnostics.Stopwatch.StartNew()
                         Dim t = Threading.Tasks.Task.Run(Sub() job(w))
                         While clock.ElapsedMilliseconds < 20000 AndAlso w.Percent <= 0 AndAlso Not t.IsCompleted : Threading.Thread.Sleep(5) : End While
                         clock.Restart()
                         w.Cancel()
                         Assert.ThrowsAny(Of OperationCanceledException)(Sub() t.GetAwaiter().GetResult())
                         Assert.True(clock.ElapsedMilliseconds < 8000)
                     End Sub
        stopAt(Sub(w) Packer.Create(w, New PackRequest With {.FormatId = "omni", .Level = 3, .Sources = New List(Of String) From {P("big")}, .Target = P("half.omni")}))
        Assert.False(File.Exists(P("half.omni")))
        Put("more.bin", big.Reverse().ToArray())
        stopAt(Sub(w) Archive.Open(w, made).Add(w, {P("more.bin")}, ""))
        Assert.Equal(before, File.ReadAllBytes(made)) ' the old archive is untouched
        Dim slow = Pack(Sub(q)
                            q.Level = 2 : q.Sources = New List(Of String) From {P("big")}
                        End Sub, "slow")
        stopAt(Sub(w) Archive.Open(w, slow).Extract(w, P("x"), ExtractPlace.Here, Overwrite.Ask))
        Assert.False(Directory.Exists(P("x")))
        NoLeftovers(_dir)
    End Sub

    <Fact>
    Public Sub Omni_convert_and_inside_its_own_folder()
        If Not _on Then Return
        Dim w As New Work(), zip = Packer.Create(w, New PackRequest With {.FormatId = "7z", .Level = 1, .Sources = New List(Of String) From {P("έγγραφα")}, .Target = P("a.7z")})(0)
        Dim own = Packer.Convert(w, zip, New PackRequest With {.FormatId = "omni", .Level = 1})(0), back = Packer.Convert(w, own, New PackRequest With {.FormatId = "zip"})(0)
        Assert.EndsWith(".omni", own) : Assert.EndsWith(".zip", back)
        Archive.Open(w, own).Extract(w, P("x1"), ExtractPlace.Here, Overwrite.Ask) : Same(P("έγγραφα"), P("x1/έγγραφα"))
        Archive.Open(w, back).Extract(w, P("x2"), ExtractPlace.Here, Overwrite.Ask) : Same(P("έγγραφα"), P("x2/έγγραφα"))
        Dim inside = Packer.Create(w, New PackRequest With {.FormatId = "omni", .Level = 1, .Sources = New List(Of String) From {P("έγγραφα")}, .Target = P("έγγραφα/μέσα.omni")})(0)
        Assert.DoesNotContain(Archive.Open(w, inside).Info.Items, Function(i) i.Path.Contains("~omni"))
        Assert.True(Formats.IsArchive("a.OMNI")) : Assert.Contains(".omni", Formats.Associated)
    End Sub

    ''' <summary>OMNI_BIG = size in GB: one file larger than 4 GB and everything around it.</summary>
    <Fact>
    Public Sub Omni_big()
        Dim gb As Double
        If Not _on OrElse Not Double.TryParse(Environment.GetEnvironmentVariable("OMNI_BIG"), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, gb) OrElse gb <= 0 Then Return
        Dim clock = Diagnostics.Stopwatch.StartNew(), say = Sub(t As String) Console.WriteLine("BIG " & Fmt.Clock(clock.Elapsed) & " " & t & "  memory " & Fmt.Size(Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64))
        Dim rnd As New Random(9), part(16777215) As Byte, src = P("μεγάλο/ταινία.bin")
        Directory.CreateDirectory(P("μεγάλο"))
        Using s = File.Create(src)
            For n = 0 To CInt(gb * 64) - 1
                If n Mod 4 = 0 Then rnd.NextBytes(part) Else For i = 0 To part.Length - 1 Step If(n Mod 4 = 1, 2, 7) : part(i) = CByte((i >> 12) And 255) : Next
                s.Write(part, 0, part.Length)
            Next
        End Using
        File.WriteAllText(P("μεγάλο/μικρό.txt"), "small")
        Dim hash = Function(f As String) As String
                       Using s = File.OpenRead(f) : Return System.Convert.ToHexString(Security.Cryptography.SHA256.HashData(s)) : End Using
                   End Function
        Dim before = hash(src), w As New Work(), made = P("μεγάλο.omni")
        say("made " & New FileInfo(src).Length)
        Packer.Create(w, New PackRequest With {.FormatId = "omni", .Level = 1, .Recovery = 2, .Sources = New List(Of String) From {P("μεγάλο")}, .Target = made})
        say("packed " & New FileInfo(made).Length)
        Spoil(made, New FileInfo(made).Length \ 2, 20000)
        Dim marks As New List(Of Double), busy = 1
        Dim watch = Threading.Tasks.Task.Run(Sub()
                                                 While Threading.Volatile.Read(busy) = 1
                                                     If marks.Count = 0 OrElse marks.Last() <> w.Percent Then marks.Add(w.Percent)
                                                     Threading.Thread.Sleep(200)
                                                 End While
                                             End Sub)
        Dim r = Omni.Repair(w, made)
        Threading.Volatile.Write(busy, 0) : watch.Wait()
        say("repairing showed " & marks.Where(Function(m) m > 0).Count() & " percents") : Assert.True(marks.Where(Function(m) m > 0).Count() > 10)
        say("repaired " & r.Sectors) : Assert.True(r.Sectors > 0)
        File.Delete(made) : File.Delete(src)
        Dim a = Archive.Open(w, r.Made)
        a.Extract(w, P("x"), ExtractPlace.Here, Overwrite.Ask) : say("extracted")
        Assert.Equal(before, hash(P("x/μεγάλο/ταινία.bin"))) : Assert.Equal("small", File.ReadAllText(P("x/μεγάλο/μικρό.txt")))
        Directory.Delete(P("x"), True)
        Put("νέο.txt", {65})
        a.Add(w, {P("νέο.txt")}, "μεγάλο") : say("added") : a.Delete(w, {"μεγάλο\μικρό.txt"}) : say("deleted")
        a.Rename(w, "μεγάλο", "άλλο") : say("renamed") : Assert.Equal(2, a.Info.Recovery)
        a.ExtractItems(w, {"άλλο\ταινία.bin"}, "άλλο", P("y"), Overwrite.Ask) : say("extracted again")
        Assert.Equal(before, hash(P("y/ταινία.bin"))) : Assert.Equal(2, a.Info.FileCount)
    End Sub
End Class
