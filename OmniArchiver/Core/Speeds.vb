Imports System.Globalization
Imports System.IO

''' <summary>What is being packed or unpacked, as far as it matters for the time: how much, how many files, and of what kind.</summary>
Public Class Load1
    Public Const Kinds As Integer = 7
    Public Property Bytes As Long
    Public Property Files As Integer
    ''' <summary>Share of each kind, together 1: JPG, packed like ZIP, packed otherwise, text, programs, pictures and sound without compression, the rest.</summary>
    Public ReadOnly Property Share As Double() = New Double(Kinds - 1) {}
    Private ReadOnly _sum As Double() = New Double(Kinds - 1) {}

    Private Shared ReadOnly _kind As Dictionary(Of String, Integer) = Lists()
    Private Shared Function Lists() As Dictionary(Of String, Integer)
        Dim all As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase), i = 0
        For Each s In {"jpg jpeg jpe",
                       "zip docx xlsx pptx odt ods odp epub jar apk msix appx whl crx xpi cbz gz tgz png pdf",
                       "heic heif avif webp gif mp3 m4a aac ogg opus flac wma ape mp4 m4v mkv avi mov wmv webm mpg mpeg ts vob 3gp 7z rar bz2 xz zst br lz4 cab arj lzh ace arc zpaq pea omni cbr msi iso img vhdx dmg",
                       "txt csv tsv log md rtf htm html xhtml xml json yaml yml ini cfg conf inf reg js css scss c h cpp hpp cc cs vb java kt py rb php go rs swift sh bat cmd ps1 sql tex srt vtt ass svg po resx vbproj csproj sln",
                       "exe dll sys ocx so dylib lib a o obj pyd node com scr drv pdb bin",
                       "bmp tif tiff wav aif aiff raw dng cr2 nef arw psd ppm pgm tga"}
            For Each e In s.Split(" "c) : all.TryAdd("." & e, i) : Next
            i += 1
        Next
        Return all
    End Function

    Public Sub Add(name As String, size As Long)
        Dim k = 0
        If Not _kind.TryGetValue(Path.GetExtension(name), k) Then k = Kinds - 1
        Bytes += size : Files += 1 : _sum(k) += size
    End Sub
    Private Function Done() As Load1
        For i = 0 To Kinds - 1 : Share(i) = If(Bytes > 0, _sum(i) / Bytes, 0) : Next
        Return Me
    End Function

    Public Shared Function Of1(items As IEnumerable(Of (Name As String, Size As Long))) As Load1
        Dim r As New Load1()
        For Each i In items : r.Add(i.Name, i.Size) : Next
        Return r.Done()
    End Function

    ''' <summary>Looks at the files on the disk. Nothing = too many to look at first; then the time comes from the speed alone.</summary>
    Public Shared Function OfDisk(w As Work, sources As IEnumerable(Of String)) As Load1
        Dim r As New Load1(), clock = Diagnostics.Stopwatch.StartNew()
        Dim how As New EnumerationOptions With {.RecurseSubdirectories = True, .IgnoreInaccessible = True, .AttributesToSkip = FileAttributes.ReparsePoint}
        Try
            For Each s In sources
                If File.Exists(s) Then r.Add(s, New FileInfo(s).Length) : Continue For
                For Each f In New DirectoryInfo(s).EnumerateFiles("*", how)
                    r.Add(f.Name, f.Length)
                    If r.Files Mod 256 = 0 Then
                        w.Breathe()
                        If clock.ElapsedMilliseconds > 5000 Then Return Nothing
                    End If
                Next
            Next
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            Return Nothing
        End Try
        Return r.Done()
    End Function
End Class

''' <summary>
''' How long earlier jobs took on this computer, and how their percent ran against the clock: the tools' percent is no clock,
''' it rushes through some files and crawls through others. Holds no names, only sizes, kinds and times.
''' </summary>
Public Module Speeds
    Public Const Points As Integer = 20
    Private Const Most As Integer = 16
    Private Class Entry
        Public Key As String = "", Bytes As Long, Files As Integer, Share As Double() = {}, Seconds As Double
        ''' <summary>Percent / 100 shown when 1/20, 2/20 … 19/20 of the time was gone.</summary>
        Public Curve As Double() = {}
    End Class
    Private ReadOnly _all As New List(Of Entry)
    Public Event Changed()

    ''' <summary>How different two jobs are; 0 = the same.</summary>
    Private Function Far(e As Entry, d As Load1) As Double
        Dim s = Math.Abs(Math.Log2((e.Bytes + 100000.0) / (d.Bytes + 100000.0))) * 0.15 + Math.Abs(Math.Log2((e.Files + 1.0) / (d.Files + 1.0))) * 0.05
        For i = 0 To Load1.Kinds - 1 : s += Math.Abs(e.Share(i) - d.Share(i)) * 0.5 : Next
        Return s
    End Function

    ''' <summary>Seconds this will take and its curve, from the jobs most like it. Seconds = -1: nothing like it is known.</summary>
    Public Function Expect(key As String, d As Load1) As (Seconds As Double, Curve As Double(), Sure As Double)
        If d Is Nothing OrElse d.Bytes <= 0 Then Return (-1, Nothing, 0)
        SyncLock _all
            Dim sum = 0.0, speed = 0.0, c(Points) As Double, near = Double.MaxValue
            For Each e In _all
                If e.Key <> key Then Continue For
                Dim f = Far(e, d)
                If f > 0.8 Then Continue For
                Dim g = 1 / ((f + 0.03) * (f + 0.03))
                near = Math.Min(near, f) : sum += g : speed += g * Math.Log(e.Seconds / e.Bytes)
                For i = 1 To Points - 1 : c(i) += g * e.Curve(i - 1) : Next
            Next
            If sum = 0 Then Return (-1, Nothing, 0)
            For i = 1 To Points - 1 : c(i) /= sum : Next
            c(Points) = 1
            Return (Math.Exp(speed / sum) * d.Bytes, c, 1 / (1 + near * 4))
        End SyncLock
    End Function

    Friend Sub Learn(key As String, d As Load1, seconds As Double, curve As Double())
        Dim n As New Entry With {.Key = key, .Bytes = d.Bytes, .Files = d.Files, .Share = d.Share, .Seconds = seconds, .Curve = curve}
        SyncLock _all
            Dim same = _all.Where(Function(e) e.Key = key).ToList()
            Dim twin = same.Where(Function(e) Far(e, d) < 0.04).ToList()
            For Each e In twin : _all.Remove(e) : Next
            If same.Count - twin.Count >= Most Then _all.Remove(same.First(Function(e) Not twin.Contains(e)))
            _all.Add(n)
        End SyncLock
        RaiseEvent Changed()
    End Sub

    Public Sub Clear()
        SyncLock _all : _all.Clear() : End SyncLock
    End Sub

    Public Function Save() As String
        Dim num = Function(v As Double) v.ToString("0.####", CultureInfo.InvariantCulture)
        SyncLock _all
            Return String.Join(vbLf, _all.Select(Function(e) String.Join("|", {e.Key, e.Bytes.ToString(CultureInfo.InvariantCulture), e.Files.ToString(CultureInfo.InvariantCulture), num(e.Seconds), String.Join(" ", e.Share.Select(num)), String.Join(" ", e.Curve.Select(num))})))
        End SyncLock
    End Function

    ''' <summary>Lines that make no sense are passed over.</summary>
    Public Sub Load(text As String)
        Dim num = Function(s As String) Double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture)
        Dim good As New List(Of Entry)
        For Each l In text.Split({vbCr, vbLf}, StringSplitOptions.RemoveEmptyEntries).Take(2000)
            Try
                Dim p = l.Split("|"c)
                If p.Length <> 6 Then Continue For
                Dim e As New Entry With {.Key = p(0), .Bytes = CLng(num(p(1))), .Files = CInt(num(p(2))), .Seconds = num(p(3)), .Share = p(4).Split(" "c).Select(num).ToArray(), .Curve = p(5).Split(" "c).Select(num).ToArray()}
                If e.Bytes > 0 AndAlso e.Files > 0 AndAlso e.Seconds > 0 AndAlso e.Seconds < 10000000 AndAlso e.Share.Length = Load1.Kinds AndAlso e.Curve.Length = Points - 1 AndAlso e.Share.Concat(e.Curve).All(Function(v) v >= 0 AndAlso v <= 1) Then good.Add(e)
            Catch ex As Exception When TypeOf ex Is FormatException OrElse TypeOf ex Is OverflowException
            End Try
        Next
        SyncLock _all : _all.Clear() : _all.AddRange(good) : End SyncLock
    End Sub
End Module

''' <summary>One step on its way: what is expected of it, and what it has shown so far.</summary>
Public Class Course
    Public ReadOnly Property From As Double
    Public ReadOnly Property Span As Double
    ''' <summary>1 = the same was done before, near 0 = only something far from it.</summary>
    Public ReadOnly Property Sure As Double
    Private ReadOnly _key As String, _load As Load1, _clock As Func(Of Double), _start As Double
    Private ReadOnly _seconds As Double, _curve As Double()
    Private ReadOnly _seen As New List(Of (At As Double, P As Double))

    Public Sub New(key As String, d As Load1, from As Double, span As Double, clock As Func(Of Double))
        _key = key : _load = d : Me.From = from : Me.Span = span : _clock = clock : _start = clock()
        Dim x = Speeds.Expect(key, d)
        _seconds = x.Seconds : _curve = x.Curve : Sure = x.Sure
    End Sub

    ''' <summary>p = percent of this step.</summary>
    Public Sub Saw(p As Double)
        SyncLock _seen
            ' some tools say 100 % and go on for a while
            If p < 99.95 AndAlso p > If(_seen.Count = 0, 0, _seen(_seen.Count - 1).P) + 0.2 Then _seen.Add((_clock() - _start, p))
        End SyncLock
    End Sub

    ''' <summary>Seconds left of this step, -1 = not known from earlier jobs.</summary>
    Public Function Left() As Double
        If _seconds < 0 Then Return -1
        Dim now = _clock() - _start, last = (At:=0.0, P:=0.0)
        SyncLock _seen
            If _seen.Count > 0 Then last = _seen(_seen.Count - 1)
        End SyncLock
        ' the part of the time that was gone when an earlier job first came as far as this. Some tools rush to 99 % and stay there
        ' (then the percent fits many moments, and the one nearest to the clock counts)
        Dim share = last.P / 100, x = 0.0
        If share > 0 Then x = Math.Clamp(last.At / _seconds, Moment(share - 0.005), Moment(share + 0.005))
        ' first what the earlier jobs say, then more and more what this one shows
        Dim all = _seconds
        If x > 0.01 Then
            Dim trust = Math.Min(1, x / (0.1 + 0.5 * Sure))
            all = Math.Exp(Math.Log(_seconds) * (1 - trust) + Math.Log(last.At / x) * trust)
        End If
        ' a step that is late is not over: something is always left
        Return Math.Max(all * (1 - x) - (now - last.At), Math.Min(all * (1 - x), now) * 0.1)
    End Function

    Private Function Moment(share As Double) As Double
        If share <= 0 Then Return 0
        Dim i = 0
        While i < Speeds.Points - 1 AndAlso _curve(i + 1) < share : i += 1 : End While
        Return Math.Min(1, (i + If(_curve(i + 1) > _curve(i), (share - _curve(i)) / (_curve(i + 1) - _curve(i)), 0)) / Speeds.Points)
    End Function

    Public Sub Finished()
        Dim total = _clock() - _start
        If total < 0.5 OrElse _load Is Nothing OrElse _load.Bytes <= 0 OrElse _load.Files <= 0 Then Return
        Dim c(Speeds.Points - 2) As Double
        SyncLock _seen
            Dim pts = {(At:=0.0, P:=0.0)}.Concat(_seen).ToList(), k = 0
            For i = 1 To Speeds.Points - 1
                Dim at = total * i / Speeds.Points
                While k < pts.Count - 1 AndAlso pts(k + 1).At <= at : k += 1 : End While
                ' between two steps of the percent; after the last one it stands still
                Dim p = pts(k).P
                If k < pts.Count - 1 Then p += (pts(k + 1).P - p) * (at - pts(k).At) / Math.Max(0.001, pts(k + 1).At - pts(k).At)
                c(i - 1) = Math.Clamp(p / 100, 0, 1)
            Next
        End SyncLock
        ' the engine of .omni learns too: what it called 30 % while it knew nothing is another 30 % next time, and then close to the clock
        If _key.Contains("omni") AndAlso Sure < 0.5 Then
            For i = 0 To c.Length - 1 : c(i) = (i + 1) / Speeds.Points : Next
        End If
        Speeds.Learn(_key, _load, total, c)
    End Sub
End Class
