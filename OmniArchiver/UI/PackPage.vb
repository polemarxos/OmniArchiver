Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

''' <summary>Making a new archive: what goes in on the left, how on the right, one button at the end.</summary>
Public Class PackPage
    Inherits Page
    Private ReadOnly _files As New List(Of (Path As String, Size As Long))
    Private ReadOnly _g As New Grid With {.Hint = T("Ρίξε εδώ αρχεία και φακέλους, ή πάτησε «Αρχεία» και «Φάκελος».", "Drop files and folders here, or press ""Files"" and ""Folder"".")}
    Private ReadOnly _sum As Label = Theme.Txt(" ", c:=Theme.Muted)
    Private ReadOnly _kinds As New List(Of Btn)
    Private ReadOnly _more As Btn
    Private ReadOnly _about As Label = Theme.Txt(" ", 9.0F, c:=Theme.Muted)
    Private ReadOnly _level As Steps
    Private ReadOnly _warn As Label = Theme.Txt("", 9.0F, c:=Theme.Orange), _levelNote As Label = Theme.Txt("", 9.0F, c:=Theme.Muted)
    Private Shared ReadOnly Records As Integer() = {0, 1, 2, 3, 5, 10, 15, 20, 30, 50, 100}
    Private ReadOnly _solid As ComboBox = Theme.Combo({T("Όχι, το καθένα μόνο του", "No, each by itself"), T("Ναι, τα όμοια μαζί", "Yes, alike ones together"), T("Ναι, μεγαλύτερα μπλοκ", "Yes, larger blocks")}, 1, 190)
    ''' <summary>7z has only on and off.</summary>
    Private ReadOnly _solid7 As ComboBox = Theme.Combo({T("Όχι, το καθένα μόνο του", "No, each by itself"), T("Ναι, όλα μαζί", "Yes, all together")}, 1, 190), _solid7Row As Control
    Private ReadOnly _record As ComboBox = Theme.Combo(Records.Select(Function(n) If(n = 0, T("Όχι", "No"), n & "%" & If(n = 5, T("  (προτείνεται)", "  (suggested)"), ""))), 0, 190)
    Private ReadOnly _cores As ComboBox = Theme.Combo({T("Όλοι", "All")}.Concat(Enumerable.Range(1, Math.Min(64, Environment.ProcessorCount)).Select(Function(n) n.ToString())), 0, 190)
    ''' <summary>Only for .omni, and only for the other formats.</summary>
    Private ReadOnly _forOmni As New List(Of Control), _forOthers As New List(Of Control)
    Private _usual As Integer, _own As Integer
    ''' <summary>An .exe is made by 7-Zip or by the user's own RAR.</summary>
    Private ReadOnly _maker As ComboBox = Theme.Combo({"7-Zip", "RAR"}, 0, 190), _makerRow As Control, _rarButton As Btn
    Private _rar As New RarOptions(), _sfx As New RarOptions()
    Private ReadOnly _pass As TextBox = Theme.Box(226)
    Private ReadOnly _hide As CheckBox = Theme.Tick(T("Να μη φαίνονται ούτε τα ονόματα", "Hide the names too"), True)
    Private ReadOnly _key As Btn
    Private ReadOnly _split As ComboBox = Theme.Combo({T("Όχι, ένα αρχείο", "No, one file"), T("25 MB (email)", "25 MB (email)"), "100 MB", "700 MB (CD)", "4 GB (FAT32)", T("Δικό μου…", "My own…")}, 0, 310)
    Private ReadOnly _each As CheckBox = Theme.Tick(T("Ξεχωριστό αρχείο για το καθένα", "A separate archive for each"))
    Private ReadOnly _test As CheckBox = Theme.Tick(T("Έλεγχος στο τέλος", "Test at the end"))
    Private ReadOnly _bin As CheckBox = Theme.Tick(T("Τα αρχικά στον Κάδο, αν όλα πάνε καλά", "Originals to the Recycle Bin, if all goes well"))
    Private ReadOnly _name As TextBox = Theme.Box(260), _dir As TextBox = Theme.Box(260), _ext As Label = Theme.Txt("")
    Private ReadOnly _go As New Btn(T("Συμπίεση", "Compress"), "in", Look.Pack) With {.Big = True, .Margin = New Padding(12, 0, 0, 0)}
    Private _id As String = "zip", _keyFile As String = "", _custom As Long, _typed As Boolean, _busy As Boolean

    Public Shared Function LevelNames() As String()
        Return {T("Χωρίς συμπίεση", "No compression"), T("Γρήγορη", "Fast"), T("Κανονική", "Normal"), T("Μεγάλη", "High"), T("Μέγιστη (Ultra), πιο αργή", "Highest (Ultra), slower")}
    End Function

    ''' <summary>What to know before choosing this format and level, "" = nothing special.</summary>
    Public Shared Function Note(f As PackFormat, level As Integer) As String
        Return If(f.Id = "omni", Omni.LevelNote(level) & vbCrLf & Omni.Warning(), "")
    End Function

    ''' <summary>"50 MB", "1,5 gb", "700" (MB). 0 = not understood.</summary>
    Public Shared Function ParseSize(text As String) As Long
        Dim m = System.Text.RegularExpressions.Regex.Match(text.Trim().Replace(","c, "."c), "^(\d+(?:\.\d+)?)\s*([kmg]?)b?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase), v As Double
        If Not m.Success OrElse Not Double.TryParse(m.Groups(1).Value, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, v) Then Return 0
        v *= If(m.Groups(2).Value.ToLowerInvariant() = "k", 1024.0, If(m.Groups(2).Value.ToLowerInvariant() = "g", 1073741824.0, 1048576.0))
        Return If(v > 1.0E+15, 0, CLng(v))
    End Function

    Public Sub New(main As MainForm)
        MyBase.New(main)
        AllowDrop = True
        Row(SizeType.AutoSize).Controls.Add(Theme.Txt(T("Συμπίεση", "Compress"), 17.0F))
        Dim two As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 2, .Margin = New Padding(0)}
        two.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100)) : two.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 350))
        ' left: the files
        Dim left As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .Margin = New Padding(0, 0, 20, 0)}
        left.RowStyles.Add(New RowStyle(SizeType.AutoSize)) : left.RowStyles.Add(New RowStyle(SizeType.Percent, 100)) : left.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        left.Controls.Add(Line(New Btn(T("Αρχεία", "Files"), "plus", Look.Plain, Sub() Add(Pick.Files(main, T("Τι να μπει;", "What should go in?")))),
                               New Btn(T("Φάκελος", "Folder"), "folder", Look.Plain, Sub()
                                                                                         Dim f = Pick.Folder(main, "")
                                                                                         If f <> "" Then Add({f})
                                                                                     End Sub),
                               New Btn(T("Αφαίρεση", "Remove"), "x", Look.Plain, AddressOf Remove)))
        _g.Col("name", T("Όνομα", "Name"), 46) : _g.Col("size", T("Μέγεθος", "Size"), 18, True) : _g.Col("folder", T("Φάκελος", "Folder"), 36)
        left.Controls.Add(_g) : _sum.Margin = New Padding(0, 8, 0, 0) : left.Controls.Add(_sum)
        two.Controls.Add(left, 0, 0)
        ' right: how
        Dim right As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .FlowDirection = FlowDirection.TopDown, .WrapContents = False, .AutoScroll = True, .Margin = New Padding(0)}
        Dim head = Sub(text As String)
                       Dim l = Theme.Txt(text, bold:=True)
                       l.Margin = New Padding(0, 6, 0, 5) : right.Controls.Add(l)
                   End Sub
        head(T("Είδος", "Format"))
        Dim kinds As New FlowLayoutPanel With {.AutoSize = True, .WrapContents = False, .Margin = New Padding(0, 0, 0, 4)}
        For Each id In Front().ToList()
            Dim value = id, b As New Btn(Formats.ById(id).Name, "", Look.Plain, Sub() Choose(value)) With {.Tag = id, .Margin = New Padding(0, 0, 6, 0)}
            _kinds.Add(b) : kinds.Controls.Add(b)
        Next
        _more = New Btn(T("Άλλα", "Others"), "down", Look.Plain) With {.Margin = New Padding(0)}
        AddHandler _more.Click, Sub()
                                    Dim l = Formats.Creatable().Where(Function(f) f.Id <> "rarsfx" AndAlso Not Front().Contains(f.Id)).Select(Function(f) (f.Name & "   " & f.About, CType(Sub() Choose(f.Id), Action))).ToList()
                                    If Not RarTool.Ready() Then l.Insert(0, (T("RAR   Θέλει μία φορά το Rar.exe σου…", "RAR   Needs your Rar.exe once…"), Sub() BringRar("rar")))
                                    MenuLook.Make(l.ToArray()).Show(_more, 0, _more.Height)
                                End Sub
        kinds.Controls.Add(_more) : right.Controls.Add(kinds) : right.Controls.Add(_about)
        Dim ml = Theme.Txt(T("Φτιάχνεται με", "Made with"))
        ml.AutoSize = False : ml.Size = New Size(110, 30) : ml.TextAlign = ContentAlignment.MiddleLeft : ml.Margin = New Padding(0)
        _maker.Margin = New Padding(0, 2, 0, 0) : _maker.AccessibleName = ml.Text
        _makerRow = Line(ml, _maker) : _makerRow.Margin = New Padding(0, 0, 0, 2) : right.Controls.Add(_makerRow)
        AddHandler _maker.SelectionChangeCommitted, Sub() If _maker.SelectedIndex = 0 Then Choose("sfx") Else If RarTool.CanMakeExe() Then Choose("rarsfx") Else BringRar("rarsfx")
        _rarButton = New Btn("", "gear", Look.Plain, AddressOf AskRar) With {.Margin = New Padding(0, 2, 0, 4)}
        right.Controls.Add(_rarButton)
        _warn.MaximumSize = New Size(312, 0) : _warn.Text = Omni.Warning() : right.Controls.Add(_warn) : _forOmni.Add(_warn)
        head(T("Πόσο να συμπιεστεί", "How much compression"))
        _usual = main.Prefs.Level : _own = main.Prefs.OmniLevel
        _level = New Steps(LevelNames(), _usual) With {.Width = 310, .Margin = New Padding(0, 0, 0, 4)}
        AddHandler _level.Changed, Sub() _levelNote.Text = Omni.LevelNote(_level.Value)
        right.Controls.Add(_level)
        _levelNote.MaximumSize = New Size(312, 0) : _levelNote.Margin = New Padding(0, 0, 0, 2) : right.Controls.Add(_levelNote) : _forOmni.Add(_levelNote)
        head(T("Κωδικός (αν θέλεις)", "Password (optional)"))
        _pass.UseSystemPasswordChar = True : _pass.AccessibleName = T("Κωδικός", "Password") : _pass.Margin = New Padding(0, 3, 4, 0) : _pass.MaxLength = 200
        Dim eye As Btn = Nothing
        eye = New Btn("", "eye", Look.Ghost, Sub()
                                                 eye.Chosen = Not eye.Chosen : _pass.UseSystemPasswordChar = Not eye.Chosen
                                             End Sub) With {.Margin = New Padding(0), .AccessibleName = T("Να φαίνεται ο κωδικός", "Show the password")}
        Dim dice As New Btn("", "dice", Look.Ghost, Sub()
                                                        _pass.Text = FileTools.NewPassword(16) : _pass.UseSystemPasswordChar = False : eye.Chosen = True
                                                        Clipboard.SetText(_pass.Text) : main.Notify(T("Νέος κωδικός. Αντιγράφηκε, κράτησέ τον κάπου.", "New password. It is copied, keep it somewhere."), T("Να τον θυμάται", "Remember it"), Sub() Vault.Put(If(_name.Text = "", T("Δικός μου", "My own"), _name.Text), _pass.Text))
                                                    End Sub) With {.Margin = New Padding(0), .AccessibleName = T("Φτιάξε κωδικό", "Make a password")}
        Dim tip As New ToolTip()
        tip.SetToolTip(eye, eye.AccessibleName) : tip.SetToolTip(dice, dice.AccessibleName)
        right.Controls.Add(Line(_pass, eye, dice)) : right.Controls(right.Controls.Count - 1).Margin = New Padding(0, 0, 0, 2)
        right.Controls.Add(_hide)
        _key = New Btn(T("Μαζί και αρχείο-κλειδί…", "Also a key file…"), "key", Look.Ghost, AddressOf KeyFile) With {.Margin = New Padding(0, 0, 0, 4)}
        right.Controls.Add(_key)
        head(T("Σε κομμάτια;", "In pieces?")) : _forOthers.Add(right.Controls(right.Controls.Count - 1)) : right.Controls.Add(_split) : _forOthers.Add(_split)
        Dim saved = main.Prefs
        _solid.SelectedIndex = Math.Max(0, Math.Min(2, saved.OmniSolid)) : _record.SelectedIndex = Math.Max(0, Array.IndexOf(Records, saved.OmniRecovery)) : _cores.SelectedIndex = Math.Max(0, Math.Min(_cores.Items.Count - 1, saved.OmniThreads))
        For Each x In {("Solid", _solid, T("Μικρότερο αρχείο. Χωρίς solid, ένα μόνο αρχείο βγαίνει αμέσως και μια ζημιά χτυπάει λιγότερα.", "A smaller archive. Without solid a single file comes out at once, and damage hits fewer files.")),
                       (T("Recovery record", "Recovery record"), _record, T("Επιπλέον χώρος για να επισκευάζεται το αρχείο αν χαλάσει. Το 5% διορθώνει ζημιά ως περίπου 5%.", "Extra room so that the archive can be repaired if it gets damaged. 5% repairs damage up to about 5%.")),
                       (T("Πυρήνες", "Cores"), _cores, T("Λιγότεροι πυρήνες: πιο αργά, αλλά με λιγότερη μνήμη.", "Fewer cores: slower, but with less memory."))}
            Dim l = Theme.Txt(x.Item1), box = x.Item2
            l.AutoSize = False : l.Size = New Size(124, 30) : l.TextAlign = ContentAlignment.MiddleLeft : l.Margin = New Padding(0) : l.AutoEllipsis = True
            box.Margin = New Padding(0, 2, 0, 0) : box.AccessibleName = x.Item1
            Dim row1 = Line(l, box)
            row1.Margin = New Padding(0, 0, 0, 2) : right.Controls.Add(row1) : _forOmni.Add(row1)
            Hints.SetToolTip(l, x.Item3) : Hints.SetToolTip(box, x.Item3)
        Next
        Dim sl = Theme.Txt("Solid"), st = T("Μικρότερο αρχείο. Χωρίς solid, ένα μόνο αρχείο βγαίνει αμέσως και μια ζημιά χτυπάει μόνο ένα.", "A smaller archive. Without solid a single file comes out at once, and damage hits only one.")
        sl.AutoSize = False : sl.Size = New Size(124, 30) : sl.TextAlign = ContentAlignment.MiddleLeft : sl.Margin = New Padding(0)
        _solid7.SelectedIndex = If(saved.Solid7z, 1, 0) : _solid7.Margin = New Padding(0, 2, 0, 0) : _solid7.AccessibleName = "Solid 7z" : Hints.SetToolTip(sl, st) : Hints.SetToolTip(_solid7, st)
        _solid7Row = Line(sl, _solid7) : _solid7Row.Margin = New Padding(0, 6, 0, 2) : right.Controls.Add(_solid7Row)
        head(T("Ακόμη", "Also")) : right.Controls.Add(_each) : right.Controls.Add(_test) : right.Controls.Add(_bin)
        two.Controls.Add(right, 1, 0)
        Row(SizeType.Percent, 100).Controls.Add(two)
        ' below: name and button
        Dim foot As New TableLayoutPanel With {.Dock = DockStyle.Fill, .AutoSize = True, .ColumnCount = 7, .Margin = New Padding(0, 14, 0, 0)}
        For i = 0 To 6 : foot.ColumnStyles.Add(If(i = 1 OrElse i = 4, New ColumnStyle(SizeType.Percent, If(i = 1, 42, 58)), New ColumnStyle(SizeType.AutoSize))) : Next
        Dim l1 = Theme.Txt(T("Όνομα:", "Name:")), l2 = Theme.Txt(T("Πού:", "Where:"))
        For Each l In {l1, l2, _ext} : l.Anchor = AnchorStyles.Left : l.Margin = New Padding(0, 0, 6, 0) : Next
        l2.Margin = New Padding(12, 0, 6, 0)
        For Each b In {_name, _dir} : b.Anchor = AnchorStyles.Left Or AnchorStyles.Right : b.Margin = New Padding(0) : Next
        _name.AccessibleName = l1.Text : _dir.AccessibleName = l2.Text
        foot.Controls.Add(l1, 0, 0) : foot.Controls.Add(_name, 1, 0) : foot.Controls.Add(_ext, 2, 0) : foot.Controls.Add(l2, 3, 0) : foot.Controls.Add(_dir, 4, 0)
        foot.Controls.Add(New Btn("…", "", Look.Plain, Sub()
                                                           Dim f = Pick.Folder(main, _dir.Text)
                                                           If f <> "" Then _dir.Text = f : _typed = True
                                                       End Sub) With {.Margin = New Padding(6, 0, 0, 0), .Anchor = AnchorStyles.None, .AccessibleName = T("Επιλογή φακέλου", "Choose folder")}, 5, 0)
        foot.Controls.Add(_go, 6, 0)
        Row(SizeType.AutoSize).Controls.Add(foot)

        AddHandler _name.TextChanged, Sub() If Not _busy Then _typed = True
        AddHandler _dir.TextChanged, Sub() If Not _busy Then _typed = True
        AddHandler _pass.TextChanged, Sub() Fresh()
        AddHandler _each.CheckedChanged, Sub() Fresh()
        AddHandler _split.SelectionChangeCommitted, AddressOf OwnSize
        AddHandler _go.Click, Sub() Start()
        AddHandler _g.CellValueNeeded, Sub(s, e)
                                           If e.RowIndex >= _files.Count Then Return
                                           Dim f = _files(e.RowIndex)
                                           e.Value = {Path.GetFileName(f.Path), If(f.Size < 0, "…", Fmt.Size(f.Size)), Path.GetDirectoryName(f.Path)}(e.ColumnIndex)
                                       End Sub
        AddHandler _g.CellPainting, Sub(s, e)
                                        If e.RowIndex < 0 OrElse e.RowIndex >= _files.Count OrElse e.ColumnIndex <> 0 Then Return
                                        Dim f = _files(e.RowIndex), ic = FileIcons.Find(f.Path, Directory.Exists(f.Path)).Icon, size1 = Theme.Px(Me, 18), x = e.CellBounds.X + Theme.Px(Me, 8)
                                        e.PaintBackground(e.CellBounds, True)
                                        If ic IsNot Nothing Then e.Graphics.DrawImage(ic, x, e.CellBounds.Y + (e.CellBounds.Height - size1) \ 2, size1, size1)
                                        TextRenderer.DrawText(e.Graphics, CStr(e.FormattedValue), e.CellStyle.Font, New Rectangle(x + size1 + Theme.Px(Me, 8), e.CellBounds.Y, e.CellBounds.Right - x - size1 - Theme.Px(Me, 10), e.CellBounds.Height), Theme.Ink, TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix)
                                        e.Handled = True
                                    End Sub
        AddHandler _g.KeyDown, Sub(s, e) If e.KeyCode = Keys.Delete Then Remove()
        AddHandler DragEnter, Sub(s, e) If e.Data.GetDataPresent(DataFormats.FileDrop) Then e.Effect = DragDropEffects.Copy
        AddHandler DragDrop, Sub(s, e)
                                 Dim f = TryCast(e.Data.GetData(DataFormats.FileDrop), String())
                                 If f IsNot Nothing Then BeginInvoke(Sub() Add(f))
                             End Sub
        Choose(main.Prefs.FormatId)
    End Sub

    Public Sub Add(files As IEnumerable(Of String))
        For Each f In files
            Dim p = f.TrimEnd("\"c)
            If p.EndsWith(":"c) Then Notice.Show(Main, T("Όχι ολόκληρος δίσκος", "Not a whole drive"), T("Διάλεξε φακέλους μέσα από τον δίσκο.", "Choose folders inside the drive.")) : Continue For
            If _files.Any(Function(x) x.Path.Equals(p, StringComparison.OrdinalIgnoreCase)) OrElse Not (File.Exists(p) OrElse Directory.Exists(p)) Then Continue For
            _files.Add((p, If(File.Exists(p), New FileInfo(p).Length, -1)))
            If Directory.Exists(p) Then Measure(p)
        Next
        Suggest() : Fresh()
    End Sub
    ''' <summary>Big folders take a while to count, so the window doesn't wait for them.</summary>
    Private Async Sub Measure(p As String)
        Dim size1 = 0L
        Try
            size1 = Await Threading.Tasks.Task.Run(Function() Packer.SizeOf1(p))
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
        End Try
        Dim i = _files.FindIndex(Function(x) x.Path = p)
        If i < 0 OrElse IsDisposed Then Return
        _files(i) = (p, size1) : Fresh()
    End Sub
    Private Sub Remove()
        For Each i In _g.Chosen.AsEnumerable().Reverse() : _files.RemoveAt(i) : Next
        If _files.Count = 0 Then _typed = False
        Suggest() : Fresh()
    End Sub
    Public Sub Clear()
        _files.Clear() : _typed = False : Suggest() : Fresh()
    End Sub

    Private Sub Suggest()
        If _typed Then Return
        _busy = True
        If _files.Count = 0 Then
            _name.Text = "" : _dir.Text = ""
        Else
            Dim first = _files(0).Path, parent = Path.GetDirectoryName(first)
            _dir.Text = parent
            Dim base1 = If(_files.Count = 1, If(Directory.Exists(first), Path.GetFileName(first), Path.GetFileNameWithoutExtension(first)), Path.GetFileName(parent))
            If base1 = "" Then base1 = T("Αρχεία", "Files")
            _name.Text = FreeName(parent, base1)
        End If
        _busy = False
    End Sub
    ''' <summary>The formats with a button of their own; the rest are under "Others".</summary>
    Private Shared Function Front() As String()
        Return If(Toolbox.Has("omni"), {"zip", "7z", "omni", "sfx"}, {"zip", "7z", "sfx"})
    End Function
    Private ReadOnly Hints As New ToolTip()

    Private Function FreeName(folder As String, name As String) As String
        Dim ext = Formats.ById(_id).Ext, p = Path.GetFileName(Formats.Free(folder, name, ext))
        Return p.Substring(0, p.Length - ext.Length)
    End Function

    ''' <summary>Shows how to add Rar.exe; if it is there afterwards, that format is chosen.</summary>
    Private Sub BringRar(id As String)
        Using d As New RarDialog() : d.ShowDialog(Main) : End Using
        If If(id = "rar", RarTool.Ready(), RarTool.CanMakeExe()) Then Choose(id) Else _maker.SelectedIndex = 0
    End Sub
    Private Sub AskRar()
        Dim exe = _id = "rarsfx"
        Using d As New RarOptionsDialog(If(exe, _sfx, _rar), exe)
            If d.ShowDialog(Main) <> DialogResult.OK Then Return
            If exe Then _sfx = d.Result Else _rar = d.Result
        End Using
        RarLabel()
    End Sub
    ''' <summary>The button says whether something has been changed.</summary>
    Private Sub RarLabel()
        Dim exe = _id = "rarsfx", o = If(exe, _sfx, _rar), same = System.Text.Json.JsonSerializer.Serialize(o) = System.Text.Json.JsonSerializer.Serialize(New RarOptions())
        _rarButton.Text = If(exe, T("Επιλογές για το EXE…", "Options for the EXE…"), T("Επιλογές για το RAR…", "Options for the RAR…")) & If(same, "", "  ✓")
    End Sub

    Friend Sub Choose(id As String)
        Dim f = Formats.ById(id), omni1 = f.Id = "omni"
        If _id = "omni" Then _own = _level.Value Else _usual = _level.Value
        _id = f.Id
        _level.SetNames(If(f.LevelNames, LevelNames()), If(omni1, _own, _usual))
        For Each c In _forOmni : c.Visible = omni1 : Next
        For Each c In _forOthers : c.Visible = Not omni1 : Next
        _solid7Row.Visible = _id = "7z" OrElse _id = "sfx"
        For Each b In _kinds : b.Chosen = CStr(b.Tag) = If(_id = "rarsfx", "sfx", _id) : Next
        _makerRow.Visible = _id = "sfx" OrElse _id = "rarsfx" : _maker.SelectedIndex = If(_id = "rarsfx", 1, 0) : _rarButton.Visible = _id = "rar" OrElse _id = "rarsfx" : RarLabel()
        Dim other = Not _kinds.Any(Function(b) b.Chosen)
        _more.Chosen = other : _more.Text = If(other, f.Name, T("Άλλα", "Others"))
        _about.Text = If(omni1, T("Η μηχανή συμπίεσης του OmniArchiver", "OmniArchiver's own engine"), f.About)
        Suggest() : Fresh()
    End Sub

    Private Sub Fresh()
        Dim f = Formats.ById(_id)
        _level.Enabled = f.Levels
        _pass.Enabled = f.Password : _key.Enabled = f.Password : _hide.Visible = f.HideNames AndAlso (_pass.Text <> "" OrElse _keyFile <> "") : _hide.Enabled = Not f.AlwaysHides
        If f.AlwaysHides Then _hide.Checked = True
        _split.Enabled = f.Volumes
        _ext.Text = f.Ext : _name.Enabled = Not _each.Checked
        If _g.RowCount <> _files.Count Then _g.RowCount = _files.Count : _g.ClearSelection()
        _g.Invalidate()
        _sum.Text = If(_files.Count = 0, " ", Fmt.Count(_files.Count, "επιλογή", "επιλογές", "item", "items") & If(_files.Any(Function(x) x.Size < 0), "", "  ·  " & Fmt.Size(_files.Sum(Function(x) x.Size))))
        _go.Enabled = _files.Count > 0
    End Sub

    Private Sub KeyFile()
        If _keyFile <> "" Then
            _keyFile = "" : _key.Text = T("Μαζί και αρχείο-κλειδί…", "Also a key file…") : Fresh() : Return
        End If
        Dim f = Pick.Files(Main, T("Αρχείο-κλειδί: χωρίς αυτό δεν θα ανοίγει", "Key file: nothing opens without it"), many:=False)
        If f.Length = 0 Then Return
        _keyFile = f(0) : _key.Text = T("Κλειδί: ", "Key: ") & Path.GetFileName(f(0)) & "  ×" : Fresh()
    End Sub
    Private Sub OwnSize(sender As Object, e As EventArgs)
        If _split.SelectedIndex <> 5 Then Return
        Using d As New InputDialog(T("Μέγεθος κομματιού", "Size of each piece"), T("Για παράδειγμα 50 MB ή 2 GB", "For example 50 MB or 2 GB"), "50 MB", "OK")
            _custom = If(d.ShowDialog(Main) = DialogResult.OK, ParseSize(d.Value), 0)
        End Using
        If _custom < 65536 Then _split.SelectedIndex = 0 Else _split.Items(5) = T("Δικό μου: ", "My own: ") & Fmt.Size(_custom)
    End Sub

    Private Sub Start()
        Dim f = Formats.ById(_id), folder = _dir.Text.Trim().Trim(""""c), name = _name.Text.Trim()
        If name.EndsWith(f.Ext, StringComparison.OrdinalIgnoreCase) Then name = name.Substring(0, name.Length - f.Ext.Length)
        If Not Path.IsPathFullyQualified(folder) Then Notice.Show(Main, T("Διάλεξε πού θα μπει", "Choose where to put it"), T("Γράψε φάκελο κάτω ή πάτησε «…».", "Type a folder below or press ""…"".")) : Return
        If Not _each.Checked AndAlso (name = "" OrElse name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) Then Notice.Show(Main, T("Το όνομα δεν γίνεται", "The name is not possible"), T("Γράψε ένα όνομα χωρίς \ / : * ? "" < > |", "Type a name without \ / : * ? "" < > |")) : Return
        Dim q As New PackRequest With {.Sources = _files.Select(Function(x) x.Path).ToList(), .FormatId = _id, .Level = _level.Value, .Solid = If(_id = "omni", _solid.SelectedIndex, _solid7.SelectedIndex), .Recovery = Records(_record.SelectedIndex), .Threads = _cores.SelectedIndex, .HideNames = _hide.Checked, .Separate = _each.Checked, .Rar = If(_id = "rarsfx", _sfx, If(_id = "rar", _rar, Nothing)), .Test = _test.Checked, .RemoveSources = _bin.Checked,
            .Target = Path.Combine(folder, name & f.Ext), .VolumeBytes = If(f.Volumes, {0L, 25L << 20, 100L << 20, 700L << 20, (4L << 30) - 1, _custom}(_split.SelectedIndex), 0)}
        If f.Password Then
            Try
                q.Password = FileTools.WithKeyFile(_pass.Text, _keyFile)
            Catch ex As IOException
                Notice.Show(Main, T("Το αρχείο-κλειδί δεν διαβάζεται", "The key file can't be read"), ex.Message, True) : Return
            End Try
        End If
        If Not q.Separate AndAlso File.Exists(q.Target) AndAlso Not Notice.Ask(Main, T("Υπάρχει ήδη το ", "Already there: ") & Path.GetFileName(q.Target), T("Το παλιό θα πάει στον Κάδο Ανακύκλωσης.", "The old one goes to the Recycle Bin."), T("Αντικατάσταση", "Replace"), True) Then Return
        Dim s = Main.Prefs
        s.FormatId = _id
        If _id = "omni" Then
            s.OmniLevel = q.Level : s.OmniSolid = q.Solid : s.OmniRecovery = q.Recovery : s.OmniThreads = q.Threads : s.ForOmni()
        Else
            s.Level = q.Level
            If _id = "7z" OrElse _id = "sfx" Then s.Solid7z = q.Solid > 0
        End If
        s.Save()
        If Main.Pack(q) Then Clear()
    End Sub
End Class
