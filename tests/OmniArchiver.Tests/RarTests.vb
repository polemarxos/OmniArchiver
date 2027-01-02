Imports System.IO
Imports Xunit

''' <summary>RAR is not free, so the tests with the real one only run where RAR_SETUP names WinRAR's setup file.</summary>
Public Class RarTests
    Implements IDisposable
    Private ReadOnly _dir As String = Path.Combine(Path.GetTempPath(), "omni-rar-" & Guid.NewGuid().ToString("N"))

    Public Sub New()
        Directory.CreateDirectory(_dir)
        Dim exe = Environment.GetEnvironmentVariable("SEVEN_EXE"), root = Environment.GetEnvironmentVariable("TOOLS_ROOT")
        If exe <> "" Then Seven.Exe = exe
        If root <> "" Then Toolbox.Root = root
        RarTool.Home = Path.Combine(_dir, "rar") : RarTool.Installed = False
    End Sub
    Public Sub Dispose() Implements IDisposable.Dispose
        RarTool.Home = "" : RarTool.Installed = True
        Temp.Remove(_dir)
    End Sub
    Private Shared Function Setup() As String
        Dim f = Environment.GetEnvironmentVariable("RAR_SETUP")
        Return If(OperatingSystem.IsWindows() AndAlso f <> "" AndAlso File.Exists(f), f, "")
    End Function

    <Fact>
    Public Sub The_script_says_what_was_chosen()
        Assert.Equal("", New RarOptions().Script())
        Dim o As New RarOptions With {.Place = 1, .Folder = "\Calc", .KeepFolder = True, .RunAfter = "setup.exe" & vbCrLf & vbCrLf & """my tool.exe"" /q", .RunBefore = "old.exe", .Wait = True, .CodeShift = "-1000",
            .Silent = 2, .Replace = 1, .Update = "U", .Title = "My" & vbLf & "title", .Message = "one" & vbCrLf & "} two", .DoneTitle = "Done", .DoneMessage = "ok", .LicenceTitle = "Terms", .Licence = "be nice", .Delete = "a.txt" & vbLf & "b.txt"}
        o.Shortcuts.Add(New RarShortcut With {.Kind = "P", .File = "bin\a.exe", .Name = "Name, with comma", .About = "say ""hi"""})
        Dim want = {";The comment below contains SFX script commands", "", "Path=.\Calc", "SavePath", "Setup=setup.exe", "Setup=""my tool.exe"" /q", "Presetup=old.exe", "SetupCode=-1000", "Silent=2", "Overwrite=1", "Update=U", "Title=My title",
            "Text", "{", "one", " } two", "}", "TextDone=Done", "{", "ok", "}", "License=Terms", "{", "be nice", "}", "Delete=a.txt", "Delete=b.txt", "Shortcut=P,bin\a.exe,,""say """"hi"""""",""Name, with comma""", ""}
        Assert.Equal(String.Join(vbCrLf, want), o.Script())
        Assert.Contains("TempMode=@set:user,Start‚ now?,T", New RarOptions With {.Temporary = True, .OnlyThisUser = True, .Question = "Start, now?", .QuestionTitle = "T", .RunAfter = "a.exe"}.Script())
        Assert.Contains("Path=Calc", New RarOptions With {.Place = 0, .Folder = "Calc"}.Script()) : Assert.Contains("Path=C:\Calc", New RarOptions With {.Place = 2, .Folder = "C:\Calc"}.Script())
        Assert.Equal(o.Script(), o.Copy().Script())
    End Sub

    <Fact>
    Public Sub What_cannot_work_is_said()
        Assert.Equal("", New RarOptions().Problem())
        For Each bad In {New RarOptions With {.Place = 2, .Folder = "Calc"}, New RarOptions With {.Place = 0, .Folder = "C:\Calc"}, New RarOptions With {.Temporary = True}, New RarOptions With {.Wait = True, .CodeShift = "x"}, New RarOptions With {.Icon = Path.Combine(_dir, "none.ico")}}
            Assert.NotEqual("", bad.Problem())
        Next
    End Sub

    <Fact>
    Public Sub Without_RAR_it_is_not_offered()
        Assert.False(RarTool.Ready()) : Assert.DoesNotContain(Formats.Creatable(), Function(f) f.Id.StartsWith("rar", StringComparison.Ordinal))
        Dim odd = Path.Combine(_dir, "other.exe")
        File.Copy(If(OperatingSystem.IsWindows(), Environment.ProcessPath, GetType(RarTests).Assembly.Location), odd)
        Assert.Throws(Of UserException)(Sub() RarTool.Add(New Work(), odd))
        Assert.False(RarTool.Ready())
    End Sub

    <Fact>
    Public Sub With_the_real_RAR()
        If Setup() = "" Then Return
        RarTool.Add(New Work(), Setup())
        Assert.True(RarTool.Ready()) : Assert.True(RarTool.CanMakeExe()) : Assert.False(RarTool.IsInstalled()) : Assert.NotEqual("", RarTool.Beside("WinRAR.exe"))
        Console.WriteLine("RAR " & RarTool.Version())
        Dim src = Path.Combine(_dir, "Τα αρχεία"), r As New Random(3), noise(900000) As Byte
        Directory.CreateDirectory(Path.Combine(src, "μέσα")) : r.NextBytes(noise)
        File.WriteAllBytes(Path.Combine(src, "noise.bin"), noise) : File.WriteAllText(Path.Combine(src, "μέσα", "γεια.txt"), "γεια")
        Dim back = Sub(folder As String)
                       Assert.Equal(noise, File.ReadAllBytes(Path.Combine(folder, "Τα αρχεία", "noise.bin"))) : Assert.Equal("γεια", File.ReadAllText(Path.Combine(folder, "Τα αρχεία", "μέσα", "γεια.txt")))
                   End Sub
        ' an archive with everything switched on
        Dim all As New RarOptions With {.Solid = True, .Recovery = 5, .Dictionary = "32m", .SameOnce = True, .Blake = True, .Lock = True}
        Dim make = Function(id As String, name As String, o As RarOptions, password As String, volume As Long) Packer.Create(New Work(), New PackRequest With {.FormatId = id, .Level = 2, .Sources = New List(Of String) From {src}, .Target = Path.Combine(_dir, name), .Rar = o, .Password = password, .VolumeBytes = volume, .Test = True})
        Dim a = Archive.Open(New Work(), make("rar", "a.rar", all, "pass 1", 0)(0), "pass 1")
        a.Extract(New Work(), Path.Combine(_dir, "a"), ExtractPlace.Here, Overwrite.Replace) : back(Path.Combine(_dir, "a"))
        ' a program of its own, with icon and logo; it really runs
        Dim ico = Path.Combine(_dir, "i.ico"), logo = Path.Combine(_dir, "l.png")
        File.WriteAllBytes(ico, System.Convert.FromBase64String("AAABAAEAICAAAAAAIACMAAAAFgAAAIlQTkcNChoKAAAADUlIRFIAAAAgAAAAIAgGAAAAc3p69AAAAFNJREFUeF5j/NCj8Z9hAAHTANoNBqMOGA2B0RBgIZQN+YuvE1KCF3zs1cQrPxoFoyEwGgKjITAaAqMhMBoCAx4CBNsDhOpzSsGAh8CoA0ZDYDQEAKFgB45qzVC/AAAAAElFTkSuQmCC"))
        File.WriteAllBytes(logo, System.Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAF0AAAEuAgMAAACR3vaLAAAADFBMVEUUeG7////wjCgAAABICOWmAAABCklEQVR42u2UMQ7CMAxFf0PZMwAzR8kRWDgliJG5R2EvQycWKoWhjVs7UFUghkr/LXH96/zEigwQQgghhBCyFIoh3Aachi83zuP4RigCABxEWKWg+3m1u5mK5OXtVpt+XVshwATOntproRSh1ILPbuyMhYTONiYVO2MhsTMWUu2m234EsD4A8QygrqSiUP/66a2mhVKlyhkV/s1BvzT/KASdC//wWJhQ6Vz1D49GpeKMilal2l/Mo0o1o9e1HT+H0xyPJrtGL7TZaXshZt5pXtV7Ea7qHo21SEJrLZIQrYXMRDG5ml7d+/VpmxjNTkNLzl1Blc3dzuWSD2Q86v14thNCCCGEEELIAnkBFb0sVGu9JRgAAAAASUVORK5CYII="))
        Dim sfx = all.Copy()
        sfx.Title = "Δοκιμή" : sfx.Message = "Κείμενο" : sfx.Replace = 1 : sfx.Silent = 1 : sfx.Icon = ico : sfx.Logo = logo : sfx.Place = 2 : sfx.Folder = Path.Combine(_dir, "out")
        Dim exe = make("rarsfx", "b.exe", sfx, "", 0)(0), plain = Path.Combine(_dir, "rar", "Default.SFX")
        Dim start = File.ReadAllBytes(exe).AsSpan(0, CInt(New FileInfo(plain).Length)).ToArray()
        Assert.NotEqual(File.ReadAllBytes(plain), start) ' the icon is in it
        ' the pictures of WinRAR are gone: of its three PNGs none, only our two. Wine keeps the old ones too
        Dim pictures = Text.Encoding.Latin1.GetString(File.ReadAllBytes(exe)).Split(ChrW(&H89) & "PNG" & vbCrLf).Length - 1
        Console.WriteLine("pictures in the exe: " & pictures)
        If Environment.GetEnvironmentVariable("WINEPREFIX") = "" Then Assert.Equal(2, pictures)
        Using p = Process.Start(New ProcessStartInfo(exe) With {.UseShellExecute = False, .WorkingDirectory = _dir}) : Assert.True(p.WaitForExit(60000)) : Assert.Equal(0, p.ExitCode) : End Using
        back(Path.Combine(_dir, "out"))
        ' one to look at
        Dim sample = Environment.GetEnvironmentVariable("RAR_SAMPLE")
        If sample <> "" Then
            File.Copy(make("rarsfx", "s.exe", New RarOptions With {.Title = "Το πρόγραμμά μου 1.0", .Message = "Ευχαριστώ που το κατέβασες." & vbCrLf & vbCrLf & "Πάτησε «Εγκατάσταση» για να ξεκινήσει.", .Folder = "Το πρόγραμμά μου", .Place = 0, .RunAfter = "setup.exe", .Icon = ico, .Logo = logo}, "", 0)(0), sample, True)
        End If
        ' in pieces, locked, on the command line; and one that asks for the administrator
        Dim parts = make("rarsfx", "c.exe", New RarOptions With {.SfxModule = "WinCon.SFX"}, "abc", 300000)
        Assert.True(parts.Count > 2) : Assert.EndsWith(".part1.exe", parts(0))
        Dim admin = make("rarsfx", "d.exe", New RarOptions With {.Admin = True}, "", 0)(0)
        Assert.Contains("requireAdministrator", Text.Encoding.Latin1.GetString(File.ReadAllBytes(admin)))
        Assert.Empty(Directory.GetDirectories(_dir, "~omniarchiver-*"))
        RarTool.Remove() : Assert.False(RarTool.Ready())
    End Sub
End Class
