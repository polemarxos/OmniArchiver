Imports System.Drawing
Imports System.IO
Imports System.Threading.Tasks
Imports System.Windows.Forms

''' <summary>--selftest: goes through the pages with made-up files and waits at each, so that pictures can be taken.</summary>
Public Module SelfTest
    Public Async Function Run(f As MainForm, out As String) As Task
        Dim log As New List(Of String), bad = 0, root = Path.Combine(Path.GetTempPath(), "OmniArchiver-selftest")
        Dim check = Sub(what As String, ok As Boolean)
                        log.Add(If(ok, "ok    ", "FAIL  ") & what)
                        If Not ok Then bad += 1
                    End Sub
        Dim shot = Async Function(name As String, w As Form) As Task
                       w.Refresh()
                       Await Task.Delay(700)
                       If w.IsDisposed Then Return
                       Using b As New Bitmap(w.Width, w.Height)
                           Using g = Graphics.FromImage(b) : g.CopyFromScreen(w.Location, Point.Empty, w.Size) : End Using
                           b.Save(Path.Combine(out, name & ".png"))
                       End Using
                   End Function
        ' a dialog blocks this method, so its picture is taken by a timer and then it is closed
        Dim pose = Sub(name As String, d As Form)
                       AddHandler d.Shown, Async Sub()
                                               Await shot(name, d)
                                               d.Close()
                                           End Sub
                       d.ShowDialog(f)
                       d.Dispose()
                   End Sub
        Try
            Directory.CreateDirectory(out)
            Temp.Remove(root)
            Dim trip = Path.Combine(root, T("Ταξίδι στη Νάξο", "Trip to Naxos")), photos = Path.Combine(trip, T("Φωτογραφίες", "Photos"))
            Directory.CreateDirectory(photos)
            Dim rnd As New Random(4), noise(420000) As Byte
            For i = 1 To 9
                rnd.NextBytes(noise)
                File.WriteAllBytes(Path.Combine(photos, "IMG_20260" & (710 + i) & ".jpg"), noise.Take(180000 + i * 23000).ToArray())
            Next
            File.WriteAllLines(Path.Combine(trip, T("Έξοδα.csv", "Costs.csv")), Enumerable.Range(1, 60000).Select(Function(n) n & ";" & n * 7 & ";euro"))
            File.WriteAllText(Path.Combine(trip, T("Πρόγραμμα.txt", "Plan.txt")), "Chora, Apeiranthos")
            File.Copy(Path.Combine(trip, T("Έξοδα.csv", "Costs.csv")), Path.Combine(photos, "copy.csv"))
            Dim zip = trip & ".zip", locked = trip & ".7z"
            check("zip", ProgressForm.Run(f, "", Sub(w) Packer.Create(w, New PackRequest With {.Sources = New List(Of String) From {photos, Path.Combine(trip, T("Έξοδα.csv", "Costs.csv")), Path.Combine(trip, T("Πρόγραμμα.txt", "Plan.txt"))}, .Target = zip})))
            check("7z with password", ProgressForm.Run(f, "", Sub(w) Packer.Create(w, New PackRequest With {.Sources = New List(Of String) From {trip}, .FormatId = "7z", .Password = "abc 123", .Target = locked, .Test = True})))
            check("sfx", ProgressForm.Run(f, "", Sub(w) Packer.Create(w, New PackRequest With {.Sources = New List(Of String) From {trip}, .FormatId = "sfx", .Target = trip & ".exe", .Test = True})) AndAlso File.ReadAllBytes(trip & ".exe").Take(2).SequenceEqual({CByte(77), CByte(90)}))
            Vault.All.Add(New Secret With {.Name = Path.GetFileName(locked), .Password = "abc 123"})
            check("opens with the saved password", f.OpenArchive(locked))
            check("opens", f.OpenArchive(zip))
            Dim grid1 = Find(f, GetType(Grid)).First(Function(g) g.Visible)
            DirectCast(grid1, Grid).Rows(1).Selected = True : DirectCast(grid1, Grid).Rows(2).Selected = True
            Await shot("2-archive", f)
            f.Prefs.OpenFolder = False
            DirectCast(Find(f, GetType(ArchivePage))(0), ArchivePage).ExtractAll()
            check("extracts", Directory.Exists(Path.Combine(root, T("Ταξίδι στη Νάξο (2)", "Trip to Naxos (2)"))))
            f.Go("home") : Await shot("1-home", f)
            f.PackFiles({photos, Path.Combine(trip, T("Έξοδα.csv", "Costs.csv")), Path.Combine(trip, T("Πρόγραμμα.txt", "Plan.txt"))}) : Await Task.Delay(400)
            Await shot("3-pack", f)
            For Each p In {("tools", "4-tools"), ("keys", "5-passwords"), ("settings", "6-settings")}
                f.Go(p.Item1) : Await shot(p.Item2, f)
            Next
            pose("7-password", New PasswordDialog(Path.GetFileName(locked), True))
            pose("8-exists", New OverwriteDialog(12, "IMG_20260711.jpg"))
            pose("9-convert", New ConvertDialog({zip}))
            pose("10-split", New SplitDialog(zip))
            Dim sums As List(Of (Name As String, Value As String)) = Nothing, twins As List(Of List(Of FileInfo)) = Nothing
            ProgressForm.Run(f, "", Sub(w)
                                        sums = FileTools.Hashes(w, zip) : twins = FileTools.Duplicates(w, trip)
                                    End Sub)
            check("duplicates", twins.Count = 1)
            pose("11-hash", New HashDialog(zip, sums))
            pose("12-duplicates", New DuplicatesForm(twins))
            pose("14-quick", New QuickDialog())
            For Each id In {"zpaq", "arc", "pea", "lpaq8"}
                Dim kind = id, made = ""
                check(id, ProgressForm.Run(f, "", Sub(w) made = Packer.Create(w, New PackRequest With {.Sources = New List(Of String) From {Path.Combine(trip, T("Πρόγραμμα.txt", "Plan.txt"))}, .FormatId = kind, .Level = 1, .Target = trip & Formats.ById(kind).Ext, .Test = True})(0)) AndAlso f.OpenArchive(made))
            Next
            pose("13-extract", New ExtractDialog({zip, locked}))
            Trash.Send({trip & ".exe"})
            check("recycle bin", Not File.Exists(trip & ".exe"))
        Catch ex As Exception
            check(ex.ToString(), False)
        End Try
        Temp.Remove(root)
        File.WriteAllLines(Path.Combine(out, "selftest.txt"), log.Append(If(bad = 0, "ALL OK", bad & " FAILED")))
        Environment.ExitCode = If(bad = 0, 0, 1)
        f.Close()
    End Function

    Private Function Find(c As Control, kind As Type) As List(Of Control)
        Dim l As New List(Of Control)
        For Each x As Control In c.Controls
            If kind.IsInstanceOfType(x) Then l.Add(x)
            l.AddRange(Find(x, kind))
        Next
        Return l
    End Function
End Module
