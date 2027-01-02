Imports System.IO
Imports Xunit

''' <summary>The table in README.md: COMPARE_SETS = folders (;), COMPARE_JOBS = "zip:2;7z:4" …, COMPARE_OUT = where the table goes.</summary>
Public Class CompareTests
    <Fact>
    Public Sub Compare()
        Dim sets = Environment.GetEnvironmentVariable("COMPARE_SETS")
        If sets Is Nothing Then Return
        Seven.Exe = Environment.GetEnvironmentVariable("SEVEN_EXE") : Toolbox.Root = Environment.GetEnvironmentVariable("TOOLS_ROOT")
        Dim dir = Path.Combine(Path.GetTempPath(), "omni-compare-" & Guid.NewGuid().ToString("N")), out = Environment.GetEnvironmentVariable("COMPARE_OUT")
        RarTool.Home = Path.Combine(dir, "rar") : RarTool.Installed = False
        Dim setup = Environment.GetEnvironmentVariable("RAR_SETUP")
        If setup <> "" Then RarTool.Add(New Work(), setup)
        For Each s In sets.Split(";"c)
            Dim size = Packer.SizeOf1(s), n = Directory.GetFiles(s, "*", SearchOption.AllDirectories).Length
            File.AppendAllText(out, $"{vbLf}{Path.GetFileName(s)}: {n} files, {size} bytes{vbLf}| | Size | % | Pack | Unpack |{vbLf}|---|---|---|---|---|{vbLf}")
            For Each j In Environment.GetEnvironmentVariable("COMPARE_JOBS").Split(";"c)
                Dim id = j.Split(":"c)(0), un = Path.Combine(dir, "out")
                Directory.CreateDirectory(dir)
                Dim clock = Diagnostics.Stopwatch.StartNew()
                Dim made = Packer.Create(New Work(), New PackRequest With {.Sources = New List(Of String) From {s}, .FormatId = id, .Level = Integer.Parse(j.Split(":"c)(1)), .Target = Path.Combine(dir, "x" & Formats.ById(id).Ext)})(0)
                Dim pack = clock.Elapsed.TotalSeconds
                clock.Restart()
                Archive.Open(New Work(), made).Extract(New Work(), un, ExtractPlace.Here, Overwrite.Replace)
                Dim back = clock.Elapsed.TotalSeconds, length = New FileInfo(made).Length
                Assert.Equal(size, Packer.SizeOf1(un))
                File.AppendAllText(out, $"| {j} | {length} | {length * 100.0 / size:0.0} | {pack:0.0} s | {back:0.0} s |{vbLf}")
                Directory.Delete(un, True) : File.Delete(made)
            Next
        Next
        Directory.Delete(dir, True)
    End Sub
End Class
