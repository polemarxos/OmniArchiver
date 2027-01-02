Imports System.IO
Imports Xunit

''' <summary>The time left: what is learned, and (with TIME_SETS) how right it is with real files.</summary>
Public Class TimeTests
    Private Shared Function Some(name As String, mb As Double, Optional files As Integer = 1) As Load1
        Return Load1.Of1(Enumerable.Range(0, files).Select(Function(i) (i & name, CLng(mb * 1000000 / files))))
    End Function

    ''' <summary>A step that rushes to 80 % in the first half of its time and crawls afterwards.</summary>
    Private Shared Function Play(key As String, d As Load1, seconds As Double, Optional at As Double = 1, Optional finish As Boolean = True) As Double
        Dim now = 0.0, c As New Course(key, d, 0, 100, Function() now), left1 = c.Left()
        While now < seconds * at
            now += 0.1 : Dim x = now / seconds
            c.Saw(Math.Floor(If(x < 0.5, x * 160, 80 + (x - 0.5) * 40))) : left1 = c.Left()
        End While
        If finish Then c.Finished()
        Return left1
    End Function

    <Fact>
    Public Sub Learns_how_the_percent_runs()
        Speeds.Clear()
        Try
            Assert.Equal(-1.0, Play("t", Some(".txt", 100), 60))
            ' the same again: right from the start to the end
            For Each at In {0.02, 0.25, 0.5, 0.75, 0.95}
                Assert.InRange(Play("t", Some(".txt", 100), 60, at, False), 60 * (1 - at) - 2.5, 60 * (1 - at) + 2.5)
            Next
            ' the computer is busy and everything takes twice as long: wrong at first, right from the middle on
            Assert.InRange(Play("t", Some(".txt", 100), 120, 0.6, False), 120 * 0.4 * 0.85, 120 * 0.4 * 1.15)
            ' three times as much
            Assert.InRange(Play("t", Some(".txt", 300), 180, 0.02, False), 150, 190)
            ' a tool that stands at 99 % for half of its time
            For Each last In {True, False}
                Dim now = 0.0, c As New Course("stays", Some(".bin", 50), 0, 100, Function() now)
                While now < 20
                    now += 0.1 : c.Saw(If(now < 10, now * 9.9, 99 + now * 0.01 + If(last, 0, 0.1)))
                    If Not last Then Assert.InRange(c.Left(), 20 - now - 1.5, 20 - now + 1.5)
                End While
                c.Finished()
            Next
            ' and the first time, when nothing is known yet: no number is better than a wrong one
            Dim t1 As New TimeLeft(), said = 0.0
            For n = 0 To 100 : said = t1.Ask(n * 0.5, Math.Min(99, n * 5)) : Next
            Assert.Equal(-1.0, said)
            ' something else entirely: another format, or a size that says nothing
            Assert.Equal(-1.0, Play("other", Some(".txt", 100), 60, 0.5, False))
            ' films go at another speed: once they are known too, each has its own
            Play("t", Some(".mp4", 100), 5)
            Assert.InRange(Play("t", Some(".mp4", 100), 5, 0.1, False), 4, 5)
            Assert.InRange(Play("t", Some(".txt", 100), 60, 0.1, False), 50, 58)
        Finally
            Speeds.Clear()
        End Try
    End Sub

    <Fact>
    Public Sub Learned_times_are_kept()
        Speeds.Clear()
        Try
            Play("pack:7z:4", Some(".txt", 100), 60)
            Dim text = Speeds.Save(), before = Speeds.Expect("pack:7z:4", Some(".txt", 90)).Seconds
            Speeds.Clear() : Assert.Equal(-1.0, Speeds.Expect("pack:7z:4", Some(".txt", 90)).Seconds)
            Speeds.Load("nonsense" & vbLf & "a|b|c|d|e|f" & vbLf & "x|-5|0|NaN|1|2" & vbCrLf & text & vbLf & text.Replace("60", "∞"))
            Assert.Equal(before, Speeds.Expect("pack:7z:4", Some(".txt", 90)).Seconds, 3)
            ' it does not grow for ever
            For i = 1 To 60 : Play("k", Some(".txt", i * 7, i), 5) : Next
            Assert.InRange(Speeds.Save().Split(vbLf).Length, 2, 17)
        Finally
            Speeds.Clear()
        End Try
    End Sub

    <Fact>
    Public Sub Parts_follow_the_size()
        Dim w As New Work(), at As New List(Of Double)
        w.ForEachPart(3, Sub(i) at.Add(w.PartNow.UpTo - w.PartNow.From), Function(i) If(i = 0, 800000000L, 100000000L))
        Assert.InRange(at(0), 79.9, 80.1) : Assert.Equal(100.0, at.Sum(), 6)
    End Sub

    ''' <summary>
    ''' TIME_SETS = folders (;) of real files, TIME_JOBS = "7z:4;zip:2" …: packs and unpacks each and writes what the window
    ''' would have shown next to what was true. TIME_KNOWN = a file with the times learned so far, read and written.
    ''' </summary>
    <Fact>
    Public Sub How_right_the_time_is()
        Dim sets = Environment.GetEnvironmentVariable("TIME_SETS"), jobs = If(Environment.GetEnvironmentVariable("TIME_JOBS"), "7z:4"), known = If(Environment.GetEnvironmentVariable("TIME_KNOWN"), "")
        If sets Is Nothing Then Return
        Seven.Exe = Environment.GetEnvironmentVariable("SEVEN_EXE") : Toolbox.Root = If(Environment.GetEnvironmentVariable("TOOLS_ROOT"), "")
        Dim setup = Environment.GetEnvironmentVariable("RAR_SETUP"), home = Path.Combine(Path.GetTempPath(), "omni-time-rar")
        If setup <> "" AndAlso jobs.Contains("rar") Then RarTool.Home = home : RarTool.Installed = False : RarTool.Add(New Work(), setup)
        If known <> "" AndAlso File.Exists(known) Then Speeds.Load(File.ReadAllText(known))
        Dim dir = Path.Combine(Path.GetTempPath(), "omni-time"), all As New List(Of Double), log = If(Environment.GetEnvironmentVariable("TIME_OUT"), Path.Combine(Path.GetTempPath(), "time.txt"))
        File.WriteAllText(log, "")
        For Each j In jobs.Split(";"c)
            For Each s In sets.Split(";"c)
                Directory.CreateDirectory(dir)
                Dim id = j.Split(":"c)(0), target = Path.Combine(dir, "x" & Formats.ById(id).Ext), made = ""
                For Each un In {False, True}
                    Dim w As New Work(), t As New TimeLeft(), seen As New List(Of (At As Double, P As Double, Left1 As Double))
                    Dim size = 0L
                    Dim clock = Diagnostics.Stopwatch.StartNew()
                    Dim job = Threading.Tasks.Task.Run(Sub()
                                                           If un Then
                                                               Archive.Open(w, made).Extract(w, Path.Combine(dir, "out"), ExtractPlace.Here, Overwrite.Replace)
                                                           Else
                                                               made = Packer.Create(w, New PackRequest With {.Sources = New List(Of String) From {s}, .FormatId = id, .Level = Integer.Parse(j.Split(":"c)(1)), .Target = target})(0)
                                                           End If
                                                       End Sub)
                    While Not job.Wait(60)
                        Dim at = clock.Elapsed.TotalSeconds : seen.Add((at, w.Percent, t.Ask(at, w.Percent, w.LeftByPart())))
                    End While
                    Dim total = clock.Elapsed.TotalSeconds, line = $"{j,-10} {Path.GetFileName(s),-8} {If(un, "unpack", "pack  ")} {total,6:0.0} s "
                    For Each m In {0.05, 0.1, 0.25, 0.5, 0.75, 0.9}
                        Dim x = seen.LastOrDefault(Function(v) v.At <= m * total), rest = total * (1 - m)
                        line &= If(x.At = 0 OrElse x.Left1 < 0, "      ?", $"{(x.Left1 / rest - 1) * 100,6:+0;-0}%")
                        If x.At > 0 AndAlso x.Left1 >= 0 AndAlso total > 3 Then all.Add(Math.Abs(x.Left1 - rest) / total)
                    Next
                    File.AppendAllText(log, line & vbLf)
                Next
                If id = "omni" Then File.AppendAllText(log, "engine: " & String.Join("; ", OmniEngine.Speeds.Split(vbLf)) & vbLf)
                Directory.Delete(dir, True)
            Next
        Next
        If all.Count > 0 Then File.AppendAllText(log, $"mean distance from the truth: {all.Average() * 100:0.0} % of the whole time" & vbLf)
        If known <> "" Then File.WriteAllText(known, Speeds.Save())
    End Sub
End Class
