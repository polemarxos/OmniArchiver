Imports System.IO
Imports Xunit

' The tests use a real 7-Zip: SEVEN_EXE points to it.
<Assembly: CollectionBehavior(DisableTestParallelization:=True)>

Public Class CoreTests
    Implements IDisposable

    Private ReadOnly _dir As String = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "zn-tests-" & Guid.NewGuid().ToString("N").Substring(0, 8))).FullName

    Public Sub New()
        Lang.Greek = False
        Seven.Exe = Environment.GetEnvironmentVariable("SEVEN_EXE")
        Toolbox.Root = If(Environment.GetEnvironmentVariable("TOOLS_ROOT"), "")
        Put("docs/Συνταγές/βασιλόπιτα.txt", "flour")
        Put("docs/readme.txt", "outer readme")
        Put("docs/sub/readme.txt", "inner readme")
        Directory.CreateDirectory(P("docs/empty"))
        File.WriteAllLines(P("docs/numbers.csv"), Enumerable.Range(1, 30000).Select(Function(n) n & ";" & n * 7))
        Put("single.txt", "one")
    End Sub

    Private Function P(rel As String) As String
        Return Path.Combine(_dir, rel.Replace("/"c, Path.DirectorySeparatorChar))
    End Function
    Private Sub Put(rel As String, text As String)
        Directory.CreateDirectory(Path.GetDirectoryName(P(rel)))
        File.WriteAllText(P(rel), text)
    End Sub
    Private Function Pack(id As String, Optional change As Action(Of PackRequest) = Nothing, Optional name As String = "out") As String
        Dim q As New PackRequest With {.FormatId = id, .Sources = New List(Of String) From {P("docs"), P("single.txt")}, .Target = P(name & Formats.ById(id).Ext), .Test = True}
        change?.Invoke(q)
        Return Packer.Create(New Work(), q)(0)
    End Function
    Private Function Tree(folder As String) As String
        Return String.Join("|", Directory.GetFileSystemEntries(folder, "*", SearchOption.AllDirectories).Select(Function(f) Path.GetRelativePath(folder, f).Replace("\"c, "/"c) & If(File.Exists(f), ":" & FileTools.Hashes(New Work(), f)(3).Value.Substring(0, 8), "")).Order(StringComparer.Ordinal))
    End Function

    Public Sub Dispose() Implements IDisposable.Dispose
        Temp.Remove(_dir)
    End Sub

    <Theory, InlineData("zip"), InlineData("7z"), InlineData("tar"), InlineData("tar.gz"), InlineData("tar.xz"), InlineData("tar.bz2"), InlineData("tar.zst"), InlineData("tar.br"), InlineData("wim")>
    Public Sub Every_format_gives_the_same_files_back(id As String)
        For Each level In If(Formats.ById(id).Levels, {0, 2, 4}, {2})
            Dim made = Pack(id, Sub(q) q.Level = level, "round" & level)
            Dim w As New Work(), a = Archive.Open(w, made)
            Assert.Equal(5, a.Info.FileCount)
            Dim out = a.Extract(w, P("x" & level), ExtractPlace.Smart, Overwrite.Ask)
            Assert.Equal("round" & level, Path.GetFileName(out)) ' several things on top: a folder of its own
            Assert.Equal(Tree(P("docs")), Tree(Path.Combine(out, "docs")))
            Assert.Equal("one", File.ReadAllText(Path.Combine(out, "single.txt")))
        Next
        Assert.Empty(Directory.GetDirectories(_dir, "~omniarchiver*"))
    End Sub

    <Fact>
    Public Sub Smart_makes_no_double_folder()
        Dim made = Pack("zip", Sub(q) q.Sources.RemoveAt(1)), a = Archive.Open(New Work(), made)
        Assert.Equal(P("x/docs"), a.Extract(New Work(), P("x"), ExtractPlace.Smart, Overwrite.Ask))
        ' the second time a file is there already: the question comes, "keep both" loses nothing
        Dim asked = 0, w As New Work() With {.AskOverwrite = Function(n, example)
                                                                 asked = n
                                                                 Return Overwrite.KeepBoth
                                                             End Function}
        a.Extract(w, P("x"), ExtractPlace.Smart, Overwrite.Ask)
        Assert.Equal(4, asked)
        Assert.Equal(8, Directory.GetFiles(P("x"), "*", SearchOption.AllDirectories).Length)
    End Sub

    <Fact>
    Public Sub Folder_mode_never_mixes_with_an_old_folder()
        Dim a = Archive.Open(New Work(), Pack("zip"))
        Assert.EndsWith("out", a.Extract(New Work(), P("x"), ExtractPlace.Folder, Overwrite.Ask))
        Assert.EndsWith("out (2)", a.Extract(New Work(), P("x"), ExtractPlace.Folder, Overwrite.Ask))
    End Sub

    <Theory, InlineData("zip", False), InlineData("7z", False), InlineData("7z", True)>
    Public Sub Passwords(id As String, hide As Boolean)
        Dim made = Pack(id, Sub(q)
                                q.Password = "s3cret pass"
                                q.HideNames = hide
                            End Sub)
        Dim tries As New Queue(Of String)({"wrong", "s3cret pass"}), flags As New List(Of Boolean)
        Dim w As New Work() With {.AskPassword = Function(n, wrong)
                                                     flags.Add(wrong)
                                                     Return tries.Dequeue()
                                                 End Function}
        Dim a = Archive.Open(w, made)
        Assert.Equal(hide, a.HiddenNames)
        a.Extract(w, P("x"), ExtractPlace.Here, Overwrite.Ask)
        Assert.Equal({False, True}, flags)
        Assert.Equal(Tree(P("docs")), Tree(P("x/docs")))
        ' a saved password is used without asking
        Dim quiet As New Work() With {.KnownPasswords = Function() {"nope", "s3cret pass"}}
        Archive.Open(quiet, made).Test(quiet)
        ' giving up leaves nothing behind
        Dim no As New Work() With {.AskPassword = Function(n, wrong) Nothing}
        Assert.Throws(Of OperationCanceledException)(Sub() Archive.Open(no, made).Extract(no, P("nothing"), ExtractPlace.Here, Overwrite.Ask))
        Assert.False(Directory.Exists(P("nothing")))
        ' adding keeps the lock
        Put("more.txt", "more")
        a.Add(w, {P("more.txt")}, "docs\sub")
        Assert.All(a.Info.Items.Where(Function(i) Not i.IsDir AndAlso i.Size > 0), Sub(i) Assert.True(i.Encrypted))
        Dim ask As New Work() With {.AskPassword = Function(n, wrong) "s3cret pass"}
        Assert.Equal(hide, Archive.Open(ask, made).HiddenNames)
    End Sub

    <Theory, InlineData("zip"), InlineData("7z"), InlineData("tar")>
    Public Sub Changing_an_archive(id As String)
        Dim w As New Work(), a = Archive.Open(w, Pack(id))
        Dim has = Function(p1 As String) a.Info.Items.Any(Function(i) i.Path = p1)
        Put("new/a.txt", "a") : Put("new/deep/b.txt", "b")
        a.Add(w, {P("new")}, "docs\sub")
        Assert.True(has("docs\sub\new\deep\b.txt"))
        a.Add(w, {P("new/a.txt")}, "")
        Assert.True(has("a.txt"))
        a.Rename(w, "docs\sub", "υπο")
        Assert.True(has("docs\υπο\readme.txt")) : Assert.True(has("docs\υπο\new\a.txt")) : Assert.False(has("docs\sub\readme.txt"))
        Assert.Throws(Of UserException)(Sub() a.Rename(w, "docs\readme.txt", "numbers.csv"))
        Assert.Throws(Of UserException)(Sub() a.Rename(w, "docs\readme.txt", "..\x"))
        a.NewFolder(w, "docs", "άδειος")
        Assert.True(has("docs\άδειος"))
        a.Delete(w, {"docs\readme.txt"}) ' only this one, not the one of the same name deeper
        Assert.False(has("docs\readme.txt")) : Assert.True(has("docs\υπο\readme.txt"))
        a.Delete(w, {"docs\υπο"})
        Assert.DoesNotContain(a.Info.Items, Function(i) i.Path.StartsWith("docs\υπο"))
        a.Test(w)
    End Sub

    <Fact>
    Public Sub Some_files_only()
        Dim w As New Work(), a = Archive.Open(w, Pack("7z"))
        Dim got = a.ExtractItems(w, {"docs\readme.txt", "docs\sub"}, "docs", P("x"), Overwrite.Ask)
        Assert.Equal("readme.txt:|sub|sub/readme.txt:", Text.RegularExpressions.Regex.Replace(Tree(P("x")), ":\w+", ":"))
        Assert.Equal("outer readme", File.ReadAllText(P("x/readme.txt")))
        Assert.Equal(2, got.Count)
        File.WriteAllText(P("x/readme.txt"), "mine")
        a.ExtractItems(w, {"docs\readme.txt"}, "docs", P("x"), Overwrite.Skip)
        Assert.Equal("mine", File.ReadAllText(P("x/readme.txt")))
        a.ExtractItems(w, {"docs\readme.txt"}, "docs", P("x"), Overwrite.KeepBoth)
        Assert.Equal("outer readme", File.ReadAllText(P("x/readme (2).txt")))
        a.ExtractItems(w, {"docs\readme.txt"}, "docs", P("x"), Overwrite.Replace)
        Assert.Equal("outer readme", File.ReadAllText(P("x/readme.txt")))
    End Sub

    <Theory, InlineData("zip"), InlineData("7z")>
    Public Sub Pieces(id As String)
        Dim rnd(299999) As Byte
        Call New Random(1).NextBytes(rnd)
        File.WriteAllBytes(P("docs/noise.bin"), rnd)
        Dim made = Pack(id, Sub(q) q.VolumeBytes = 100000)
        Assert.EndsWith(".001", made)
        Assert.True(Packer.Pieces(made).Count >= 3)
        Dim a = Archive.Open(New Work(), made.Replace(".001", ".002")) ' any piece opens the whole
        Assert.Equal(made, a.SourcePath)
        Assert.NotEqual("", a.LockedWhy)
        Assert.Equal("out", Formats.BaseName(made))
        a.Extract(New Work(), P("x"), ExtractPlace.Here, Overwrite.Ask)
        Assert.Equal(Tree(P("docs")), Tree(P("x/docs")))
        ' fits in one: a plain name
        Assert.EndsWith("small" & Formats.ById(id).Ext, Pack(id, Sub(q) q.VolumeBytes = 50000000, "small"))
        File.Delete(made.Replace(".001", ".002"))
        Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), made).Extract(New Work(), P("y"), ExtractPlace.Here, Overwrite.Ask))
    End Sub

    <Fact>
    Public Sub Convert_keeps_everything()
        For Each ids In {("7z", "zip"), ("zip", "tar.zst"), ("tar.gz", "7z")}
            Dim src = Pack(ids.Item1, name:="c" & ids.Item1.Replace(".", ""))
            Dim made = Packer.Convert(New Work(), src, New PackRequest With {.FormatId = ids.Item2, .RemoveSources = True})(0)
            Assert.False(File.Exists(src))
            Dim out = P("x" & ids.Item2)
            Archive.Open(New Work(), made).Extract(New Work(), out, ExtractPlace.Here, Overwrite.Ask)
            Assert.Equal(Tree(P("docs")), Tree(Path.Combine(out, "docs")))
        Next
    End Sub

    <Fact>
    Public Sub Damaged_and_foreign_files_are_explained()
        Dim made = Pack("zip", Sub(q) q.Level = 0), b = File.ReadAllBytes(made)
        For i = b.Length \ 2 To b.Length \ 2 + 20 : b(i) = CByte(b(i) Xor 255) : Next
        File.WriteAllBytes(made, b)
        Dim ex = Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), made).Extract(New Work(), P("x"), ExtractPlace.Here, Overwrite.Ask))
        Assert.Contains("numbers.csv", ex.Message)
        Assert.True(File.Exists(P("x/single.txt")))
        Put("fake.zip", "this is not a zip")
        Assert.Contains("not an archive", Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), P("fake.zip"))).Message)
        Put("fake.tar.gz", "this is not a gz")
        Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), P("fake.tar.gz")))
        Put("fake.br", "zzzzzzzz")
        Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), P("fake.br")))
    End Sub

    <Fact>
    Public Sub Archive_inside_the_folder_it_packs()
        Dim q As New PackRequest With {.Sources = New List(Of String) From {P("docs")}, .Target = P("docs/docs.zip"), .Test = True}
        Dim a = Archive.Open(New Work(), Packer.Create(New Work(), q)(0))
        Assert.DoesNotContain(a.Info.Items, Function(i) i.Path.Contains("~omniarchiver"))
        Assert.Equal(4, a.Info.FileCount)
    End Sub

    <Fact>
    Public Sub One_archive_for_each_and_originals_removed()
        Dim q As New PackRequest With {.Sources = New List(Of String) From {P("docs"), P("single.txt")}, .Target = P("any.zip"), .Separate = True, .RemoveSources = True}
        Dim made = Packer.Create(New Work(), q)
        Assert.Equal({P("docs.zip"), P("single.zip")}, made)
        Assert.False(Directory.Exists(P("docs"))) : Assert.False(File.Exists(P("single.txt")))
    End Sub

    <Fact>
    Public Sub Same_name_twice_is_refused()
        Assert.Throws(Of UserException)(Sub() Packer.Create(New Work(), New PackRequest With {.Sources = New List(Of String) From {P("docs/readme.txt"), P("docs/sub/readme.txt")}, .Target = P("t.zip")}))
    End Sub

    <Fact>
    Public Sub Cancel_leaves_nothing()
        Dim big(60000000) As Byte
        Call New Random(2).NextBytes(big)
        File.WriteAllBytes(P("docs/big.bin"), big)
        For Each id In {"7z", "tar.xz", "tar.zst"}
            Dim w As New Work(), before = Directory.GetFileSystemEntries(_dir).Length
            Dim t = Threading.Tasks.Task.Run(Sub() Packer.Create(w, New PackRequest With {.FormatId = id, .Level = 4, .Sources = New List(Of String) From {P("docs")}, .Target = P("stop" & Formats.ById(id).Ext)}))
            Threading.Thread.Sleep(700)
            w.Cancel()
            Assert.ThrowsAny(Of OperationCanceledException)(Sub() t.GetAwaiter().GetResult())
            Assert.Equal(before, Directory.GetFileSystemEntries(_dir).Length)
        Next
    End Sub

    ''' <summary>Every format shows a percent that never goes back within a part, and a file name.</summary>
    <Theory>
    <InlineData("7z", 30)> <InlineData("zip", 30)> <InlineData("tar.gz", 30)> <InlineData("tar.xz", 60)> <InlineData("tar.zst", 60)> <InlineData("omni", 20)> <InlineData("zpaq", 30)> <InlineData("arc", 120)> <InlineData("pea", 20)> <InlineData("lpaq8", 4)> <InlineData("paq8o", 2)>
    Public Sub Every_format_shows_how_far_it_is(id As String, megabytes As Integer)
        If {"zpaq", "arc", "pea", "lpaq8", "paq8o"}.Contains(id) AndAlso Not OperatingSystem.IsWindows() Then Return
        Dim r As New Random(5), many = P("much") : Directory.CreateDirectory(many)
        For k = 0 To 3
            Dim b(megabytes * 250000 - 1) As Byte
            For i = 0 To b.Length - 1 : b(i) = CByte(r.Next(If(k Mod 2 = 0, 256, 20))) : Next
            File.WriteAllBytes(Path.Combine(many, "part" & k & ".bin"), b)
        Next
        For Each back In {False, True}
            Dim w As New Work(), seen As New List(Of Double), names As New HashSet(Of String), clock = Diagnostics.Stopwatch.StartNew(), first = -1.0, un = back, target = P("go" & Formats.ById(id).Ext)
            Dim t = Threading.Tasks.Task.Run(Sub()
                                                 If un Then
                                                     Archive.Open(w, target).Extract(w, P("back"), ExtractPlace.Here, Overwrite.Replace)
                                                 Else
                                                     Packer.Create(w, New PackRequest With {.FormatId = id, .Level = 2, .Sources = New List(Of String) From {many}, .Target = target})
                                                 End If
                                             End Sub)
            While Not t.Wait(10)
                If seen.Count = 0 OrElse seen.Last() <> w.Percent Then seen.Add(w.Percent)
                If w.FileName <> "" Then names.Add(w.FileName)
                If first < 0 AndAlso w.Percent > 0 Then first = clock.Elapsed.TotalSeconds
            End While
            Console.WriteLine($"{id} {If(un, "unpack", "pack")}: {clock.Elapsed.TotalSeconds:0.0} s, first percent after {first:0.0} s, {seen.Count} steps, names: {String.Join(" | ", names.Take(4))}; {String.Join(" ", seen.Where(Function(x, i) i Mod Math.Max(1, seen.Count \ 15) = 0).Select(Function(x) x.ToString("0")))}")
            ' the quick ones end before they can say much
            If Not un OrElse clock.Elapsed.TotalSeconds > 2 Then Assert.True(seen.Where(Function(v) v > 1 AndAlso v < 100).Distinct().Count() >= If({"7z", "omni", "lpaq8", "pea", "tar.gz"}.Contains(id), 4, 2), id & ": " & String.Join(",", seen))
            If Not un Then Assert.NotEmpty(names)
        Next
    End Sub

    <Fact>
    Public Sub Time_left_follows_the_speed()
        ' quick for 20 seconds, then ten times slower
        Dim t1 As New TimeLeft(), p = 0.0, last = 0.0
        For s = 0 To 200
            last = t1.Ask(s, p) : p += If(s < 20, 2.0, 0.2)
        Next
        Assert.InRange(last, (100 - p) / 0.2 * 0.8, (100 - p) / 0.2 * 1.25)
        Assert.Equal(-1.0, New TimeLeft().Ask(0, 5))
        ' what the work itself says counts, with the parts that follow
        Dim w As New Work()
        w.Part(0, 80) : w.PartLeft = 40 : w.Report(50)
        Assert.InRange(w.LeftByPart(), 59, 61)
    End Sub

    <Fact>
    Public Sub Progress_moves()
        Dim big(80000000) As Byte
        Call New Random(3).NextBytes(big)
        File.WriteAllBytes(P("docs/big.bin"), big)
        For Each id In {"7z", "tar.gz"}
            Dim w As New Work(), seen As New HashSet(Of Integer)
            Dim t = Threading.Tasks.Task.Run(Sub() Packer.Create(w, New PackRequest With {.FormatId = id, .Level = 2, .Test = True, .Sources = New List(Of String) From {P("docs")}, .Target = P("go" & Formats.ById(id).Ext)}))
            While Not t.Wait(20) : seen.Add(CInt(w.Percent)) : End While
            Assert.True(seen.Where(Function(v) v > 5 AndAlso v < 96).Count() >= 4, id & ": " & String.Join(",", seen))
        Next
    End Sub

    <Fact>
    Public Sub Split_and_join()
        Assert.True(FileTools.Split(New Work(), P("docs/numbers.csv"), 50000, _dir) > 3)
        Dim whole = FileTools.Join(New Work(), P("numbers.csv.002"), _dir)
        Assert.Equal(P("numbers.csv"), whole)
        Assert.Equal(File.ReadAllBytes(P("docs/numbers.csv")), File.ReadAllBytes(whole))
        File.Delete(P("numbers.csv.002"))
        Assert.Contains(".002", Assert.Throws(Of UserException)(Sub() FileTools.Join(New Work(), P("numbers.csv.001"), _dir)).Message)
    End Sub

    <Fact>
    Public Sub Hashes_are_right()
        Put("abc", "abc")
        Dim h = FileTools.Hashes(New Work(), P("abc")).ToDictionary(Function(x) x.Name, Function(x) x.Value)
        Assert.Equal("352441C2", h("CRC32"))
        Assert.Equal("900150983cd24fb0d6963f7d28e17f72", h("MD5"))
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", h("SHA256"))
    End Sub

    <Fact>
    Public Sub Duplicates_and_wipe()
        Put("d/a.txt", "same") : Put("d/x/b.txt", "same") : Put("d/c.txt", "diff") : Put("d/e.txt", "") : Put("d/f.txt", "")
        Dim g = FileTools.Duplicates(New Work(), P("d"))
        Assert.Single(g) : Assert.Equal(2, g(0).Count)
        FileTools.Wipe(New Work(), {P("d"), P("single.txt")})
        Assert.False(Directory.Exists(P("d"))) : Assert.False(File.Exists(P("single.txt")))
    End Sub

    <Fact>
    Public Sub Names()
        Assert.Equal("holidays", Formats.BaseName("holidays.tar.gz"))
        Assert.Equal("film", Formats.BaseName("film.part01.rar"))
        Assert.Equal("disk", Formats.BaseName("disk.7z.001"))
        Assert.Equal("v1.2", Formats.BaseName("v1.2.zip"))
        Assert.True(Formats.IsArchive("a.r05")) : Assert.True(Formats.IsArchive("A.ZIP")) : Assert.False(Formats.IsArchive("a.docx")) : Assert.False(Formats.IsArchive("report.2024"))
        Assert.Equal(12, FileTools.NewPassword(12).Length)
        Assert.True(UpdateLogic.IsNewer(UpdateLogic.ParseVersion("1.10.0"), New Version(1, 9, 9, 0)))
        Assert.Equal("ab", UpdateLogic.HashFromSums("AB  x.zip" & vbLf & "cd  y.zip", "x.zip"))
    End Sub
    <Fact> Public Sub Solid_only_when_wanted()
        For i = 1 To 4 : Put("s/" & i & ".txt", String.Concat(Enumerable.Repeat("line " & i & vbLf, 3000))) : Next
        For Each on1 In {0, 1}
            Dim a = Archive.Open(New Work(), Pack("7z", Sub(q)
                                                          q.Sources = New List(Of String) From {P("s")} : q.Solid = on1
                                                      End Sub, "solid" & on1), "")
            Assert.Equal(on1 = 1, a.Info.Solid)
        Next
    End Sub

    <Fact> Public Sub UpdatesBetaOnlyForBeta()
        Dim json = "[{""tag_name"":""1.9.0"",""draft"":true,""prerelease"":false},{""tag_name"":""1.2.0"",""draft"":false,""prerelease"":true},{""tag_name"":""v1.1.0"",""draft"":false,""prerelease"":false}]"
        Using d = Text.Json.JsonDocument.Parse(json)
            Assert.Equal("1.2.0", UpdateLogic.Newest(d.RootElement, True).GetProperty("tag_name").GetString())
            Assert.Equal("v1.1.0", UpdateLogic.Newest(d.RootElement, False).GetProperty("tag_name").GetString())
        End Using
        Using d = Text.Json.JsonDocument.Parse("[]") : Assert.Equal(Text.Json.JsonValueKind.Undefined, UpdateLogic.Newest(d.RootElement, True).ValueKind) : End Using
    End Sub

    <Fact>
    Public Sub Comments_of_archives()
        Using z = New System.IO.Compression.ZipArchive(File.Create(P("c.zip")), System.IO.Compression.ZipArchiveMode.Create)
            z.Comment = "first line" & vbLf & "Type = 7z" & vbLf & "last"
            Using s As New StreamWriter(z.CreateEntry("a.txt").Open()) : s.Write("a") : End Using
        End Using
        Dim a = Archive.Open(New Work(), P("c.zip"))
        Assert.Equal("zip", a.Info.Type)
        Assert.Contains("last", a.Info.Comment)
        Assert.Single(a.Info.Items)
    End Sub

    <Fact>
    Public Sub Names_that_try_to_escape_stay_inside()
        Using z = New System.IO.Compression.ZipArchive(File.Create(P("evil.zip")), System.IO.Compression.ZipArchiveMode.Create)
            For Each n In {"../../escaped.txt", "ok.txt"}
                Using s As New StreamWriter(z.CreateEntry(n).Open()) : s.Write("a") : End Using
            Next
        End Using
        Archive.Open(New Work(), P("evil.zip")).Extract(New Work(), P("deep/in/here"), ExtractPlace.Here, Overwrite.Ask)
        Assert.Empty(Directory.GetFiles(_dir, "escaped.txt", SearchOption.TopDirectoryOnly))
        Assert.Empty(Directory.GetFiles(P("deep"), "escaped.txt", SearchOption.TopDirectoryOnly))
        Assert.True(File.Exists(P("deep/in/here/ok.txt")))
    End Sub

    ' ---------------------------------------------------- the kinds that 7-Zip doesn't know (the programs run only on Windows)

    Private Shared Function Sample(name As String) As String
        Return Path.Combine(AppContext.BaseDirectory, "samples", name)
    End Function

    <Theory, InlineData("lpaq8", 2), InlineData("zpaq", 0), InlineData("zpaq", 4), InlineData("arc", 0), InlineData("arc", 2), InlineData("arc", 4), InlineData("pea", 2), InlineData("lpaq8", 0), InlineData("paq8o", 0)>
    Public Sub Outside_formats_give_the_same_files_back(id As String, level As Integer)
        If Not Toolbox.Has(id) Then Return
        If id = "paq8o" Then File.WriteAllText(P("docs/numbers.csv"), "1;7")
        Dim made = Pack(id, Sub(q) q.Level = level, "έξοδος Ωμέγα 日本"), w As New Work(), a = Archive.Open(w, made)
        Assert.Equal(5, a.Info.FileCount)
        Assert.NotEqual("", a.LockedWhy)
        a.Extract(w, P("x"), ExtractPlace.Here, Overwrite.Ask)
        Assert.Equal(Tree(P("docs")), Tree(P("x/docs")))
        Assert.Equal("one", File.ReadAllText(P("x/single.txt")))
        a.Test(w)
        a.ExtractItems(w, {"docs\Συνταγές", "docs\readme.txt"}, "docs", P("y"), Overwrite.Ask)
        Assert.Equal("readme.txt|Συνταγές|Συνταγές/βασιλόπιτα.txt", Text.RegularExpressions.Regex.Replace(Tree(P("y")), ":\w+", ""))
        Assert.Empty(Directory.GetDirectories(_dir, "~omni*", SearchOption.AllDirectories))
    End Sub

    <Theory, InlineData("zpaq", True), InlineData("arc", True), InlineData("arc", False), InlineData("pea", True)>
    Public Sub Outside_passwords(id As String, hide As Boolean)
        If Not Toolbox.Has(id) Then Return
        Dim made = Pack(id, Sub(q)
                                q.Password = "s3cret pass" : q.HideNames = hide
                            End Sub)
        Dim tries As New Queue(Of String)({"wrong", "s3cret pass"}), flags As New List(Of Boolean)
        Dim w As New Work() With {.AskPassword = Function(n, wrong)
                                                     flags.Add(wrong)
                                                     Return tries.Dequeue()
                                                 End Function}
        Dim a = Archive.Open(w, made)
        a.Extract(w, P("x"), ExtractPlace.Here, Overwrite.Ask)
        Assert.Equal({False, True}, flags)
        Assert.Equal(Tree(P("docs")), Tree(P("x/docs")))
    End Sub

    <Theory, InlineData("zpaq"), InlineData("arc"), InlineData("pea")>
    Public Sub Outside_damage_is_reported(id As String)
        If Not Toolbox.Has(id) Then Return
        Dim made = Pack(id), b = File.ReadAllBytes(made)
        For i = b.Length \ 2 To b.Length \ 2 + 30 : b(i) = CByte(b(i) Xor 255) : Next
        File.WriteAllBytes(made, b)
        Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), made).Extract(New Work(), P("x"), ExtractPlace.Here, Overwrite.Ask))
        Put("fake." & id, "this is not an archive at all")
        Assert.ThrowsAny(Of Exception)(Sub() Archive.Open(New Work(), P("fake." & id)))
    End Sub

    <Fact>
    Public Sub Outside_archive_inside_the_folder_it_packs()
        For Each id In {"zpaq", "arc", "pea"}
            If Not Toolbox.Has(id) Then Continue For
            Dim q As New PackRequest With {.FormatId = id, .Sources = New List(Of String) From {P("docs")}, .Target = P("docs/in." & id), .Test = True}
            Assert.DoesNotContain(Archive.Open(New Work(), Packer.Create(New Work(), q)(0)).Info.Items, Function(i) i.Path.Contains("~omni"))
            File.Delete(P("docs/in." & id))
        Next
    End Sub

    ' made with random data in every ACE method: lz77, delta, exe, sound (4 kinds), picture; the CRC inside comes from another program
    <Theory, InlineData("a.ace"), InlineData("b.ace"), InlineData("c.ace"), InlineData("vol.ace"), InlineData("vol.c01")>
    Public Sub Ace(name As String)
        Dim w As New Work(), a = Archive.Open(w, Sample(name))
        Assert.Equal("ACE", a.Info.Type) : Assert.Equal(1, a.Info.FileCount)
        a.Test(w)
        a.Extract(w, P("x"), ExtractPlace.Here, Overwrite.Ask)
        Assert.Equal(a.Info.TotalSize, New FileInfo(Directory.GetFiles(P("x"), "*", SearchOption.AllDirectories).Single()).Length)
        Assert.Empty(w.Warnings)
    End Sub

    <Fact>
    Public Sub Ace_password_and_damage()
        Dim w As New Work() With {.KnownPasswords = Function() {"nope", "ab c1"}}
        Archive.Open(w, Sample("locked.ace")).Test(w)
        Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), Sample("locked.ace")).Test(New Work()))
        Dim b = File.ReadAllBytes(Sample("a.ace"))
        b(b.Length \ 2) = CByte(b(b.Length \ 2) Xor 64)
        File.WriteAllBytes(P("bad.ace"), b)
        Assert.Throws(Of UserException)(Sub() Archive.Open(New Work(), P("bad.ace")).Extract(New Work(), P("x"), ExtractPlace.Here, Overwrite.Ask))
        Assert.Empty(Directory.GetFiles(P("x"), "*", SearchOption.AllDirectories))
        ' an archive glued behind a program, as in a self-extracting exe
        File.WriteAllBytes(P("sfx.exe"), Enumerable.Repeat(CByte(77), 5000).Concat(File.ReadAllBytes(Sample("b.ace"))).ToArray())
        Assert.Equal("ACE", Archive.Open(New Work(), P("sfx.exe")).Info.Type)
        For Each bad In {"..\..\evil.txt", "C:\evil.txt", "\\x\evil", "a\..\evil.txt"}
            Assert.DoesNotContain("..", AceFile.Safe(bad)) : Assert.DoesNotContain(":", AceFile.Safe(bad)) : Assert.False(AceFile.Safe(bad).StartsWith("\"))
        Next
    End Sub
End Class
