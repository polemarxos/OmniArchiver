Imports System.Drawing
Imports System.IO
Imports System.Threading.Tasks
Imports System.Windows.Forms

''' <summary>
''' Sizes in the code are for 100 %. Windows' zoom may only be applied once everything is in place, so the layout waits
''' until the window is made.
''' </summary>
Public Class ZoomForm
    Inherits Form
    Private _waiting As Boolean = True
    Public Sub New()
        SuspendLayout()
    End Sub
    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        If Not _waiting Then Return
        _waiting = False
        ResumeLayout(True)
    End Sub
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        ' the zoom changed the size after Windows had chosen the place
        Dim room = Screen.FromControl(Me).WorkingArea
        If FormBorderStyle = FormBorderStyle.Sizable Then
            If MinimumSize.Width > room.Width OrElse MinimumSize.Height > room.Height Then MinimumSize = Size.Empty
            Size = New Size(Math.Min(Width, room.Width), Math.Min(Height, room.Height))
        End If
        If StartPosition = FormStartPosition.CenterParent AndAlso Owner IsNot Nothing Then CenterToParent() Else CenterToScreen()
    End Sub
End Class

''' <summary>Common look of the small windows: text on top, buttons at the bottom right.</summary>
Public Class Dlg
    Inherits ZoomForm
    Protected ReadOnly Body As New TableLayoutPanel With {.AutoSize = True, .AutoSizeMode = AutoSizeMode.GrowAndShrink, .ColumnCount = 1, .Padding = New Padding(22, 18, 22, 16), .Dock = DockStyle.Fill, .BackColor = Color.Transparent}
    Protected ReadOnly Buttons As New FlowLayoutPanel With {.AutoSize = True, .FlowDirection = FlowDirection.LeftToRight, .Anchor = AnchorStyles.Right, .Margin = New Padding(0, 14, 0, 0), .WrapContents = False}

    Public Sub New(title As String)
        Text = title
        AutoScaleDimensions = New SizeF(96, 96) : AutoScaleMode = AutoScaleMode.Dpi : Font = New Font("Segoe UI", 9.75F)
        FormBorderStyle = FormBorderStyle.FixedDialog : MaximizeBox = False : MinimizeBox = False : ShowInTaskbar = False
        StartPosition = FormStartPosition.CenterParent : BackColor = Theme.Back : ForeColor = Theme.Ink
        AutoSize = True : AutoSizeMode = AutoSizeMode.GrowAndShrink : Icon = Program.AppIcon
        Controls.Add(Body)
    End Sub
    Protected Function Say(text As String, Optional bold As Boolean = False, Optional c As Color? = Nothing) As Label
        Dim l = Theme.Txt(text, If(bold, 11.0F, 9.75F), bold, c)
        l.MaximumSize = New Size(440, 0) : l.Margin = New Padding(0, 0, 0, 10)
        Body.Controls.Add(l)
        Return l
    End Function
    ''' <summary>A choice of format with its levels; the note appears only when there is something to know.</summary>
    Protected Sub Levels(kinds As List(Of PackFormat), kind As ComboBox, level As Steps, usual As Integer)
        Dim note = Theme.Txt("", 9.0F, c:=Theme.Orange)
        note.MaximumSize = New Size(380, 0) : note.Margin = New Padding(0, 0, 0, 8)
        Body.Controls.Add(note)
        Dim fresh = Sub()
                        note.Text = PackPage.Note(kinds(kind.SelectedIndex), level.Value) : note.Visible = note.Text <> ""
                    End Sub
        Dim change = Sub()
                         Dim f = kinds(kind.SelectedIndex)
                         level.Enabled = f.Levels : level.SetNames(If(f.LevelNames, PackPage.LevelNames()), If(f.LevelNames Is Nothing, usual, f.StartLevel)) : fresh()
                     End Sub
        AddHandler level.Changed, Sub() fresh()
        AddHandler kind.SelectedIndexChanged, Sub() change()
        change()
    End Sub
    Protected Function AddButton(text As String, result As DialogResult, Optional kind As Look = Look.Plain) As Btn
        Dim b As New Btn(text, "", kind) With {.DialogResult = result}
        Buttons.Controls.Add(b)
        If kind = Look.Take OrElse kind = Look.Pack Then AcceptButton = b
        If result = DialogResult.Cancel Then CancelButton = b
        Return b
    End Function
    Protected Sub Finish(ok As String, Optional kind As Look = Look.Take)
        AddButton(ok, DialogResult.OK, kind) : AddButton(T("Άκυρο", "Cancel"), DialogResult.Cancel)
        Body.Controls.Add(Buttons)
    End Sub
    ''' <summary>A text box with a "…" button that chooses a folder.</summary>
    Protected Function FolderRow(start As String) As TextBox
        Dim row As New FlowLayoutPanel With {.AutoSize = True, .WrapContents = False, .Margin = New Padding(0, 0, 0, 10)}, box = Theme.Box(370)
        box.Text = start : box.Anchor = AnchorStyles.Left
        row.Controls.Add(box)
        row.Controls.Add(New Btn("…", "", Look.Plain, Sub()
                                                          Dim f = Pick.Folder(Me, box.Text)
                                                          If f <> "" Then box.Text = f
                                                      End Sub) With {.Margin = New Padding(6, 0, 0, 4), .AccessibleName = T("Επιλογή φακέλου", "Choose folder")})
        Body.Controls.Add(row)
        Return box
    End Function
End Class

''' <summary>A message, in place of the system's message box.</summary>
Public Class Notice
    Inherits Dlg
    Private Sub New(title As String, message As String, bad As Boolean, ok As String, cancel As String)
        MyBase.New("OmniArchiver")
        Say(title, True, If(bad, Theme.Red, Theme.Ink))
        If message <> "" Then Say(message)
        If ok <> "" Then AddButton(ok, DialogResult.OK, If(bad, Look.Pack, Look.Take))
        AddButton(cancel, DialogResult.Cancel)
        Body.Controls.Add(Buttons)
        If bad AndAlso ok <> "" Then AcceptButton = Nothing : ActiveControl = Buttons.Controls(1)
    End Sub
    Public Overloads Shared Sub Show(owner As IWin32Window, title As String, message As String, Optional bad As Boolean = False)
        Using d As New Notice(title, message, bad, "", "OK")
            If owner Is Nothing Then d.StartPosition = FormStartPosition.CenterScreen : d.ShowInTaskbar = True
            d.ShowDialog(owner)
        End Using
    End Sub
    ''' <summary>For a question that may have to be taken back while it is open.</summary>
    Friend Shared Function Question(title As String, message As String, yes As String, no As String) As Notice
        Return New Notice(title, message, True, yes, no)
    End Function
    ''' <summary>With danger the Enter key means "no".</summary>
    Public Shared Function Ask(owner As IWin32Window, title As String, message As String, ok As String, Optional danger As Boolean = False) As Boolean
        Using d As New Notice(title, message, danger, ok, T("Άκυρο", "Cancel")) : Return d.ShowDialog(owner) = DialogResult.OK : End Using
    End Function
End Class

Public Module Pick
    Public Function Files(owner As IWin32Window, title As String, Optional onlyArchives As Boolean = False, Optional many As Boolean = True, Optional onlyOmni As Boolean = False) As String()
        Using d As New OpenFileDialog With {.Title = title, .Multiselect = many, .CheckFileExists = True}
            Dim all = T("Όλα τα αρχεία", "All files") & "|*.*"
            d.Filter = If(onlyArchives, T("Συμπιεσμένα αρχεία", "Archives") & "|" & String.Join(";", Formats.Associated.Concat({".iso", ".001", ".cbz", ".cbr", ".jar", ".apk"}).Distinct().Select(Function(e) "*" & e)) & "|" & all, all)
            If onlyOmni Then d.Filter = "OMNI|*" & Omni.Ending & "|" & all
            Return If(d.ShowDialog(owner) = DialogResult.OK, d.FileNames, Array.Empty(Of String)())
        End Using
    End Function
    Public Function Folder(owner As IWin32Window, start As String) As String
        Using d As New FolderBrowserDialog With {.UseDescriptionForTitle = True, .Description = T("Διάλεξε φάκελο", "Choose a folder"), .ShowNewFolderButton = True}
            If Directory.Exists(start) Then d.SelectedPath = start
            Return If(d.ShowDialog(owner) = DialogResult.OK, d.SelectedPath, "")
        End Using
    End Function
End Module

Public Class PasswordDialog
    Inherits Dlg
    Private ReadOnly _box As TextBox = Theme.Box(380)
    Private ReadOnly _keep As CheckBox = Theme.Tick(T("Να τον θυμάται", "Remember it"))
    Private _keyFile As String = ""
    Public ReadOnly Property Password As String
        Get
            Return FileTools.WithKeyFile(_box.Text, _keyFile)
        End Get
    End Property
    Public ReadOnly Property Keep As Boolean
        Get
            Return _keep.Checked
        End Get
    End Property

    Public Sub New(file As String, wrong As Boolean)
        MyBase.New(T("Κωδικός", "Password"))
        Say(file, True)
        If wrong Then Say(T("Ο κωδικός δεν ταιριάζει. Γράψε τον ξανά.", "The password doesn't fit. Type it again."), c:=Theme.Red) Else Say(T("Αυτό το αρχείο είναι κλειδωμένο.", "This archive is locked."))
        _box.UseSystemPasswordChar = True : _box.AccessibleName = T("Κωδικός", "Password")
        Body.Controls.Add(_box)
        Dim show1 = Theme.Tick(T("Να φαίνεται", "Show it"))
        AddHandler show1.CheckedChanged, Sub() _box.UseSystemPasswordChar = Not show1.Checked
        Body.Controls.Add(show1) : Body.Controls.Add(_keep)
        Dim key As Btn = Nothing
        key = New Btn(T("Έχω και αρχείο-κλειδί…", "I also have a key file…"), "key", Look.Ghost, Sub()
                                                                                              Dim f = Pick.Files(Me, T("Αρχείο-κλειδί", "Key file"), many:=False)
                                                                                              If f.Length = 1 Then _keyFile = f(0) : key.Text = Path.GetFileName(f(0))
                                                                                          End Sub)
        Body.Controls.Add(key)
        Finish("OK")
        ActiveControl = _box
    End Sub
End Class

Public Class OverwriteDialog
    Inherits Dlg
    Public Property Answer As Overwrite = Overwrite.Ask
    Public Sub New(count As Integer, example As String)
        MyBase.New(T("Υπάρχουν ήδη", "Already there"))
        Say(If(count = 1, T("Υπάρχει ήδη εκεί: ", "This is already there: ") & example, T("Υπάρχουν ήδη εκεί ", "Already there: ") & Fmt.Files(count)), True)
        If count > 1 Then Say(T("Για παράδειγμα: ", "For example: ") & example)
        For Each o In {(Overwrite.KeepBoth, T("Κράτα και τα δύο", "Keep both")), (Overwrite.Replace, T("Αντικατάσταση", "Replace")), (Overwrite.Skip, T("Άφησε τα παλιά", "Leave the old ones"))}
            Dim value = o.Item1, b = AddButton(o.Item2, DialogResult.OK, If(value = Overwrite.KeepBoth, Look.Take, Look.Plain))
            AddHandler b.Click, Sub() Answer = value
        Next
        AddButton(T("Άκυρο", "Cancel"), DialogResult.Cancel)
        Body.Controls.Add(Buttons)
    End Sub
End Class

Public Class InputDialog
    Inherits Dlg
    Private ReadOnly _box As TextBox = Theme.Box(380)
    Public ReadOnly Property Value As String
        Get
            Return _box.Text
        End Get
    End Property
    Public Sub New(title As String, ask As String, start As String, ok As String)
        MyBase.New(title)
        Say(ask)
        _box.Text = start
        Body.Controls.Add(_box)
        Finish(ok)
        ActiveControl = _box
        ' the ending stays unselected, as in Explorer
        Dim dot = start.LastIndexOf("."c)
        AddHandler Shown, Sub() _box.Select(0, If(dot > 0, dot, start.Length))
    End Sub
End Class

Public Class CommentDialog
    Inherits Dlg
    Private ReadOnly _box As New TextBox With {.Multiline = True, .AcceptsReturn = True, .ScrollBars = ScrollBars.Vertical, .Size = New Size(440, 170), .MaxLength = 20000, .BorderStyle = BorderStyle.FixedSingle, .BackColor = Theme.Card, .ForeColor = Theme.Ink, .Margin = New Padding(0)}
    Public ReadOnly Property Value As String
        Get
            Return _box.Text.Trim()
        End Get
    End Property
    Public Sub New(file As String, text As String)
        MyBase.New(T("Σχόλιο", "Comment"))
        Say(file, True)
        Say(T("Ένα σημείωμα που μένει μέσα στο αρχείο. Άφησέ το άδειο για να σβηστεί.", "A note that stays in the archive. Leave it empty to take it away."))
        _box.Text = text : _box.AccessibleName = T("Σχόλιο", "Comment")
        Body.Controls.Add(_box)
        Finish(T("Αποθήκευση", "Save"))
        ActiveControl = _box
        AddHandler Shown, Sub() _box.Select(_box.TextLength, 0)
    End Sub
End Class

Public Class ExtractDialog
    Inherits Dlg
    Private ReadOnly _box As TextBox
    Private ReadOnly _own As CheckBox = Theme.Tick(T("Κάθε αρχείο σε δικό του φάκελο, όταν χρειάζεται", "A folder of its own for each archive, when needed"), True)
    Public ReadOnly Property Folder As String
        Get
            Return _box.Text.Trim()
        End Get
    End Property
    Public ReadOnly Property Place As ExtractPlace
        Get
            Return If(_own.Checked, ExtractPlace.Smart, ExtractPlace.Here)
        End Get
    End Property
    Public Sub New(files As IReadOnlyList(Of String))
        MyBase.New(T("Αποσυμπίεση σε…", "Extract to…"))
        Say(If(files.Count = 1, Path.GetFileName(files(0)), Fmt.Files(files.Count)), True)
        Say(T("Πού να βγουν τα αρχεία;", "Where should the files go?"))
        _box = FolderRow(Path.GetDirectoryName(Path.GetFullPath(files(0))))
        Body.Controls.Add(_own)
        Finish(T("Αποσυμπίεση", "Extract"))
    End Sub
    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If DialogResult = DialogResult.OK AndAlso Not Path.IsPathFullyQualified(Folder) Then
            e.Cancel = True : Notice.Show(Me, T("Διάλεξε φάκελο", "Choose a folder"), T("Γράψε ολόκληρη τη διαδρομή, για παράδειγμα C:\Λήψεις", "Type the whole path, for example C:\Downloads"))
        End If
        MyBase.OnFormClosing(e)
    End Sub
End Class

Public Class ConvertDialog
    Inherits Dlg
    Private ReadOnly _kinds As List(Of PackFormat) = Formats.Creatable()
    Private ReadOnly _kind As ComboBox
    Private ReadOnly _level As New Steps(PackPage.LevelNames(), 2) With {.Width = 380}
    Private ReadOnly _pass As TextBox = Theme.Box(380)
    Private ReadOnly _bin As CheckBox = Theme.Tick(T("Τα παλιά στον Κάδο Ανακύκλωσης, μόνο αν όλα πάνε καλά", "Move the old ones to the Recycle Bin, only if all goes well"))
    Public ReadOnly Property Request As PackRequest
        Get
            Return New PackRequest With {.FormatId = _kinds(_kind.SelectedIndex).Id, .Level = _level.Value, .Password = If(_pass.Enabled, _pass.Text, ""), .RemoveSources = _bin.Checked}
        End Get
    End Property
    Public Sub New(files As IReadOnlyList(Of String))
        MyBase.New(T("Μετατροπή", "Convert"))
        Say(If(files.Count = 1, Path.GetFileName(files(0)), Fmt.Files(files.Count)), True)
        Say(T("Σε ποιο είδος;", "Into which format?"))
        _kind = Theme.Combo(_kinds.Select(Function(k) k.Name & "  –  " & k.About), 0, 380)
        Dim first = If(files(0).EndsWith(".zip", StringComparison.OrdinalIgnoreCase), "7z", "zip")
        Body.Controls.Add(_kind)
        Body.Controls.Add(Theme.Txt(T("Συμπίεση", "Compression"))) : Body.Controls.Add(_level) : Levels(_kinds, _kind, _level, 2)
        Body.Controls.Add(Theme.Txt(T("Κωδικός για το νέο (αν θέλεις)", "Password for the new one (optional)"))) : Body.Controls.Add(_pass)
        AddHandler _kind.SelectedIndexChanged, Sub()
                                                   _pass.Enabled = _kinds(_kind.SelectedIndex).Password
                                               End Sub
        _kind.SelectedIndex = _kinds.FindIndex(Function(k) k.Id = first)
        Body.Controls.Add(_bin)
        Finish(T("Μετατροπή", "Convert"), Look.Pack)
    End Sub
End Class

''' <summary>One more line for the right-click menu.</summary>
Public Class QuickDialog
    Inherits Dlg
    Private ReadOnly _kinds As List(Of PackFormat) = Formats.Creatable()
    Private ReadOnly _kind As ComboBox
    Private ReadOnly _level As New Steps(PackPage.LevelNames(), 4) With {.Width = 380}
    Public ReadOnly Property Quick As String
        Get
            Return _kinds(_kind.SelectedIndex).Id & ":" & _level.Value
        End Get
    End Property
    Friend Sub Choose(id As String)
        _kind.SelectedIndex = _kinds.FindIndex(Function(k) k.Id = id)
    End Sub
    Public Sub New()
        MyBase.New(T("Νέα εντολή στο δεξί κλικ", "New command in the right-click menu"))
        Say(T("Σε ποιο είδος να συμπιέζει αμέσως;", "Which format should it compress to at once?"))
        _kind = Theme.Combo(_kinds.Select(Function(k) k.Name & "  –  " & k.About), 0, 380)
        _kind.MaxDropDownItems = 20
        Body.Controls.Add(_kind) : Body.Controls.Add(Theme.Txt(T("Συμπίεση", "Compression"))) : Body.Controls.Add(_level) : Levels(_kinds, _kind, _level, 4)
        Finish(T("Προσθήκη", "Add"))
    End Sub
End Class

Public Class SplitDialog
    Inherits Dlg
    Private ReadOnly _size As ComboBox = Theme.Combo({"25 MB", "100 MB", "700 MB", "4 GB (FAT32)"}, 1, 200)
    Private ReadOnly _custom As TextBox = Theme.Box(200)
    Private ReadOnly _box As TextBox
    Public ReadOnly Property Folder As String
        Get
            Return _box.Text.Trim()
        End Get
    End Property
    Public ReadOnly Property Bytes As Long
        Get
            Return If(_custom.Text.Trim() = "", {25L << 20, 100L << 20, 700L << 20, (4L << 30) - 1}(_size.SelectedIndex), PackPage.ParseSize(_custom.Text))
        End Get
    End Property
    Public Sub New(file As String)
        MyBase.New(T("Κόψιμο σε κομμάτια", "Split into pieces"))
        Say(Path.GetFileName(file), True)
        Say(T("Μέγεθος: ", "Size: ") & Fmt.Size(New FileInfo(file).Length))
        Body.Controls.Add(Theme.Txt(T("Κάθε κομμάτι", "Each piece"))) : Body.Controls.Add(_size)
        Body.Controls.Add(Theme.Txt(T("ή δικό σου μέγεθος, π.χ. 50 MB", "or your own size, for example 50 MB"))) : Body.Controls.Add(_custom)
        Body.Controls.Add(Theme.Txt(T("Φάκελος", "Folder")))
        _box = FolderRow(Path.GetDirectoryName(file))
        Finish(T("Κόψιμο", "Split"), Look.Pack)
    End Sub
    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If DialogResult = DialogResult.OK AndAlso (Bytes <= 0 OrElse Not Directory.Exists(Folder)) Then
            e.Cancel = True : Notice.Show(Me, If(Bytes <= 0, T("Δεν κατάλαβα το μέγεθος", "The size is not clear"), T("Ο φάκελος δεν υπάρχει", "The folder doesn't exist")), If(Bytes <= 0, T("Γράψε κάτι σαν 50 MB ή 2 GB.", "Type something like 50 MB or 2 GB."), Folder))
        End If
        MyBase.OnFormClosing(e)
    End Sub
End Class

Public Class HashDialog
    Inherits Dlg
    Public Sub New(file As String, sums As List(Of (Name As String, Value As String)))
        MyBase.New(T("Έλεγχος γνησιότητας", "Checksums"))
        Say(Path.GetFileName(file), True)
        Dim table As New TableLayoutPanel With {.ColumnCount = 3, .AutoSize = True, .Margin = New Padding(0, 0, 0, 10)}
        For Each s In sums
            Dim value = s.Value, box = Theme.Box(430), copy As New Btn("", "copy", Look.Ghost, Sub() Clipboard.SetText(value)) With {.Margin = New Padding(4, 0, 0, 4), .AccessibleName = T("Αντιγραφή ", "Copy ") & s.Name}
            box.Text = value : box.ReadOnly = True : box.Font = New Font("Consolas", 9.5F) : box.AccessibleName = s.Name
            Dim l = Theme.Txt(s.Name, c:=Theme.Muted)
            l.Anchor = AnchorStyles.Left : l.Margin = New Padding(0, 0, 14, 4)
            table.Controls.Add(l) : table.Controls.Add(box) : table.Controls.Add(copy)
        Next
        Body.Controls.Add(table)
        Say(T("Επικόλλησε εδώ αυτό που γράφει η σελίδα από όπου το κατέβασες:", "Paste here what the page you downloaded it from says:"))
        Dim mine = Theme.Box(560), result = Theme.Txt(" ", 10.5F, True)
        AddHandler mine.TextChanged, Sub()
                                         Dim want = New String(mine.Text.Where(Function(c) Uri.IsHexDigit(c)).ToArray())
                                         Dim hit = sums.FirstOrDefault(Function(s) s.Value.Equals(mine.Text.Trim(), StringComparison.OrdinalIgnoreCase) OrElse s.Value.Equals(want, StringComparison.OrdinalIgnoreCase))
                                         result.Text = If(mine.Text.Trim() = "", " ", If(hit.Name <> "", T("Ταιριάζει (", "It matches (") & hit.Name & T("). Το αρχείο είναι σωστό.", "). The file is right."), T("Δεν ταιριάζει με κανένα.", "It matches none of them.")))
                                         result.ForeColor = If(hit.Name <> "", Theme.Green, Theme.Red)
                                     End Sub
        Body.Controls.Add(mine) : Body.Controls.Add(result)
        AddButton(T("Κλείσιμο", "Close"), DialogResult.Cancel) : Body.Controls.Add(Buttons)
        ActiveControl = mine
    End Sub
End Class

''' <summary>Same files found in a folder: what is ticked goes to the Recycle Bin.</summary>
Public Class DuplicatesForm
    Inherits ZoomForm
    Private ReadOnly _g As New Grid()
    Private ReadOnly _rows As New List(Of (File As FileInfo, Group As Integer))
    Private ReadOnly _on As New HashSet(Of Integer)
    Private ReadOnly _del As New Btn("", "trash", Look.Pack)

    Public Sub New(groups As List(Of List(Of FileInfo)))
        Text = T("Διπλά αρχεία", "Duplicate files") : Icon = Program.AppIcon
        AutoScaleDimensions = New SizeF(96, 96) : AutoScaleMode = AutoScaleMode.Dpi : Font = New Font("Segoe UI", 9.75F)
        StartPosition = FormStartPosition.CenterParent : ClientSize = New Size(860, 540) : MinimumSize = New Size(560, 360) : BackColor = Theme.Back : ShowInTaskbar = False
        For i = 0 To groups.Count - 1
            For Each f In groups(i) : _rows.Add((f, i)) : Next
        Next
        Dim lost = groups.Sum(Function(x) x(0).Length * (x.Count - 1))
        Dim lay As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 3, .Padding = New Padding(16)}
        lay.RowStyles.Add(New RowStyle(SizeType.AutoSize)) : lay.RowStyles.Add(New RowStyle(SizeType.Percent, 100)) : lay.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Dim head = Theme.Txt(Fmt.Count(groups.Count, "ομάδα", "ομάδες", "group", "groups") & T(" με ίδια αρχεία. Τα περιττά πιάνουν ", " of identical files. The extra copies take ") & Fmt.Size(lost) & ".", 10.5F)
        lay.Controls.Add(head)
        _g.Col("tick", "", 6, minimum:=36) : _g.Col("name", T("Όνομα", "Name"), 30) : _g.Col("folder", T("Φάκελος", "Folder"), 46) : _g.Col("size", T("Μέγεθος", "Size"), 12, True) : _g.Col("date", T("Ημερομηνία", "Date"), 16)
        _g.RowCount = _rows.Count
        AddHandler _g.CellValueNeeded, Sub(s, e)
                                           Dim f = _rows(e.RowIndex).File
                                           e.Value = {"", f.Name, f.DirectoryName, Fmt.Size(f.Length), f.LastWriteTime.ToString("d", Fmt.Culture)}(e.ColumnIndex)
                                       End Sub
        AddHandler _g.CellPainting, Sub(s, e)
                                        If e.RowIndex < 0 Then Return
                                        If _rows(e.RowIndex).Group Mod 2 = 1 AndAlso (e.State And DataGridViewElementStates.Selected) = 0 Then e.CellStyle.BackColor = Theme.Mix(Theme.Card, Theme.Back, 0.8)
                                        If e.ColumnIndex <> 0 Then Return
                                        e.PaintBackground(e.CellBounds, True)
                                        Dim size1 = CheckBoxRenderer.GetGlyphSize(e.Graphics, VisualStyles.CheckBoxState.CheckedNormal)
                                        CheckBoxRenderer.DrawCheckBox(e.Graphics, New Point(e.CellBounds.X + (e.CellBounds.Width - size1.Width) \ 2, e.CellBounds.Y + (e.CellBounds.Height - size1.Height) \ 2), If(_on.Contains(e.RowIndex), VisualStyles.CheckBoxState.CheckedNormal, VisualStyles.CheckBoxState.UncheckedNormal))
                                        e.Handled = True
                                    End Sub
        AddHandler _g.CellClick, Sub(s, e)
                                     If e.RowIndex >= 0 AndAlso e.ColumnIndex = 0 Then Toggle(e.RowIndex)
                                 End Sub
        AddHandler _g.CellDoubleClick, Sub(s, e)
                                           If e.RowIndex >= 0 AndAlso e.ColumnIndex > 0 Then Shell.Reveal(_rows(e.RowIndex).File.FullName)
                                       End Sub
        AddHandler _g.KeyDown, Sub(s, e)
                                   If e.KeyCode = Keys.Space Then
                                       For Each i In _g.Chosen : Toggle(i) : Next
                                       e.Handled = True
                                   End If
                               End Sub
        lay.Controls.Add(_g)
        Dim bar1 As New FlowLayoutPanel With {.AutoSize = True, .Margin = New Padding(0, 12, 0, 0)}
        bar1.Controls.Add(New Btn(T("Διάλεξε όλα εκτός από το παλιότερο", "Tick all but the oldest"), "check", Look.Plain, Sub()
                                                                                                                             _on.Clear()
                                                                                                                             For i = 1 To _rows.Count - 1
                                                                                                                                 If _rows(i).Group = _rows(i - 1).Group Then _on.Add(i)
                                                                                                                             Next
                                                                                                                             Fresh()
                                                                                                                         End Sub))
        AddHandler _del.Click, Sub() Remove()
        bar1.Controls.Add(_del)
        Dim close1 As New Btn(T("Κλείσιμο", "Close"), "", Look.Plain, Sub() Close())
        bar1.Controls.Add(close1) : CancelButton = close1
        lay.Controls.Add(bar1) : Controls.Add(lay)
        Fresh()
    End Sub
    Private Sub Toggle(i As Integer)
        If Not _on.Remove(i) Then _on.Add(i)
        Fresh()
    End Sub
    Private Sub Fresh()
        _del.Enabled = _on.Count > 0
        _del.Text = T("Στον Κάδο", "To the Recycle Bin") & If(_on.Count = 0, "", " (" & _on.Count & ", " & Fmt.Size(_on.Sum(Function(i) _rows(i).File.Length)) & ")")
        _g.Invalidate()
    End Sub
    Private Sub Remove()
        ' never every copy of the same file without a warning
        If _rows.Select(Function(r, i) (r.Group, i)).GroupBy(Function(x) x.Group).Any(Function(gr) gr.All(Function(x) _on.Contains(x.i))) AndAlso
            Not Notice.Ask(Me, T("Θα φύγουν και όλα τα αντίγραφα κάποιου αρχείου", "Some file would lose all its copies"), T("Σε μία τουλάχιστον ομάδα έχεις διαλέξει όλα τα αρχεία, οπότε δεν θα μείνει κανένα.", "In at least one group you ticked every file, so none would be left."), T("Να φύγουν όλα", "Remove them all"), True) Then Return
        Dim files = _on.Select(Function(i) _rows(i).File.FullName).ToList()
        ProgressForm.Run(Me, T("Στον Κάδο Ανακύκλωσης", "To the Recycle Bin"), Sub(w) Trash.Send(files))
        For i = _rows.Count - 1 To 0 Step -1
            If Not File.Exists(_rows(i).File.FullName) Then _rows.RemoveAt(i)
        Next
        For i = _rows.Count - 1 To 0 Step -1
            Dim gr = _rows(i).Group
            If _rows.Where(Function(r) r.Group = gr).Count() < 2 Then _rows.RemoveAt(i)
        Next
        _on.Clear() : _g.ClearSelection() : _g.RowCount = _rows.Count
        Fresh()
        If _rows.Count = 0 Then Close()
    End Sub
End Class

''' <summary>Runs one job in the background with bar, pause and cancel. Appears only when the job takes longer than a moment.</summary>
Public Class ProgressForm
    Inherits ZoomForm
    Private ReadOnly _w As New Work()
    Private ReadOnly _job As Action(Of Work)
    Private ReadOnly _stage As Label = Theme.Txt(" ", 11.5F, True)
    Private ReadOnly _file As New Label With {.AutoSize = False, .Height = 20, .Dock = DockStyle.Fill, .AutoEllipsis = True, .ForeColor = Theme.Muted, .UseMnemonic = False}
    Private ReadOnly _bar As New Bar With {.Dock = DockStyle.Fill, .Margin = New Padding(0, 8, 0, 6)}
    Private ReadOnly _time As Label = Theme.Txt(" ", c:=Theme.Muted)
    Private ReadOnly _text As Label = Theme.Txt("")
    Private ReadOnly _pause As New Btn(T("Παύση", "Pause"), "pause")
    Private ReadOnly _stop As New Btn(T("Άκυρο", "Cancel"), "x")
    Private ReadOnly _slow As CheckBox = Theme.Tick(T("Σιγά, για να δουλεύω άνετα", "Go easy while I work"))
    Private WithEvents _t As New Timer With {.Interval = 60}
    Private ReadOnly _clock As New Diagnostics.Stopwatch()
    Private _done As Boolean, _shown As Boolean, _since As Double = -1
    Private _asking As Notice
    ''' <summary>The main window, when it leaves the screen while this one works.</summary>
    Private _main As MainForm
    Private Declare Function FlashWindow Lib "user32.dll" (h As IntPtr, invert As Boolean) As Boolean
    Public Property Ok As Boolean
    Public Shared Property LowPriority As Boolean

    Private Sub New(title As String, job As Action(Of Work), pack As Boolean)
        _job = job : Text = title & " – OmniArchiver" : Icon = Program.AppIcon
        AutoScaleDimensions = New SizeF(96, 96) : AutoScaleMode = AutoScaleMode.Dpi : Font = New Font("Segoe UI", 9.75F)
        FormBorderStyle = FormBorderStyle.FixedSingle : MaximizeBox = False : MinimizeBox = True : ClientSize = New Size(520, 172) : BackColor = Theme.Back : ForeColor = Theme.Ink
        StartPosition = FormStartPosition.CenterParent : Opacity = 0
        _bar.Fill1 = If(pack, Theme.Orange, Theme.Green)
        Dim lay As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 1, .Padding = New Padding(20, 16, 20, 12)}
        _text.MaximumSize = New Size(480, 0) : _text.Visible = False
        Dim foot As New TableLayoutPanel With {.Dock = DockStyle.Top, .ColumnCount = 3, .AutoSize = True, .Margin = New Padding(0, 10, 0, 0)}
        foot.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100)) : foot.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize)) : foot.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        _slow.Checked = LowPriority : _w.LowPriority = LowPriority : _slow.Anchor = AnchorStyles.Left
        AddHandler _slow.CheckedChanged, Sub() _w.LowPriority = _slow.Checked
        AddHandler _pause.Click, Sub()
                                     _w.Paused = Not _w.Paused
                                     _pause.Text = If(_w.Paused, T("Συνέχεια", "Continue"), T("Παύση", "Pause")) : _pause.Icon1 = If(_w.Paused, "play", "pause")
                                     If _w.Paused Then _clock.Stop() Else _clock.Start()
                                 End Sub
        AddHandler _stop.Click, Sub() Close()
        _stop.Margin = New Padding(0)
        foot.Controls.Add(_slow, 0, 0) : foot.Controls.Add(_pause, 1, 0) : foot.Controls.Add(_stop, 2, 0)
        For Each c In New Control() {_stage, _file, _bar, _time, _text, foot} : lay.Controls.Add(c) : Next
        CancelButton = _stop
        Controls.Add(lay)
        _w.KnownPasswords = AddressOf Vault.Passwords
        _w.AskPassword = Function(name, wrong) CStr(Invoke(Function() AskPassword(name, wrong)))
        _w.AskOverwrite = Function(n, example) CType(Invoke(Function() AskOverwrite(n, example)), Overwrite)
    End Sub

    Private Function AskPassword(name As String, wrong As Boolean) As String
        Reveal()
        _clock.Stop()
        Using d As New PasswordDialog(name, wrong)
            Dim r = If(d.ShowDialog(Me) = DialogResult.OK, d.Password, Nothing)
            _clock.Start()
            If r IsNot Nothing AndAlso d.Keep Then _keepName = name : _keepPassword = r Else _keepPassword = ""
            Return r
        End Using
    End Function
    Private _keepName As String = "", _keepPassword As String = ""

    Private Function AskOverwrite(n As Integer, example As String) As Overwrite
        Reveal()
        _clock.Stop()
        Using d As New OverwriteDialog(n, example)
            d.ShowDialog(Me)
            _clock.Start()
            Return d.Answer
        End Using
    End Function

    ''' <summary>X, Cancel and Esc all end here. The job goes on until the answer is yes.</summary>
    Private Sub AskToStop()
        If _asking IsNot Nothing OrElse _w.Token.IsCancellationRequested Then Return
        Reveal()
        If WindowState = FormWindowState.Minimized Then WindowState = FormWindowState.Normal
        _asking = Notice.Question(T("Να σταματήσει;", "Stop it?"), T("Δεν έχει τελειώσει ακόμη. Αν το σταματήσεις, την άλλη φορά θα ξεκινήσει από την αρχή.", "It has not finished yet. If you stop it, next time it starts from the beginning."), T("Ναι, σταμάτα", "Yes, stop"), T("Όχι, συνέχισε", "No, go on"))
        Dim yes = _asking.ShowDialog(Me) = DialogResult.OK
        _asking.Dispose() : _asking = Nothing
        If yes AndAlso Not _done Then CancelJob()
    End Sub

    ''' <summary>The job ended while the question was open: the question goes away by itself.</summary>
    Private Async Function NoQuestion() As Task
        _done = True
        While _asking IsNot Nothing
            _asking.DialogResult = DialogResult.Cancel
            Await Task.Delay(30)
        End While
    End Function

    Private Sub CancelJob()
        _w.Cancel() : _stop.Enabled = False : _pause.Enabled = False : _stage.Text = T("Σταματάει…", "Stopping…")
    End Sub

    Private Sub Reveal()
        If WindowState = FormWindowState.Minimized AndAlso (_done OrElse Not _shown) Then WindowState = FormWindowState.Normal
        If _shown Then Return
        _shown = True : Opacity = 1
        If _main IsNot Nothing Then _main.Hide() : Activate()
    End Sub

    ''' <summary>The main window returns before this one goes, minimized if this one was.</summary>
    Private Sub BringMainBack()
        If _main Is Nothing OrElse _main.Visible Then Return
        If WindowState = FormWindowState.Minimized Then
            _main.WindowState = FormWindowState.Minimized : _main.Show() : FlashWindow(_main.Handle, True)
        Else
            _main.Show() : _main.Activate()
        End If
    End Sub

    Protected Overrides Async Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _clock.Start() : _t.Start()
        Try
            Await Task.Run(Sub() _job(_w))
            Await NoQuestion()
            Ok = True
            ' the password fitted, so it is worth keeping
            If _keepPassword <> "" Then Vault.Put(_keepName, _keepPassword)
            If _w.Warnings.Count = 0 Then Close() Else Finish(T("Έγινε, με μια παρατήρηση", "Done, with a remark"), String.Join(vbCrLf, _w.Warnings.Distinct()), False)
        Catch ex As OperationCanceledException
            CloseAfterCancel()
        Catch ex As UserException
            Finish(T("Δεν ολοκληρώθηκε", "It did not finish"), ex.Message, True)
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is System.ComponentModel.Win32Exception
            Finish(T("Δεν ολοκληρώθηκε", "It did not finish"), ex.Message, True)
        End Try
    End Sub

    Private Async Sub CloseAfterCancel()
        Await NoQuestion()
        Close()
    End Sub
    Private Async Sub Finish(title As String, message As String, bad As Boolean)
        _t.Stop()
        Await NoQuestion()
        _stage.Text = title : _stage.ForeColor = If(bad, Theme.Red, Theme.Ink) : _text.Text = message
        _file.Text = _w.FileName : _file.Visible = bad AndAlso _w.FileName <> "" : _bar.Visible = False : _time.Visible = False : _text.Visible = True : _pause.Visible = False : _slow.Visible = False
        _stop.Text = T("Κλείσιμο", "Close") : _stop.Icon1 = "" : _stop.Enabled = True
        ClientSize = New Size(ClientSize.Width, Math.Max(ClientSize.Height, _text.PreferredHeight + Theme.Px(Me, 130)))
        Reveal() : _stop.Focus()
        If SelfTest.Running Then SelfTest.Errors.Add(title & ": " & message) : Close()
        If WindowState = FormWindowState.Minimized Then WindowState = FormWindowState.Normal
    End Sub

    Private Sub Tick(sender As Object, e As EventArgs) Handles _t.Tick
        If _done OrElse IsDisposed Then Return
        If Not _shown AndAlso _clock.ElapsedMilliseconds > If(_main Is Nothing, 350, 700) Then Reveal()
        Dim gone = "  ·  " & T("πέρασαν ", "elapsed ") & Fmt.Clock(_clock.Elapsed)
        If _w.Paused Then _time.Text = T("Σε παύση", "Paused") & gone : Return
        If _w.Token.IsCancellationRequested Then Return
        Dim p = _w.Percent, s = _clock.Elapsed.TotalSeconds
        _bar.Show1(p) : _stage.Text = _w.Stage & If(_w.Stage = "", " ", "…") : _file.Text = _w.FileName
        If p > 0 AndAlso _since < 0 Then _since = s
        Dim left1 = If(p >= 1 AndAlso s - _since > 2, T("μένουν περίπου ", "about ") & Fmt.Time((s - _since) * (100 - p) / p) & T("", " left"), T("υπολογίζω πόσο μένει…", "working out the time left…"))
        _time.Text = If(p < 0, gone.TrimStart(" "c, "·"c), CInt(Math.Floor(p)) & "%" & gone & "  ·  " & left1)
        If p >= 0 AndAlso Not IsDisposed Then
            Dim title = CInt(Math.Floor(p)) & "% – " & _w.Stage
            If Text <> title Then Text = title
        End If
    End Sub

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If Not _done Then
            e.Cancel = True
            If e.CloseReason = CloseReason.WindowsShutDown OrElse e.CloseReason = CloseReason.TaskManagerClosing Then CancelJob() Else AskToStop()
        Else
            _t.Stop() : BringMainBack()
        End If
        MyBase.OnFormClosing(e)
    End Sub
    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then _t.Dispose()
        MyBase.Dispose(disposing)
    End Sub

    ''' <summary>
    ''' True when the job finished. Errors have been shown already. Instead of the main window only this one is on the
    ''' screen while it works, except for short steps (stay), such as opening an archive.
    ''' </summary>
    Public Shared Function Run(owner As IWin32Window, title As String, job As Action(Of Work), Optional pack As Boolean = False, Optional stay As Boolean = False) As Boolean
        Using f As New ProgressForm(title, job, pack)
            If Not stay Then f._main = TryCast(owner, MainForm)
            If owner Is Nothing Then f.StartPosition = FormStartPosition.CenterScreen
            If owner IsNot Nothing AndAlso f._main Is Nothing Then f.ShowInTaskbar = False : f.MinimizeBox = False
            f.ShowDialog(owner)
            Return f.Ok
        End Using
    End Function
End Class
