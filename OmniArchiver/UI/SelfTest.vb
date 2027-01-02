Imports System.Drawing
Imports System.IO
Imports System.Threading.Tasks
Imports System.Windows.Forms

''' <summary>--selftest: goes through the pages with made-up files and waits at each, so that pictures can be taken.</summary>
Public Module SelfTest
    Public Property Running As Boolean
    ''' <summary>What the progress window would have shown, and waited for a click.</summary>
    Public ReadOnly Errors As New List(Of String)
    Public Async Function Run(f As MainForm, out As String) As Task
        Dim log As New List(Of String), bad = 0, root = Path.Combine(Path.GetTempPath(), "OmniArchiver-selftest")
        Dim check = Sub(what As String, ok As Boolean)
                        log.Add(If(ok, "ok    ", "FAIL  ") & what & If(Errors.Count = 0, "", "  [" & String.Join("; ", Errors) & "]")) : Errors.Clear()
                        If Not ok Then bad += 1
                        File.WriteAllLines(Path.Combine(out, "steps.txt"), log)   ' where it was, if it ever gets stuck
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
            Running = True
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
            Dim packing = DirectCast(Find(f, GetType(PackPage))(0), PackPage)
            packing.Choose("omni") : Await shot("18-omni-pack", f)
            packing.Choose("7z")
            Dim own = trip & ".omni"
            check("omni", ProgressForm.Run(f, "", Sub(w) Packer.Create(w, New PackRequest With {.Sources = New List(Of String) From {photos, Path.Combine(trip, T("Έξοδα.csv", "Costs.csv")), Path.Combine(trip, T("Πρόγραμμα.txt", "Plan.txt"))}, .FormatId = "omni", .Level = 1, .Recovery = 5, .Target = own, .Test = True})))
            check("opens omni", f.OpenArchive(own)) : Await shot("19-omni-archive", f)
            Dim hurt = Path.Combine(root, "hurt.omni"), bytes1 = File.ReadAllBytes(own)
            For i = 90000 To 99000 : bytes1(i) = CByte(bytes1(i) Xor 255) : Next
            File.WriteAllBytes(hurt, bytes1)
            DirectCast(Find(f, GetType(ToolsPage))(0), ToolsPage).MendFile(hurt)
            check("repairs omni", Directory.GetFiles(root, "hurt (*.omni").Length = 1 AndAlso File.ReadAllBytes(Directory.GetFiles(root, "hurt (*.omni")(0)).SequenceEqual(File.ReadAllBytes(own)))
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
            pose("22-rar-setup", New RarDialog())
            packing.Choose("sfx") : f.Go("pack") : Await shot("23-exe-pack", f) : packing.Choose("7z")
            Dim sample As New RarOptions With {.Folder = T("Το πρόγραμμά μου", "My program"), .Place = 0, .RunAfter = "setup.exe", .Title = T("Το πρόγραμμά μου 1.0", "My program 1.0"), .Message = T("Ευχαριστώ που το κατέβασες.", "Thank you for downloading it."), .Replace = 1}
            sample.Shortcuts.Add(New RarShortcut With {.File = "program.exe", .Name = T("Το πρόγραμμά μου", "My program")})
            For i = 0 To 10
                Dim at = i, d As New RarOptionsDialog(sample, True)
                check("options page " & i, d.PageCount = 11 AndAlso d.Result.Script() = sample.Script())
                d.GoTo1(at) : pose("24-exe-options-" & i.ToString("00"), d)
            Next
            pose("25-rar-options", New RarOptionsDialog(New RarOptions With {.Recovery = 5}, False))
            Dim quick1 As New QuickDialog()
            quick1.Choose("omni") : pose("20-omni-quick", quick1)
            pose("21-omni-comment", New CommentDialog(Path.GetFileName(own), T("Διακοπές του 2026." & vbCrLf & "Οι φωτογραφίες είναι όλες εδώ.", "Holidays of 2026." & vbCrLf & "All the photos are here.")))
            For Each id In {"zpaq", "arc", "pea", "lpaq8"}
                Dim kind = id, made = ""
                check(id, ProgressForm.Run(f, "", Sub(w) made = Packer.Create(w, New PackRequest With {.Sources = New List(Of String) From {Path.Combine(trip, T("Πρόγραμμα.txt", "Plan.txt"))}, .FormatId = kind, .Level = 1, .Target = trip & Formats.ById(kind).Ext, .Test = True})(0)) AndAlso f.OpenArchive(made))
            Next
            ' one window while it works: minimize, the question at X, and a job that ends while the question is open
            Dim hold As New Threading.ManualResetEventSlim(False)
            Dim slow As Action(Of Work) = Sub(w)
                                              w.Stage = T("Συμπίεση", "Compressing") : w.FileName = T("Φωτογραφίες\IMG_20260711.jpg", "Photos\IMG_20260711.jpg")
                                              For i = 0 To 5000
                                                  w.Breathe() : w.Report(If(i < 10, 0, Math.Min(64, 20 + i / 10)))
                                                  If hold.Wait(100) Then Exit For
                                              Next
                                          End Sub
            Dim press = Async Function(yes As DialogResult, picture As String) As Task
                            Dim p = Application.OpenForms.OfType(Of ProgressForm)().First()
                            p.BeginInvoke(Sub() p.Close())
                            Await Task.Delay(600)
                            Dim q = Application.OpenForms.OfType(Of Notice)().FirstOrDefault()
                            check("asks before it stops", q IsNot Nothing)
                            If picture <> "" Then Await shot(picture, q)
                            If yes = DialogResult.None Then hold.Set() Else q.DialogResult = yes
                            Await Task.Delay(500)
                        End Function
            Dim play = Async Sub()
                           Await Task.Delay(4500)
                           Dim p = Application.OpenForms.OfType(Of ProgressForm)().First()
                           check("the main window is away", Not f.Visible AndAlso p.Visible AndAlso p.MinimizeBox AndAlso p.ShowInTaskbar)
                           Await shot("15-progress", p)
                           p.WindowState = FormWindowState.Minimized : Await Task.Delay(1000)
                           check("minimized", p.WindowState = FormWindowState.Minimized AndAlso Not f.Visible)
                           Using b As New Bitmap(Screen.PrimaryScreen.Bounds.Width, Screen.PrimaryScreen.Bounds.Height)
                               Using g = Graphics.FromImage(b) : g.CopyFromScreen(Point.Empty, Point.Empty, b.Size) : End Using
                               b.Save(Path.Combine(out, "16-minimized.png"))
                           End Using
                           Await press(DialogResult.Cancel, "17-stop")
                           check("goes on after no", p.Visible AndAlso p.WindowState = FormWindowState.Normal AndAlso Not f.Visible)
                           Await press(DialogResult.OK, "")
                       End Sub
            play()
            check("stopped", Not ProgressForm.Run(f, T("Συμπίεση", "Compressing"), slow, True) AndAlso f.Visible)
            Dim late = Async Sub()
                           Await Task.Delay(1500)
                           Await press(DialogResult.None, "")
                       End Sub
            late()
            check("ends while it asks", ProgressForm.Run(f, "", slow, True) AndAlso f.Visible AndAlso Application.OpenForms.OfType(Of Notice)().Count() = 0)
            hold.Reset()
            Dim small = Async Sub()
                            Await Task.Delay(1500)
                            Application.OpenForms.OfType(Of ProgressForm)().First().WindowState = FormWindowState.Minimized
                            Await Task.Delay(500) : hold.Set()
                        End Sub
            small()
            check("ends minimized", ProgressForm.Run(f, "", slow, True) AndAlso f.Visible AndAlso f.WindowState = FormWindowState.Minimized)
            f.WindowState = FormWindowState.Normal : Await Task.Delay(500)
            check("comes back", f.Visible AndAlso f.Width > 800)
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
