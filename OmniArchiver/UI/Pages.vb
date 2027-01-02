Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

''' <summary>One page of the main window.</summary>
Public Class Page
    Inherits TableLayoutPanel
    Protected ReadOnly Main As MainForm
    Public Sub New(main As MainForm)
        Me.Main = main
        ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        Dock = DockStyle.Fill : ColumnCount = 1 : Padding = New Padding(26, 20, 26, 16) : BackColor = Theme.Back : Visible = False : DoubleBuffered = True
    End Sub
    Public Overridable Sub Opened()
    End Sub
    Protected Function Row(kind As SizeType, Optional size As Single = 0) As Page
        RowStyles.Add(New RowStyle(kind, size)) : RowCount = RowStyles.Count
        Return Me
    End Function
    Protected Shared Function Line(ParamArray items As Control()) As FlowLayoutPanel
        Dim f As New FlowLayoutPanel With {.AutoSize = True, .AutoSizeMode = AutoSizeMode.GrowAndShrink, .WrapContents = False, .Margin = New Padding(0, 0, 0, 10), .BackColor = Color.Transparent}
        f.Controls.AddRange(items)
        Return f
    End Function
End Class

Public Class HomePage
    Inherits Page
    Private ReadOnly _g As New Grid With {.Hint = T("Εδώ θα βρίσκεις τα τελευταία αρχεία που άνοιξες ή έφτιαξες.", "The archives you opened or made last will be here.")}

    Public Sub New(main As MainForm)
        MyBase.New(main)
        Row(SizeType.AutoSize).Controls.Add(Theme.Txt(T("Τι θέλεις να κάνεις;", "What would you like to do?"), 17.0F))
        Dim cards As New TableLayoutPanel With {.Dock = DockStyle.Fill, .ColumnCount = 2, .Margin = New Padding(0, 8, 0, 18)}
        cards.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50)) : cards.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50))
        Dim take As New DropCard("out", T("Αποσυμπίεση", "Extract"), T("Ρίξε εδώ zip, rar, 7z… ή κάνε κλικ", "Drop a zip, rar, 7z… here, or click"), False) With {.Margin = New Padding(0, 0, 9, 0)}
        Dim pack As New DropCard("in", T("Συμπίεση", "Compress"), T("Ρίξε εδώ αρχεία και φακέλους ή κάνε κλικ", "Drop files and folders here, or click"), True) With {.Margin = New Padding(9, 0, 0, 0)}
        AddHandler take.Click, Sub()
                                   Dim f = Pick.Files(main, T("Ποιο αρχείο;", "Which archive?"), True)
                                   If f.Length > 0 Then main.TakeOut(f)
                               End Sub
        AddHandler take.Dropped, Sub(f) main.TakeOut(f)
        AddHandler pack.Click, Sub() main.Go("pack")
        AddHandler pack.Dropped, Sub(f) main.PackFiles(f)
        cards.Controls.Add(take, 0, 0) : cards.Controls.Add(pack, 1, 0)
        Row(SizeType.Percent, 52).Controls.Add(cards)
        Row(SizeType.AutoSize).Controls.Add(Theme.Txt(T("Πρόσφατα", "Recent"), 11.5F, True))
        _g.Col("name", T("Όνομα", "Name"), 40) : _g.Col("folder", T("Φάκελος", "Folder"), 60)
        _g.MultiSelect = False : _g.ColumnHeadersVisible = False
        AddHandler _g.CellValueNeeded, Sub(s, e)
                                           If e.RowIndex >= main.Prefs.Recent.Count Then Return
                                           Dim f = main.Prefs.Recent(e.RowIndex)
                                           e.Value = If(e.ColumnIndex = 0, Path.GetFileName(f), Path.GetDirectoryName(f))
                                       End Sub
        AddHandler _g.CellPainting, Sub(s, e)
                                        If e.RowIndex >= 0 AndAlso e.ColumnIndex = 1 Then e.CellStyle.ForeColor = Theme.Muted : e.CellStyle.SelectionForeColor = Theme.Muted
                                    End Sub
        AddHandler _g.CellDoubleClick, Sub(s, e) If e.RowIndex >= 0 Then OpenRow()
        AddHandler _g.KeyDown, Sub(s, e)
                                   If e.KeyCode = Keys.Enter Then e.Handled = True : BeginInvoke(Sub() OpenRow())
                                   If e.KeyCode = Keys.Delete Then Forget()
                               End Sub
        AddHandler _g.CellMouseClick, Sub(s, e)
                                          If e.Button = MouseButtons.Right AndAlso e.RowIndex >= 0 Then
                                              MenuLook.Make((T("Άνοιγμα", "Open"), AddressOf OpenRow), (T("Ο φάκελός του", "Show in folder"), Sub() Shell.Reveal(main.Prefs.Recent(_g.CurrentRow.Index))), (T("Βγάλ' το από τη λίστα", "Remove from this list"), AddressOf Forget)).Show(Cursor.Position)
                                          End If
                                      End Sub
        Row(SizeType.Percent, 48).Controls.Add(_g)
    End Sub
    Private Sub OpenRow()
        If _g.CurrentRow IsNot Nothing Then Main.OpenArchive(Main.Prefs.Recent(_g.CurrentRow.Index))
    End Sub
    Private Sub Forget()
        If _g.CurrentRow Is Nothing Then Return
        Main.Prefs.Recent.RemoveAt(_g.CurrentRow.Index) : Main.Prefs.Save() : Opened()
    End Sub
    Public Overrides Sub Opened()
        Main.Prefs.Recent.RemoveAll(Function(f) f Is Nothing OrElse Not File.Exists(f))
        _g.RowCount = Main.Prefs.Recent.Count
        _g.ClearSelection() : _g.Invalidate()
    End Sub
End Class

Public Class ToolsPage
    Inherits Page
    Public Sub New(main As MainForm)
        MyBase.New(main)
        Row(SizeType.AutoSize).Controls.Add(Theme.Txt(T("Εργαλεία", "Tools"), 17.0F))
        Dim t1 As New TableLayoutPanel With {.Dock = DockStyle.Top, .ColumnCount = 2, .AutoSize = True, .Margin = New Padding(0, 8, 0, 0)}
        t1.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50)) : t1.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50))
        Dim i = 0
        For Each x In {
            ("swap", T("Μετατροπή", "Convert"), T("Κάνε ένα rar ή iso σε zip, 7z και άλλα", "Turn a rar or iso into zip, 7z and others"), CType(AddressOf Convert, Action)),
            ("check", T("Έλεγχος αρχείων", "Test archives"), T("Δες αν ένα συμπιεσμένο είναι χαλασμένο", "Find out if an archive is damaged"), AddressOf Test),
            ("hash", T("Έλεγχος γνησιότητας", "Checksums"), T("MD5, SHA-1, SHA-256… και σύγκριση", "MD5, SHA-1, SHA-256… and compare"), AddressOf Hash),
            ("twins", T("Διπλά αρχεία", "Duplicate files"), T("Βρες ίδια αρχεία που πιάνουν χώρο", "Find identical files that waste space"), AddressOf Twins),
            ("cut", T("Κόψιμο σε κομμάτια", "Split into pieces"), T("Για email ή για στικάκι FAT32", "For email or a FAT32 stick"), AddressOf Split),
            ("join", T("Ένωση κομματιών", "Join pieces"), T("Από .001, .002… πάλι ένα αρχείο", "From .001, .002… back to one file"), AddressOf Join),
            ("dice", T("Νέος κωδικός", "New password"), T("Δυνατός κωδικός, έτοιμος για αντιγραφή", "A strong password, ready to copy"), Sub() NewPassword(main)),
            ("fire", T("Οριστική διαγραφή", "Delete for good"), T("Σβήνει αρχεία ώστε να μην ανακτώνται", "Wipes files so they can't be recovered"), AddressOf Wipe),
            ("mend", T("Επισκευή .omni", "Repair .omni"), T("Αν χάλασε και έχει recovery record", "If it is damaged and has a recovery record"), AddressOf Mend)}
            If x.Item1 = "mend" AndAlso Not Toolbox.Has("omni") Then Continue For
            t1.Controls.Add(New Tile(x.Item1, x.Item2, x.Item3, x.Item4) With {.Margin = New Padding(If(i Mod 2 = 0, 0, 7), 0, If(i Mod 2 = 0, 7, 0), 14)}, i Mod 2, i \ 2)
            i += 1
        Next
        Row(SizeType.Percent, 100).Controls.Add(t1)
    End Sub

    Private Sub Convert()
        Dim f = Pick.Files(Main, T("Ποια να μετατρέψω;", "Which ones to convert?"), True)
        If f.Length > 0 Then Main.ConvertFiles(f)
    End Sub
    Private Sub Test()
        Dim f = Pick.Files(Main, T("Ποια να ελέγξω;", "Which ones to test?"), True)
        If f.Length > 0 Then Main.TestFiles(f)
    End Sub
    Private Sub Mend()
        Dim f = Pick.Files(Main, T("Ποιο .omni να επισκευάσω;", "Which .omni to repair?"), many:=False, onlyOmni:=True)
        If f.Length > 0 Then MendFile(f(0))
    End Sub
    Public Sub MendFile(file As String)
        Dim r As (Made As String, Sectors As Long) = ("", 0)
        If Not ProgressForm.Run(Main, T("Επισκευή", "Repairing"), Sub(w) r = Omni.Repair(w, file)) Then Return
        If r.Made = "" Then Main.Notify(T("Δεν βρέθηκε ζημιά στο ", "No damage was found in ") & Path.GetFileName(file) & ".") : Return
        Main.Notify(T("Επισκευάστηκε: ", "Repaired: ") & Path.GetFileName(r.Made) & If(r.Sectors > 0, T("  ·  διορθώθηκαν ", "  ·  mended ") & Fmt.Size(r.Sectors * 4096), "") & T(". Το χαλασμένο έμεινε όπως ήταν.", ". The damaged one was left as it was."), T("Άνοιγμα", "Open it"), Sub() Main.OpenArchive(r.Made))
    End Sub
    Private Sub Hash()
        Dim f = Pick.Files(Main, T("Ποιο αρχείο;", "Which file?"), many:=False)
        If f.Length > 0 Then ShowHash(Main, f(0))
    End Sub
    Public Shared Sub ShowHash(owner As IWin32Window, file As String)
        Dim sums As List(Of (Name As String, Value As String)) = Nothing
        If Not ProgressForm.Run(owner, T("Υπολογισμός", "Calculating"), Sub(w)
                                                                            w.Stage = T("Υπολογισμός", "Calculating")
                                                                            sums = FileTools.Hashes(w, file)
                                                                        End Sub) Then Return
        Using d As New HashDialog(file, sums) : d.ShowDialog(owner) : End Using
    End Sub
    Private Sub Twins()
        Dim folder = Pick.Folder(Main, ""), found As List(Of List(Of FileInfo)) = Nothing
        If folder = "" OrElse Not ProgressForm.Run(Main, T("Διπλά αρχεία", "Duplicate files"), Sub(w) found = FileTools.Duplicates(w, folder)) Then Return
        If found.Count = 0 Then Main.Notify(T("Δεν βρέθηκαν διπλά αρχεία.", "No duplicate files were found.")) : Return
        Using d As New DuplicatesForm(found) : d.ShowDialog(Main) : End Using
    End Sub
    Private Sub Split()
        Dim f = Pick.Files(Main, T("Ποιο να κόψω;", "Which file to split?"), many:=False)
        If f.Length = 0 Then Return
        Using d As New SplitDialog(f(0))
            If d.ShowDialog(Main) <> DialogResult.OK Then Return
            Dim n = 0, size = d.Bytes, folder = d.Folder
            If ProgressForm.Run(Main, T("Κόψιμο", "Splitting"), Sub(w) n = FileTools.Split(w, f(0), size, folder), True) Then
                Main.Notify(T("Έγιναν ", "Made ") & n & T(" κομμάτια.", " pieces."), T("Άνοιγμα φακέλου", "Open folder"), Sub() Shell.Reveal(Path.Combine(folder, Path.GetFileName(f(0)) & ".001")))
            End If
        End Using
    End Sub
    Private Sub Join()
        Dim f = Pick.Files(Main, T("Διάλεξε ένα από τα κομμάτια (.001, .002…)", "Choose any of the pieces (.001, .002…)"), many:=False)
        If f.Length = 0 Then Return
        Dim made = ""
        If ProgressForm.Run(Main, T("Ένωση", "Joining"), Sub(w) made = FileTools.Join(w, f(0), Path.GetDirectoryName(f(0)))) Then
            Main.Notify(T("Έτοιμο: ", "Ready: ") & Path.GetFileName(made), T("Άνοιγμα φακέλου", "Open folder"), Sub() Shell.Reveal(made))
        End If
    End Sub
    Public Shared Sub NewPassword(main As MainForm)
        Dim p = FileTools.NewPassword(16)
        Clipboard.SetText(p)
        main.Notify(T("Αντιγράφηκε: ", "Copied: ") & p, T("Άλλον", "Another"), Sub() NewPassword(main))
    End Sub
    Private Sub Wipe()
        Dim f = Pick.Files(Main, T("Τι να σβήσω για πάντα;", "What to delete for good?"))
        If f.Length = 0 Then Return
        If Not Notice.Ask(Main, T("Θα σβηστούν για πάντα: ", "These will be gone forever: ") & Fmt.Files(f.Length), String.Join(vbCrLf, f.Take(8).Select(Function(x) Path.GetFileName(x))) & If(f.Length > 8, vbCrLf & "…", "") & vbCrLf & vbCrLf &
                T("Δεν πάνε στον Κάδο και δεν γυρίζουν πίσω. Σε SSD και στικάκια κάποια ίχνη μπορεί να μείνουν, γιατί ο δίσκος γράφει αλλού.", "They skip the Recycle Bin and can't come back. On SSDs and USB sticks some traces may stay, because the drive writes elsewhere."), T("Σβήσ' τα", "Delete them"), True) Then Return
        If ProgressForm.Run(Main, T("Οριστική διαγραφή", "Deleting for good"), Sub(w) FileTools.Wipe(w, f), True) Then Main.Notify(T("Σβήστηκαν ", "Deleted ") & Fmt.Files(f.Length) & ".")
    End Sub

    Private Class Tile
        Inherits Control
        Private ReadOnly _icon As String, _about As String
        Private _hot As Boolean
        Public Sub New(icon As String, title As String, about As String, run As Action)
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.Selectable, True)
            _icon = icon : Text = title : _about = about : Height = 76 : Dock = DockStyle.Fill : Cursor = Cursors.Hand : TabStop = True
            AccessibleRole = AccessibleRole.PushButton : AccessibleDescription = about
            AddHandler Click, Sub() run()
            AddHandler KeyDown, Sub(s, e) If e.KeyCode = Keys.Enter OrElse e.KeyCode = Keys.Space Then BeginInvoke(Sub() run())
            AddHandler MouseEnter, Sub()
                                       _hot = True : Invalidate()
                                   End Sub
            AddHandler MouseLeave, Sub()
                                       _hot = False : Invalidate()
                                   End Sub
            AddHandler GotFocus, Sub() Invalidate()
            AddHandler LostFocus, Sub() Invalidate()
        End Sub
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            g.Clear(Btn.SolidBehind(Parent)) : g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
            Using p = Theme.Rounded(New RectangleF(0.5F, 0.5F, Width - 1.5F, Height - 1.5F), Theme.Px(Me, 8)), b As New SolidBrush(If(_hot, Theme.Hover, Theme.Card)), pen1 As New Pen(If(Focused, Theme.Green, Theme.Line))
                g.FillPath(b, p) : g.DrawPath(pen1, p)
            End Using
            Dim ic = Theme.Px(Me, 28), x = Theme.Px(Me, 18)
            Glyph.Draw(g, _icon, New RectangleF(x, (Height - ic) / 2.0F, ic, ic), Theme.Green)
            Dim left = x + ic + Theme.Px(Me, 16), w = Width - left - Theme.Px(Me, 8), flags = TextFormatFlags.NoPrefix Or TextFormatFlags.EndEllipsis
            Using f As New Font("Segoe UI Semibold", 10.5F) : TextRenderer.DrawText(g, Text, f, New Rectangle(left, Theme.Px(Me, 15), w, Theme.Px(Me, 24)), Theme.Ink, flags) : End Using
            TextRenderer.DrawText(g, _about, Font, New Rectangle(left, Theme.Px(Me, 39), w, Theme.Px(Me, 22)), Theme.Muted, flags)
        End Sub
    End Class
End Class

Public Class PasswordsPage
    Inherits Page
    Private ReadOnly _g As New Grid With {.Hint = T("Κανένας αποθηκευμένος κωδικός. Όταν ανοίγεις κλειδωμένο αρχείο, τσέκαρε «Να τον θυμάται».", "No saved passwords. When you open a locked archive, tick ""Remember it"".")}
    Private _show As Boolean
    Public Sub New(main As MainForm)
        MyBase.New(main)
        Row(SizeType.AutoSize).Controls.Add(Theme.Txt(T("Κωδικοί", "Passwords"), 17.0F))
        Dim about = Theme.Txt(T("Δοκιμάζονται μόνοι τους σε κάθε κλειδωμένο αρχείο. Τους κλειδώνει ο λογαριασμός σου στα Windows: σε άλλον υπολογιστή δεν ανοίγουν.", "They are tried by themselves on every locked archive. Your Windows account locks them: they can't be read on another computer."), c:=Theme.Muted)
        about.MaximumSize = New Size(720, 0)
        Row(SizeType.AutoSize).Controls.Add(about)
        Dim eye As Btn = Nothing
        eye = New Btn(T("Να φαίνονται", "Show them"), "eye", Look.Plain, Sub()
                                                                             _show = Not _show : eye.Chosen = _show : _g.Invalidate()
                                                                         End Sub)
        Row(SizeType.AutoSize).Controls.Add(Line(New Btn(T("Προσθήκη", "Add"), "plus", Look.Take, AddressOf AddOne), New Btn(T("Αντιγραφή", "Copy"), "copy", Look.Plain, AddressOf Copy), eye, New Btn(T("Διαγραφή", "Delete"), "trash", Look.Plain, AddressOf Drop)))
        _g.Col("name", T("Για", "For"), 55) : _g.Col("pass", T("Κωδικός", "Password"), 45) : _g.MultiSelect = False
        AddHandler _g.CellValueNeeded, Sub(s, e)
                                           If e.RowIndex >= Vault.All.Count Then Return
                                           Dim v = Vault.All(e.RowIndex)
                                           e.Value = If(e.ColumnIndex = 0, v.Name, If(_show, v.Password, "••••••••"))
                                       End Sub
        Row(SizeType.Percent, 100).Controls.Add(_g)
    End Sub
    Public Overrides Sub Opened()
        _g.RowCount = Vault.All.Count : _g.Invalidate()
    End Sub
    Private Sub AddOne()
        Using d As New InputDialog(T("Νέος κωδικός", "New password"), T("Ποιος είναι ο κωδικός;", "What is the password?"), "", T("Αποθήκευση", "Save"))
            If d.ShowDialog(Main) = DialogResult.OK Then Vault.Put(T("Δικός μου", "My own"), d.Value) : Opened()
        End Using
    End Sub
    Private Sub Copy()
        If _g.CurrentRow IsNot Nothing Then Clipboard.SetText(Vault.All(_g.CurrentRow.Index).Password) : Main.Notify(T("Αντιγράφηκε.", "Copied."))
    End Sub
    Private Sub Drop()
        If _g.CurrentRow Is Nothing Then Return
        Dim v = Vault.All(_g.CurrentRow.Index)
        If Not Notice.Ask(Main, T("Να ξεχάσω αυτόν τον κωδικό;", "Forget this password?"), v.Name, T("Διαγραφή", "Delete"), True) Then Return
        Vault.All.Remove(v) : Vault.Save() : Opened()
    End Sub
End Class

Public Class SettingsPage
    Inherits Page
    Public Sub New(main As MainForm)
        MyBase.New(main)
        AutoScroll = True
        Dim s = main.Prefs
        Row(SizeType.AutoSize).Controls.Add(Theme.Txt(T("Ρυθμίσεις", "Settings"), 17.0F))
        Dim head = Sub(text As String)
                       Dim l = Theme.Txt(text, 11.0F, True)
                       l.Margin = New Padding(0, 14, 0, 6) : Row(SizeType.AutoSize).Controls.Add(l)
                   End Sub
        Dim pair = Function(text As String, c As Control) As Control
                       Dim l = Theme.Txt(text)
                       l.AutoSize = False : l.Size = New Size(180, 26) : l.TextAlign = ContentAlignment.MiddleLeft : l.Margin = New Padding(0)
                       Dim f = Line(l, c)
                       f.Margin = New Padding(0, 0, 0, 2)
                       Return f
                   End Function
        Dim lang1 = Theme.Combo({"Ελληνικά", "English"}, If(Lang.Greek, 0, 1)), look1 = Theme.Combo({T("Όπως τα Windows", "Like Windows"), T("Φωτεινή", "Light"), T("Σκούρα", "Dark")}, Array.IndexOf({"", "light", "dark"}, s.Looks))
        AddHandler lang1.SelectionChangeCommitted, Sub()
                                                       s.Language = {"el", "en"}(lang1.SelectedIndex) : main.Restart()
                                                   End Sub
        AddHandler look1.SelectionChangeCommitted, Sub()
                                                       s.Looks = {"", "light", "dark"}(look1.SelectedIndex) : main.Restart()
                                                   End Sub
        head(T("Εμφάνιση", "Appearance"))
        Row(SizeType.AutoSize).Controls.Add(pair(T("Γλώσσα", "Language"), lang1)) : Row(SizeType.AutoSize).Controls.Add(pair(T("Όψη", "Look"), look1))
        head(T("Δεξί κλικ στα αρχεία", "Right click on files"))
        Dim menu1 = Theme.Tick(T("Εντολές του OmniArchiver στο δεξί κλικ", "OmniArchiver commands in the right-click menu"), Shell.MenuIsOn())
        AddHandler menu1.Click, Sub() Shell.SetMenu(menu1.Checked)
        Row(SizeType.AutoSize).Controls.Add(menu1)
        Dim label1 = Theme.Txt(T("Συμπιέζει αμέσως σε:", "Compresses at once to:"))
        label1.Margin = New Padding(20, 2, 0, 4) : Row(SizeType.AutoSize).Controls.Add(label1)
        Dim chips As New FlowLayoutPanel With {.AutoSize = True, .AutoSizeMode = AutoSizeMode.GrowAndShrink, .Margin = New Padding(20, 0, 0, 2), .MaximumSize = New Size(760, 0)}
        Dim show1 As Action = Nothing
        Dim changed = Sub()
                          s.Save() : Shell.Quick = s.Quick
                          If Shell.MenuIsOn() Then Shell.SetMenu(True)
                          BeginInvoke(show1)
                      End Sub
        show1 = Sub()
                    chips.SuspendLayout()
                    For Each c In chips.Controls.Cast(Of Control)().ToList() : c.Dispose() : Next
                    For Each q In s.Quick.ToList()
                        Dim value = q
                        chips.Controls.Add(New Btn(Shell.QuickName(q) & "   ×", "", Look.Plain, Sub()
                                                                                                 s.Quick.Remove(value) : changed()
                                                                                             End Sub) With {.Chosen = True, .Margin = New Padding(0, 0, 8, 6), .AccessibleName = T("Αφαίρεση ", "Remove ") & Shell.QuickName(q)})
                    Next
                    chips.Controls.Add(New Btn(T("Προσθήκη…", "Add…"), "plus", Look.Plain, Sub()
                                                                                               Using d As New QuickDialog()
                                                                                                   If d.ShowDialog(main) <> DialogResult.OK OrElse s.Quick.Contains(d.Quick) Then Return
                                                                                                   s.Quick.Add(d.Quick) : changed()
                                                                                               End Using
                                                                                           End Sub) With {.Margin = New Padding(0, 0, 0, 6), .Enabled = s.Quick.Count < 8})
                    chips.ResumeLayout()
                End Sub
        show1()
        Row(SizeType.AutoSize).Controls.Add(chips)
        If Shell.IsWindows11 Then
            Dim full = Theme.Tick(T("Να φαίνονται με ένα δεξί κλικ, χωρίς το «Εμφάνιση περισσότερων επιλογών»", "Show them with one right click, without ""Show more options"""), Shell.FullMenu())
            AddHandler full.Click, Sub()
                                       Shell.SetFullMenu(full.Checked)
                                       If Notice.Ask(main, T("Να ξανανοίξει η Εξερεύνηση των Windows;", "Restart Windows Explorer?"), T("Το μενού αλλάζει μετά από αυτό. Θα κλείσουν τα ανοιχτά παράθυρα φακέλων. Αλλιώς θα αλλάξει στην επόμενη σύνδεση.", "The menu changes after that. Open folder windows will close. Otherwise it changes at the next sign-in."), T("Ναι, τώρα", "Yes, now")) Then Shell.RestartExplorer()
                                   End Sub
            Row(SizeType.AutoSize).Controls.Add(full)
            Dim hint = Theme.Txt(T("Φέρνει πίσω το παλιό, πλήρες μενού των Windows για όλα τα αρχεία, όχι μόνο για το OmniArchiver.", "Brings back Windows' old, full menu for all files, not only for OmniArchiver."), 9.0F, c:=Theme.Muted)
            hint.Margin = New Padding(20, 0, 0, 2) : hint.MaximumSize = New Size(740, 0) : Row(SizeType.AutoSize).Controls.Add(hint)
        End If
        head(T("Διπλό κλικ", "Double click"))
        Dim open1 = Theme.Tick(T("Να ανοίγει τα zip, rar, 7z, omni, ace, arc, zpaq…", "Open zip, rar, 7z, omni, ace, arc, zpaq…"), Shell.OpensFiles())
        Dim windows As New Btn(T("Επιλογή στα Windows…", "Choose in Windows…"), "", Look.Plain, Sub() Shell.Start("ms-settings:defaultapps?registeredAppUser=OmniArchiver")) With {.Visible = open1.Checked, .Margin = New Padding(20, 0, 0, 4)}
        AddHandler open1.Click, Sub()
                                    Shell.SetOpensFiles(open1.Checked) : windows.Visible = open1.Checked
                                End Sub
        Row(SizeType.AutoSize).Controls.Add(open1) : Row(SizeType.AutoSize).Controls.Add(windows)
        head("RAR")
        Dim rar1 = Theme.Txt(RarDialog.State()), rar2 As New Btn(T("Ρύθμιση…", "Set up…"), "", Look.Plain, Sub()
                                                                                                           Using d As New RarDialog() : d.ShowDialog(main) : End Using
                                                                                                           rar1.Text = RarDialog.State()
                                                                                                       End Sub)
        rar1.Margin = New Padding(0, 6, 12, 0) : rar2.Margin = New Padding(0)
        Row(SizeType.AutoSize).Controls.Add(Line(rar1, rar2))
        head(T("Λειτουργία", "Behaviour"))
        Dim after = Theme.Tick(T("Άνοιγμα του φακέλου μετά την αποσυμπίεση", "Open the folder after extracting"), s.OpenFolder), slow = Theme.Tick(T("Να δουλεύει σιγά, για να μη βαραίνει ο υπολογιστής", "Work gently, so the computer stays quick"), s.LowPriority)
        Dim news = Theme.Tick(T("Έλεγχος για νέα έκδοση στην αρχή", "Look for a new version at the start"), s.CheckUpdates)
        AddHandler after.CheckedChanged, Sub()
                                             s.OpenFolder = after.Checked : s.Save()
                                         End Sub
        AddHandler slow.CheckedChanged, Sub()
                                            s.LowPriority = slow.Checked : ProgressForm.LowPriority = slow.Checked : s.Save()
                                        End Sub
        AddHandler news.CheckedChanged, Sub()
                                            s.CheckUpdates = news.Checked : s.Save()
                                        End Sub
        Row(SizeType.AutoSize).Controls.Add(after) : Row(SizeType.AutoSize).Controls.Add(slow) : Row(SizeType.AutoSize).Controls.Add(news)
        Dim about = Theme.Txt("OmniArchiver " & Updater.ShownVersion() & "  ·  7-Zip, FreeArc, ZPAQ, PEA, PAQ", 9.0F, c:=Theme.Muted)
        about.Margin = New Padding(0, 6, 12, 0)
        Dim foot = Line(about, New Btn(T("Έλεγχος για νέα έκδοση", "Check for a new version"), "", Look.Plain, Sub() main.CheckUpdate(True)), New Btn(T("Άδειες", "Licences"), "", Look.Plain, Sub() Shell.Start(Path.Combine(AppContext.BaseDirectory, "tools", "THIRD-PARTY.txt"))))
        foot.Margin = New Padding(0, 18, 0, 0)
        Row(SizeType.AutoSize).Controls.Add(foot) : Row(SizeType.Percent, 100)
    End Sub
End Class
