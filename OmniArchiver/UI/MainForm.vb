Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

Public Class MainForm
    Inherits ZoomForm
    Public ReadOnly Prefs As Settings
    Public Property RestartWanted As Boolean
    Private ReadOnly _pages As New Dictionary(Of String, Page), _nav As New Dictionary(Of String, Btn)
    Private ReadOnly _host As New Panel With {.Dock = DockStyle.Fill, .Margin = New Padding(0), .BackColor = Theme.Back}
    Private ReadOnly _note As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .AutoSize = True, .Visible = False, .Margin = New Padding(0), .Padding = New Padding(24, 9, 24, 9), .WrapContents = False, .BackColor = Theme.Selected}
    Private ReadOnly _noteText As Label = Theme.Txt("")
    Private ReadOnly _start As (Verb As String, Files As List(Of String))
    Private _at As String = ""
    Private WithEvents _hideNote As New Timer With {.Interval = 15000}

    Public Sub New(s As Settings, verb As String, files As List(Of String))
        Prefs = s : _start = (verb, files)
        Text = "OmniArchiver" : Icon = Program.AppIcon : Font = New Font("Segoe UI", 9.75F)
        AutoScaleDimensions = New SizeF(96, 96) : AutoScaleMode = AutoScaleMode.Dpi : StartPosition = FormStartPosition.CenterScreen
        ClientSize = New Size(1080, 720) : MinimumSize = New Size(900, 620) : BackColor = Theme.Back : ForeColor = Theme.Ink : KeyPreview = True
        Dim lay As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 2, .RowCount = 2, .Margin = New Padding(0)}
        lay.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 186)) : lay.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        lay.RowStyles.Add(New RowStyle(SizeType.Percent, 100)) : lay.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Dim rail As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .BackColor = Theme.Rail, .Padding = New Padding(10, 16, 10, 12), .Margin = New Padding(0)}
        Dim logo As New TableLayoutPanel With {.AutoSize = True, .ColumnCount = 2, .Margin = New Padding(4, 0, 0, 18), .BackColor = Color.Transparent}
        logo.Controls.Add(New PictureBox With {.Image = Program.Logo, .SizeMode = PictureBoxSizeMode.Zoom, .Size = New Size(34, 34), .Margin = New Padding(0, 0, 8, 0)})
        Dim title = Theme.Txt("OmniArchiver", 11.5F, True)
        title.Anchor = AnchorStyles.Left : title.Margin = New Padding(0) : logo.Controls.Add(title)
        rail.RowStyles.Add(New RowStyle(SizeType.AutoSize)) : rail.Controls.Add(logo)
        For Each n In {("home", "home", T("Αρχική", "Home")), ("archive", "box", T("Ανοιχτό αρχείο", "Open archive")), ("pack", "in", T("Συμπίεση", "Compress")), ("tools", "tools", T("Εργαλεία", "Tools")), ("keys", "key", T("Κωδικοί", "Passwords")), ("", "", ""), ("settings", "gear", T("Ρυθμίσεις", "Settings"))}
            If n.Item1 = "" Then
                rail.RowStyles.Add(New RowStyle(SizeType.Percent, 100)) : rail.Controls.Add(New Panel With {.Size = New Size(1, 1), .Margin = New Padding(0)})
                Continue For
            End If
            Dim id = n.Item1, b As New Btn(n.Item3, n.Item2, Look.Nav, Sub() Go(id)) With {.AutoSize = False, .Height = 40, .Dock = DockStyle.Top, .TextAlign = ContentAlignment.MiddleLeft, .Margin = New Padding(0, 0, 0, 4)}
            _nav(id) = b : rail.RowStyles.Add(New RowStyle(SizeType.AutoSize)) : rail.Controls.Add(b)
        Next
        _nav("archive").Enabled = False
        lay.Controls.Add(rail, 0, 0) : lay.SetRowSpan(rail, 2) : lay.Controls.Add(_host, 1, 0) : lay.Controls.Add(_note, 1, 1)
        _noteText.Anchor = AnchorStyles.Left : _noteText.Margin = New Padding(0, 0, 14, 0) : _note.Controls.Add(_noteText)
        _pages("home") = New HomePage(Me) : _pages("archive") = New ArchivePage(Me) : _pages("pack") = New PackPage(Me) : _pages("tools") = New ToolsPage(Me) : _pages("keys") = New PasswordsPage(Me) : _pages("settings") = New SettingsPage(Me)
        For Each p In _pages.Values : _host.Controls.Add(p) : Next
        Controls.Add(lay)
        Go("home")
        If s.Width > 0 Then ClientSize = New Size(s.Width, s.Height)
    End Sub

    Private ReadOnly Property Arc As ArchivePage
        Get
            Return DirectCast(_pages("archive"), ArchivePage)
        End Get
    End Property

    Public Sub Go(id As String)
        If _at <> id Then
            _pages(id).Visible = True
            If _at <> "" Then _pages(_at).Visible = False
            _at = id
        End If
        For Each n In _nav : n.Value.Chosen = n.Key = id : Next
        _pages(id).Opened()
    End Sub

    ''' <summary>A line at the bottom that says what happened, with one thing to do next.</summary>
    Public Sub Notify(text As String, Optional button As String = "", Optional run As Action = Nothing)
        _note.SuspendLayout()
        For i = _note.Controls.Count - 1 To 1 Step -1 : _note.Controls(i).Dispose() : Next
        _noteText.Text = text
        If button <> "" Then _note.Controls.Add(New Btn(button, "", Look.Plain, Sub() BeginInvoke(run)))
        _note.Controls.Add(New Btn("", "x", Look.Ghost, Sub() _note.Visible = False) With {.AccessibleName = T("Κλείσιμο", "Close")})
        _note.Visible = True
        _note.ResumeLayout()
        _hideNote.Stop() : _hideNote.Start()
    End Sub
    Private Sub HideNote() Handles _hideNote.Tick
        _note.Visible = False : _hideNote.Stop()
    End Sub

    Public Sub ArchiveChanged()
        _nav("archive").Enabled = True
        Text = Arc.Current.Name & " – OmniArchiver"
    End Sub

    Public Function OpenArchive(file As String) As Boolean
        Dim a As Archive = Nothing
        If Not ProgressForm.Run(Me, T("Άνοιγμα", "Opening"), Sub(w) a = Archive.Open(w, file), stay:=True) Then Return False
        Prefs.Remember(a.SourcePath)
        Arc.Show1(a) : Go("archive")
        Return True
    End Function

    ''' <summary>Dropped on "Extract": one is shown first, several come out at once.</summary>
    Public Sub TakeOut(files As String())
        If files.Any(Function(f) Directory.Exists(f)) Then Notice.Show(Me, T("Αυτό είναι φάκελος", "This is a folder"), T("Για να τον συμπιέσεις, ρίξε τον στο «Συμπίεση».", "To compress it, drop it on ""Compress"".")) : Return
        If files.Length = 1 Then OpenArchive(files(0)) : Return
        Using d As New ExtractDialog(files)
            If d.ShowDialog(Me) = DialogResult.OK Then Jobs.Extract(Me, files, d.Folder, d.Place, Prefs)
        End Using
    End Sub
    Public Sub PackFiles(files As IEnumerable(Of String))
        DirectCast(_pages("pack"), PackPage).Add(files) : Go("pack")
    End Sub
    Public Sub Extracted(shown As String, count As Integer)
        Notify(T("Βγήκαν ", "Extracted ") & Fmt.Files(count) & ": " & Path.GetFileName(shown), T("Άνοιγμα φακέλου", "Open folder"), Sub() Shell.Reveal(shown))
        If Prefs.OpenFolder AndAlso Settings.Persist Then Shell.Reveal(shown)
    End Sub
    Public Function Pack(q As PackRequest) As Boolean
        Dim before = 0L, made As List(Of String) = Nothing
        If Not ProgressForm.Run(Me, T("Συμπίεση", "Compressing"), Sub(w)
                                                                      before = q.Sources.Sum(Function(x) Packer.SizeOf1(x))
                                                                      made = Packer.Create(w, q)
                                                                  End Sub, True) Then Return False
        Dim after1 = made.Sum(Function(m) New FileInfo(m).Length)
        If Not q.Separate Then Prefs.Remember(made(0))
        Notify(T("Έτοιμο: ", "Ready: ") & If(made.Count = 1, Path.GetFileName(made(0)), Fmt.Files(made.Count)) & ", " & Fmt.Size(after1) & If(after1 < before, T(" από ", " from ") & Fmt.Size(before) & " (−" & CInt(Math.Floor(100 - after1 * 100.0 / before)) & "%)", ""),
               T("Άνοιγμα φακέλου", "Open folder"), Sub() Shell.Reveal(made(0)))
        Return True
    End Function
    Public Sub ConvertFiles(files As String())
        Using d As New ConvertDialog(files)
            If d.ShowDialog(Me) <> DialogResult.OK Then Return
            Dim q = d.Request, made As New List(Of String)
            If ProgressForm.Run(Me, T("Μετατροπή", "Converting"), Sub(w) w.ForEachPart(files.Length, Sub(i) made.AddRange(Packer.Convert(w, files(i), q)), Function(i) New FileInfo(files(i)).Length), True) Then
                Notify(T("Έτοιμο: ", "Ready: ") & If(made.Count = 1, Path.GetFileName(made(0)), Fmt.Files(made.Count)), T("Άνοιγμα φακέλου", "Open folder"), Sub() Shell.Reveal(made(0)))
            End If
        End Using
    End Sub
    Public Sub TestFiles(files As String())
        Dim bad As New List(Of String)
        If Not ProgressForm.Run(Me, T("Έλεγχος", "Testing"), Sub(w) w.ForEachPart(files.Length, Sub(i)
                                                                                                    Try
                                                                                                        Archive.Open(w, files(i)).Test(w)
                                                                                                    Catch ex As UserException
                                                                                                        bad.Add(Path.GetFileName(files(i)) & ": " & ex.Message)
                                                                                                    End Try
                                                                                                End Sub, Function(i) New FileInfo(files(i)).Length)) Then Return
        If bad.Count = 0 Then
            Notify(If(files.Length = 1, Path.GetFileName(files(0)) & T(": είναι εντάξει.", ": it is fine."), T("Όλα είναι εντάξει (", "All of them are fine (") & files.Length & ")."))
        Else
            Notice.Show(Me, T("Με πρόβλημα: ", "With problems: ") & bad.Count & T(" από ", " of ") & files.Length, String.Join(vbCrLf & vbCrLf, bad.Take(8)), True)
        End If
    End Sub

    Public Async Sub CheckUpdate(asked As Boolean)
        Dim info As UpdateInfo = Nothing, message = ""
        Try
            info = Await Updater.CheckAsync()
        Catch ex As Exception When TypeOf ex Is System.Net.Http.HttpRequestException OrElse TypeOf ex Is Threading.Tasks.TaskCanceledException OrElse TypeOf ex Is System.Text.Json.JsonException OrElse TypeOf ex Is KeyNotFoundException
            message = T("Δεν μπόρεσα να ελέγξω. Δες αν υπάρχει internet.", "Could not check. Is there an internet connection?")
        End Try
        If IsDisposed Then Return
        If info Is Nothing Then
            If asked Then Notify(If(message <> "", message, T("Δεν βρέθηκε νεότερη έκδοση.", "No newer version was found.")))
            Return
        End If
        Notify(T("Υπάρχει νέα έκδοση: ", "There is a new version: ") & info.Version.ToString(), T("Ενημέρωση", "Update"), Sub()
                                                                                                                              If Not Notice.Ask(Me, "OmniArchiver " & info.Version.ToString(), info.Notes, T("Ενημέρωση τώρα", "Update now")) Then Return
                                                                                                                              If ProgressForm.Run(Me, T("Λήψη", "Downloading"), Sub(w) Updater.Download(w, info)) Then Close()
                                                                                                                          End Sub)
    End Sub

    Public Sub Restart()
        Prefs.Save() : RestartWanted = True : Close()
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        If TestFolder <> "" Then
            BeginInvoke(Async Sub() Await SelfTest.Run(Me, TestFolder)) : Return
        End If
        If _start.Files.Count > 0 Then BeginInvoke(Sub()
                                                       If _start.Verb = "--open" Then
                                                           OpenArchive(_start.Files(0))
                                                       ElseIf _start.Verb = "--add" OrElse _start.Files.Any(Function(f) Directory.Exists(f)) OrElse (_start.Files.Count > 1 AndAlso Not _start.Files.All(AddressOf Formats.IsArchive)) Then
                                                           PackFiles(_start.Files)
                                                       Else
                                                           TakeOut(_start.Files.ToArray())
                                                       End If
                                                   End Sub)
        If Prefs.CheckUpdates Then CheckUpdate(False)
    End Sub
    Public Property TestFolder As String = ""

    Protected Overrides Sub OnActivated(e As EventArgs)
        MyBase.OnActivated(e)
        If _at = "archive" AndAlso IsHandleCreated Then BeginInvoke(Sub() Arc.LookForChanges())
    End Sub
    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        If e.Control AndAlso e.KeyCode = Keys.O Then
            e.Handled = True
            Dim f = Pick.Files(Me, T("Ποιο αρχείο;", "Which archive?"), True, False)
            If f.Length = 1 Then OpenArchive(f(0))
        ElseIf e.Control AndAlso e.KeyCode = Keys.N Then
            e.Handled = True : Go("pack")
        End If
        MyBase.OnKeyDown(e)
    End Sub
    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        ' the last chance for a file that was edited and not put back
        If _at = "archive" AndAlso TestFolder = "" Then Arc.LookForChanges()
        If WindowState = FormWindowState.Normal Then Prefs.Width = CInt(ClientSize.Width * 96 / DeviceDpi) : Prefs.Height = CInt(ClientSize.Height * 96 / DeviceDpi) : Prefs.Save()
        MyBase.OnFormClosing(e)
    End Sub
End Class

''' <summary>Jobs that run also without the main window, from the right-click menu.</summary>
Public Module Jobs
    ''' <summary>True when everything came out.</summary>
    Public Function Extract(owner As MainForm, files As IReadOnlyList(Of String), folder As String, place As ExtractPlace, prefs As Settings) As Boolean
        Dim shown = "", count = 0, bad As New List(Of String)
        ' pieces of one archive that were selected together are one job
        Dim todo = files.Select(Function(f) Formats.FirstVolume(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        If Not ProgressForm.Run(owner, T("Αποσυμπίεση", "Extracting"), Sub(w) w.ForEachPart(todo.Count, Sub(i)
                                                                                                             Try
                                                                                                                 Dim a = Archive.Open(w, todo(i))
                                                                                                                 shown = a.Extract(w, If(folder = "", Path.GetDirectoryName(todo(i)), folder), place, Overwrite.Ask)
                                                                                                                 count += a.Info.FileCount
                                                                                                                 If a.WorkPath <> a.SourcePath Then Temp.Remove(Path.GetDirectoryName(a.WorkPath))
                                                                                                             Catch ex As UserException When todo.Count > 1
                                                                                                                 bad.Add(Path.GetFileName(todo(i)) & ": " & ex.Message)
                                                                                                             End Try
                                                                                                         End Sub, Function(i) New FileInfo(todo(i)).Length)) Then Return False
        If bad.Count > 0 Then Notice.Show(owner, T("Δεν βγήκαν όλα", "Not everything came out"), String.Join(vbCrLf & vbCrLf, bad.Take(8)), True)
        If shown = "" Then Return False
        If todo.Count > 1 Then shown = If(folder = "", Path.GetDirectoryName(shown), folder)
        If owner IsNot Nothing Then owner.Extracted(shown, count) Else If prefs.OpenFolder AndAlso folder <> "" Then Shell.Reveal(shown)
        Return bad.Count = 0
    End Function

    ''' <summary>"Compress to …": no questions, the archive appears next to the files.</summary>
    Public Function QuickPack(files As List(Of String), quick As String) As Boolean
        Dim first = files(0).TrimEnd("\"c), dir = Path.GetDirectoryName(first)
        If dir Is Nothing Then Notice.Show(Nothing, T("Όχι ολόκληρος δίσκος", "Not a whole drive"), T("Διάλεξε φακέλους μέσα από τον δίσκο.", "Choose folders inside the drive.")) : Return False
        Dim name = If(files.Count = 1, If(Directory.Exists(first), Path.GetFileName(first), Path.GetFileNameWithoutExtension(first)), Path.GetFileName(dir))
        If name = "" Then name = T("Αρχεία", "Files")
        Dim p = Shell.QuickParts(quick)
        Return ProgressForm.Run(Nothing, T("Συμπίεση", "Compressing"), Sub(w) Packer.Create(w, New PackRequest With {.Sources = files, .FormatId = p.Id, .Level = p.Level, .Target = Formats.Free(dir, name, Formats.ById(p.Id).Ext)}), True)
    End Function
End Module
