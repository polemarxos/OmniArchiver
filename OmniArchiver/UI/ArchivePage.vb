Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

''' <summary>What is inside an archive, shown like a folder.</summary>
Public Class ArchivePage
    Inherits Page

    Private Class Node
        Public Item As ArcItem
        Public Name As String
        Public Path As String
        Public IsDir As Boolean
        Public Size As Long
        Public Packed As Long
        Public Kids As Dictionary(Of String, Node)
    End Class

    Private _a As Archive, _root As Node, _at As String = "", _rows As New List(Of Node), _sort As Integer = 0, _down As Boolean
    ''' <summary>The archives around this one, when an archive inside an archive was opened.</summary>
    Private ReadOnly _outer As New Stack(Of (Archive As Archive, Folder As String))
    ''' <summary>Files opened from here with another program: if they change, they can go back in.</summary>
    Private ReadOnly _opened As New List(Of (Archive As Archive, Item As String, File As String, Stamp As Date))
    Private _asking As Boolean

    Private ReadOnly _name As Label = Theme.Txt("", 17.0F), _facts As Label = Theme.Txt("", c:=Theme.Muted)
    Private ReadOnly _g As New Grid()
    Private ReadOnly _crumbs As New FlowLayoutPanel With {.AutoSize = True, .WrapContents = False, .Margin = New Padding(0), .Anchor = AnchorStyles.Left}
    Private ReadOnly _find As TextBox = Theme.Box(210)
    Private ReadOnly _dest As TextBox = Theme.Box(300)
    Private ReadOnly _all As New Btn(T("Αποσυμπίεση όλων", "Extract all"), "out", Look.Take) With {.Big = True, .Margin = New Padding(12, 0, 0, 0)}
    Private ReadOnly _some As New Btn("", "out") With {.Big = True, .Margin = New Padding(8, 0, 0, 0)}
    Private ReadOnly _add As Btn, _del As Btn

    Public ReadOnly Property Current As Archive
        Get
            Return _a
        End Get
    End Property

    Public Sub New(main As MainForm)
        MyBase.New(main)
        AllowDrop = True
        _name.AutoSize = False : _name.Dock = DockStyle.Fill : _name.Height = 36 : _name.AutoEllipsis = True : _name.Margin = New Padding(0)
        Row(SizeType.AutoSize).Controls.Add(_name) : Row(SizeType.AutoSize).Controls.Add(_facts)
        _add = New Btn(T("Προσθήκη", "Add"), "plus", Look.Plain, Sub() MenuLook.Make((T("Αρχεία…", "Files…"), Sub() AddFiles(Pick.Files(main, T("Τι να προσθέσω;", "What to add?")))), (T("Φάκελο…", "A folder…"), Sub()
                                                                                                                                                                                                                       Dim f = Pick.Folder(main, "")
                                                                                                                                                                                                                       If f <> "" Then AddFiles({f})
                                                                                                                                                                                                                   End Sub), (T("Νέο άδειο φάκελο…", "A new empty folder…"), AddressOf NewFolder)).Show(_add, 0, _add.Height))
        _del = New Btn(T("Διαγραφή", "Delete"), "trash", Look.Plain, AddressOf Delete)
        Dim more As Btn = Nothing
        more = New Btn(T("Άλλα", "More"), "more", Look.Plain, Sub() MenuLook.Make(Renaming("  F2", True).Concat({
                                                                                  (T("Πληροφορίες", "Details"), CType(AddressOf Info, Action)), (T("Έλεγχος γνησιότητας (MD5, SHA…)", "Checksums (MD5, SHA…)"), CType(Sub() ToolsPage.ShowHash(main, _a.SourcePath), Action)), (T("Ο φάκελός του", "Show in folder"), CType(Sub() Shell.Reveal(_a.SourcePath), Action))}).ToArray()).Show(more, 0, more.Height))
        Row(SizeType.AutoSize).Controls.Add(Line(_add, _del, New Btn(T("Έλεγχος", "Test"), "check", Look.Plain, AddressOf Test), New Btn(T("Μετατροπή", "Convert"), "swap", Look.Plain, Sub() main.ConvertFiles({_a.SourcePath})), more))

        Dim path1 As New TableLayoutPanel With {.Dock = DockStyle.Fill, .AutoSize = True, .ColumnCount = 2, .Margin = New Padding(0, 0, 0, 6)}
        path1.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100)) : path1.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        _find.PlaceholderText = T("Αναζήτηση", "Search") : _find.Anchor = AnchorStyles.Right : _find.AccessibleName = _find.PlaceholderText : _find.Margin = New Padding(8, 2, 0, 2)
        path1.Controls.Add(_crumbs, 0, 0) : path1.Controls.Add(_find, 1, 0)
        Row(SizeType.AutoSize).Controls.Add(path1)

        _g.Col("name", T("Όνομα", "Name"), 46, minimum:=140) : _g.Col("size", T("Μέγεθος", "Size"), 13, True) : _g.Col("packed", T("Συμπιεσμένο", "Packed"), 14, True, 90) : _g.Col("date", T("Ημερομηνία", "Date"), 17, minimum:=100) : _g.Col("kind", T("Είδος", "Type"), 20)
        Row(SizeType.Percent, 100).Controls.Add(_g)

        Dim foot As New TableLayoutPanel With {.Dock = DockStyle.Fill, .AutoSize = True, .ColumnCount = 5, .Margin = New Padding(0, 14, 0, 0)}
        foot.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize)) : foot.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        For i = 1 To 3 : foot.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize)) : Next
        Dim where = Theme.Txt(T("Πού:", "Where:"))
        where.Anchor = AnchorStyles.Left : where.Margin = New Padding(0, 0, 8, 0)
        _dest.Anchor = AnchorStyles.Left Or AnchorStyles.Right : _dest.Margin = New Padding(0) : _dest.AccessibleName = T("Φάκελος για τα αρχεία", "Folder for the files")
        Dim browse As New Btn("…", "", Look.Plain, Sub()
                                                       Dim f = Pick.Folder(main, _dest.Text)
                                                       If f <> "" Then _dest.Text = f
                                                   End Sub) With {.Margin = New Padding(6, 0, 0, 0), .Anchor = AnchorStyles.None, .AccessibleName = T("Επιλογή φακέλου", "Choose folder")}
        foot.Controls.Add(where, 0, 0) : foot.Controls.Add(_dest, 1, 0) : foot.Controls.Add(browse, 2, 0) : foot.Controls.Add(_some, 3, 0) : foot.Controls.Add(_all, 4, 0)
        Row(SizeType.AutoSize).Controls.Add(foot)

        AddHandler _all.Click, Sub() ExtractAll()
        AddHandler _some.Click, Sub() ExtractSome()
        AddHandler _find.TextChanged, Sub() Fill()
        AddHandler _find.KeyDown, Sub(s, e) If e.KeyCode = Keys.Escape Then _find.Text = ""
        AddHandler _g.CellValueNeeded, AddressOf Values
        AddHandler _g.CellPainting, AddressOf PaintName
        AddHandler _g.SelectionChanged, Sub() Buttons()
        AddHandler _g.CellDoubleClick, Sub(s, e) If e.RowIndex >= 0 Then OpenNode(_rows(e.RowIndex))
        AddHandler _g.ColumnHeaderMouseClick, Sub(s, e)
                                                  If _sort = e.ColumnIndex Then _down = Not _down Else _sort = e.ColumnIndex : _down = e.ColumnIndex > 0 AndAlso e.ColumnIndex < 4
                                                  Fill()
                                              End Sub
        AddHandler _g.KeyDown, AddressOf Key1
        AddHandler _g.DragRows, AddressOf DragOut
        AddHandler _g.CellMouseClick, Sub(s, e) If e.Button = MouseButtons.Right AndAlso e.RowIndex >= 0 Then RowMenu()
        AddHandler DragEnter, Sub(s, e) If e.Data.GetDataPresent(DataFormats.FileDrop) AndAlso Not e.Data.GetDataPresent(Mark) Then e.Effect = DragDropEffects.Copy
        AddHandler DragDrop, Sub(s, e)
                                 Dim f = TryCast(e.Data.GetData(DataFormats.FileDrop), String())
                                 If f IsNot Nothing AndAlso Not e.Data.GetDataPresent(Mark) Then BeginInvoke(Sub() DroppedIn(f))
                             End Sub
    End Sub

    Public Sub Show1(a As Archive)
        For Each o In _outer : Return1(o.Archive) : Next
        _outer.Clear()
        If _a IsNot Nothing Then Return1(_a)
        _opened.Clear()
        _a = a
        _dest.Text = Path.GetDirectoryName(a.SourcePath)
        _at = "" : _find.Text = ""
        Build()
    End Sub
    ''' <summary>The temporary tar of a .tar.gz is not needed any more.</summary>
    Private Shared Sub Return1(a As Archive)
        If a.WorkPath <> a.SourcePath Then Temp.Remove(Path.GetDirectoryName(a.WorkPath))
    End Sub

    Private Sub Build()
        _root = New Node With {.Name = "", .Path = "", .IsDir = True, .Kids = New Dictionary(Of String, Node)(StringComparer.OrdinalIgnoreCase)}
        For Each it In _a.Info.Items
            Dim parts = it.Path.Split("\"c), n = _root
            For i = 0 To parts.Length - 1
                Dim last = i = parts.Length - 1, k As Node = Nothing
                If Not n.Kids.TryGetValue(parts(i), k) Then
                    k = New Node With {.Name = parts(i), .Path = String.Join("\", parts, 0, i + 1), .IsDir = Not last OrElse it.IsDir}
                    n.Kids(parts(i)) = k
                End If
                If last Then k.Item = it Else k.IsDir = True
                If Not it.IsDir Then
                    k.Size += it.Size
                    If it.Packed >= 0 Then k.Packed += it.Packed
                End If
                If k.IsDir AndAlso k.Kids Is Nothing Then k.Kids = New Dictionary(Of String, Node)(StringComparer.OrdinalIgnoreCase)
                n = k
            Next
        Next
        _name.Text = _a.Name
        Dim total = _a.Info.TotalSize, size = _a.Info.PhysicalSize
        _facts.Text = _a.Info.Type.ToUpperInvariant() & If(_a.IsOmni, T(" (δοκιμαστικό)", " (experimental)"), "") & "  ·  " & Fmt.Files(_a.Info.FileCount) & "  ·  " & Fmt.Size(total) & If(size > 0 AndAlso size < total, T(" σε ", " in ") & Fmt.Size(size) & " (−" & CInt(Math.Floor(100 - size * 100.0 / total)) & "%)", "") &
            If(_a.Info.AnyEncrypted, "  ·  " & T("με κωδικό", "with password"), "") & If(_a.IsOmni AndAlso _a.Info.Comment <> "", "  ·  " & T("έχει σχόλιο", "has a comment"), "") & If(_outer.Count > 0, "  ·  " & T("μέσα στο ", "inside ") & _outer.Peek().Archive.Name, "")
        If FindNode(_at) Is Nothing Then _at = ""
        Fill()
        Main.ArchiveChanged()
    End Sub

    Private Function FindNode(p As String) As Node
        Dim n = _root
        If p = "" Then Return n
        For Each part In p.Split("\"c)
            If n.Kids Is Nothing OrElse Not n.Kids.TryGetValue(part, n) Then Return Nothing
        Next
        Return n
    End Function

    Private Iterator Function Below(n As Node) As IEnumerable(Of Node)
        If n.Kids Is Nothing Then Return
        For Each k In n.Kids.Values
            Yield k
            For Each x In Below(k) : Yield x : Next
        Next
    End Function

    Private Sub Fill()
        If _root Is Nothing Then Return
        Dim here = FindNode(_at), q = _find.Text.Trim()
        Dim all = If(q = "", here.Kids.Values.AsEnumerable(), Below(here).Where(Function(n) n.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase)))
        Dim cmp = StringComparer.Create(Fmt.Culture, True)
        Dim sorted = all.OrderBy(Function(n) Not n.IsDir)
        Dim by = Sub(key As Func(Of Node, IComparable)) sorted = If(_down, sorted.ThenByDescending(key), sorted.ThenBy(key))
        Select Case _sort
            Case 1 : by(Function(n) n.Size)
            Case 2 : by(Function(n) n.Packed)
            Case 3 : by(Function(n) If(n.Item Is Nothing, Date.MinValue, n.Item.Modified))
            Case 4 : by(Function(n) FileIcons.Find(n.Name, n.IsDir).Kind)
        End Select
        _rows = If(_sort = 0 AndAlso _down, sorted.ThenByDescending(Function(n) n.Name, cmp), sorted.ThenBy(Function(n) n.Name, cmp)).ToList()
        For i = 0 To _g.Columns.Count - 1 : _g.Columns(i).HeaderCell.SortGlyphDirection = If(i <> _sort, SortOrder.None, If(_down, SortOrder.Descending, SortOrder.Ascending)) : Next
        _g.Hint = If(q = "", T("Άδειος φάκελος.", "Empty folder."), T("Δεν βρέθηκε τίποτα με αυτό το όνομα.", "Nothing with this name was found."))
        _g.ClearSelection()
        _g.RowCount = _rows.Count
        _g.ClearSelection()
        If _rows.Count > 0 AndAlso _g.DisplayedRowCount(False) > 0 Then _g.FirstDisplayedScrollingRowIndex = 0
        _g.Invalidate()
        Crumbs() : Buttons()
    End Sub

    Private Sub Crumbs()
        _crumbs.SuspendLayout()
        For Each c In _crumbs.Controls.Cast(Of Control)().ToList() : c.Dispose() : Next
        Dim put = Sub(text As String, icon As String, run As Action)
                      If _crumbs.Controls.Count > 0 Then _crumbs.Controls.Add(New Label With {.Text = "›", .AutoSize = True, .ForeColor = Theme.Muted, .Margin = New Padding(0, 7, 0, 0)})
                      _crumbs.Controls.Add(New Btn(text, icon, Look.Ghost, run) With {.Margin = New Padding(0)})
                  End Sub
        For Each o In _outer.Reverse()
            Dim target = o.Archive
            put(target.Name, "box", Sub() BackTo(target))
        Next
        put(_a.Name, "box", Sub() GoTo1(""))
        If _at <> "" Then
            Dim parts = _at.Split("\"c), first = Math.Max(0, parts.Length - 3)
            If first > 0 Then put("…", "", Sub() GoTo1(String.Join("\", parts, 0, first)))
            For i = first To parts.Length - 1
                Dim p = String.Join("\", parts, 0, i + 1)
                put(parts(i), "", Sub() GoTo1(p))
            Next
        End If
        _crumbs.ResumeLayout()
    End Sub

    Private Sub GoTo1(p As String)
        BeginInvoke(Sub()
                        _at = p : _find.Text = "" : Fill()
                    End Sub)
    End Sub
    Private Sub BackTo(target As Archive)
        BeginInvoke(Sub()
                        Dim o As (Archive As Archive, Folder As String)
                        Do
                            Return1(_a) : o = _outer.Pop() : _a = o.Archive
                        Loop Until _a Is target
                        _at = o.Folder : _find.Text = "" : Build()
                    End Sub)
    End Sub

    Private Function Editable() As Boolean
        Return _a IsNot Nothing AndAlso _a.LockedWhy = ""
    End Function
    Private Sub Buttons()
        Dim n = _g.Chosen.Count
        _some.Visible = n > 0
        _some.Text = T("Μόνο τα επιλεγμένα (", "Only the selected (") & n & ")"
        _del.Enabled = n > 0 AndAlso Editable()
    End Sub
    Private Function Picked() As List(Of Node)
        Return _g.Chosen.Where(Function(i) i < _rows.Count).Select(Function(i) _rows(i)).ToList()
    End Function
    ''' <summary>Search results come from many folders; then the whole path from here on is kept.</summary>
    Private Function BaseFolder(nodes As List(Of Node)) As String
        Return _at
    End Function

    Private Sub Values(sender As Object, e As DataGridViewCellValueEventArgs)
        If e.RowIndex >= _rows.Count Then Return
        Dim n = _rows(e.RowIndex)
        Select Case e.ColumnIndex
            Case 0 : e.Value = If(_find.Text.Trim() = "", n.Name, If(_at = "", n.Path, n.Path.Substring(_at.Length + 1)))
            Case 1 : e.Value = Fmt.Size(n.Size)
            Case 2 : e.Value = If(n.Packed > 0, Fmt.Size(n.Packed), "")
            Case 3 : e.Value = If(n.Item Is Nothing OrElse n.Item.Modified = Date.MinValue, "", n.Item.Modified.ToString("g", Fmt.Culture))
            Case 4 : e.Value = FileIcons.Find(n.Name, n.IsDir).Kind
        End Select
    End Sub
    Private Sub PaintName(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.RowIndex >= _rows.Count OrElse e.ColumnIndex <> 0 Then Return
        Dim n = _rows(e.RowIndex)
        e.PaintBackground(e.CellBounds, True)
        Dim s = Theme.Px(Me, 18), x = e.CellBounds.X + Theme.Px(Me, 8), y = e.CellBounds.Y + (e.CellBounds.Height - s) \ 2, ic = FileIcons.Find(n.Name, n.IsDir).Icon
        If ic IsNot Nothing Then e.Graphics.DrawImage(ic, x, y, s, s) Else Glyph.Draw(e.Graphics, If(n.IsDir, "folder", "file"), New RectangleF(x, y, s, s), Theme.Muted)
        Dim left = x + s + Theme.Px(Me, 8), locked = n.Item IsNot Nothing AndAlso n.Item.Encrypted, room = If(locked, Theme.Px(Me, 20), 0)
        TextRenderer.DrawText(e.Graphics, CStr(e.FormattedValue), e.CellStyle.Font, New Rectangle(left, e.CellBounds.Y, e.CellBounds.Right - left - room, e.CellBounds.Height), Theme.Ink, TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix)
        If locked Then Glyph.Draw(e.Graphics, "lock", New RectangleF(e.CellBounds.Right - room, e.CellBounds.Y + (e.CellBounds.Height - Theme.Px(Me, 14)) / 2.0F, Theme.Px(Me, 14), Theme.Px(Me, 14)), Theme.Muted)
        e.Handled = True
    End Sub

    Private Sub Key1(sender As Object, e As KeyEventArgs)
        Select Case e.KeyCode
            Case Keys.Enter
                e.Handled = True
                Dim p = Picked()
                If p.Count = 1 Then BeginInvoke(Sub() OpenNode(p(0)))
            Case Keys.Back
                e.Handled = True
                If _at <> "" Then GoTo1(If(_at.Contains("\"c), _at.Substring(0, _at.LastIndexOf("\"c)), "")) Else If _outer.Count > 0 Then BackTo(_outer.Peek().Archive)
            Case Keys.Delete : If _del.Enabled Then BeginInvoke(Sub() Delete())
            Case Keys.F2 : If Editable() AndAlso Picked().Count = 1 Then BeginInvoke(Sub() Rename())
            Case Keys.F : If e.Control Then _find.Focus()
        End Select
    End Sub
    Private Function Renaming(key As String, separate As Boolean) As IEnumerable(Of (String, Action))
        Dim l As New List(Of (String, Action)) From {(T("Μετονομασία…", "Rename…") & key, If(Editable() AndAlso _g.Chosen.Count = 1, CType(AddressOf Rename, Action), Nothing))}
        If separate AndAlso _a IsNot Nothing AndAlso _a.IsOmni Then l.Add((T("Σχόλιο…", "Comment…"), If(Editable(), CType(AddressOf Comment, Action), Nothing)))
        If separate Then l.Add(("-", Nothing))
        Return l
    End Function
    Private Sub RowMenu()
        Dim one = Picked().Count = 1, edit = Editable()
        Dim top As (String, Action)() = {(T("Άνοιγμα", "Open"), If(one, CType(Sub() OpenNode(Picked()(0)), Action), Nothing)), (T("Αποσυμπίεση", "Extract"), CType(AddressOf ExtractSome, Action)), ("-", Nothing)}
        MenuLook.Make(top.Concat(Renaming("", False)).Append((T("Διαγραφή", "Delete"), If(edit, CType(AddressOf Delete, Action), Nothing))).ToArray()).Show(Cursor.Position)
    End Sub

    ' ---------------------------------------------------------------- taking out

    Private Function Destination() As String
        Dim d = _dest.Text.Trim().Trim(""""c)
        If d <> "" AndAlso Path.IsPathFullyQualified(d) Then Return d
        Notice.Show(Main, T("Διάλεξε πού θα βγουν τα αρχεία", "Choose where the files should go"), T("Γράψε φάκελο κάτω αριστερά ή πάτησε «…».", "Type a folder at the bottom left or press ""…""."))
        Return ""
    End Function
    Public Sub ExtractAll()
        Dim d = Destination(), shown = ""
        If d = "" Then Return
        If ProgressForm.Run(Main, T("Αποσυμπίεση", "Extracting"), Sub(w) shown = _a.Extract(w, d, ExtractPlace.Smart, Overwrite.Ask)) Then Main.Extracted(shown, _a.Info.FileCount)
    End Sub
    Private Sub ExtractSome()
        Dim d = Destination(), p = Picked()
        If d = "" OrElse p.Count = 0 Then Return
        Dim got As List(Of String) = Nothing
        If ProgressForm.Run(Main, T("Αποσυμπίεση", "Extracting"), Sub(w) got = _a.ExtractItems(w, p.Select(Function(n) n.Path).ToList(), BaseFolder(p), d, Overwrite.Ask)) Then
            Main.Extracted(If(got.Count = 1, got(0), d), p.Sum(Function(n) If(n.IsDir, Below(n).Where(Function(x) Not x.IsDir).Count(), 1)))
        End If
    End Sub

    Private Const Mark As String = "OmniArchiver.Own"
    ''' <summary>Dragging to a folder: the files are unpacked when the mouse is let go.</summary>
    Private Sub DragOut()
        Dim p = Picked()
        If p.Count = 0 Then Return
        Dim dir = Temp.NewFolder(), data As New DataObject(), prefix = If(_at = "", 0, _at.Length + 1), ready = False
        data.SetData(DataFormats.FileDrop, p.Select(Function(n) Path.Combine(dir, n.Path.Substring(prefix))).Select(Function(f) Path.Combine(dir, f.Substring(dir.Length + 1).Split("\"c)(0))).Distinct().ToArray())
        data.SetData(Mark, "1")
        Dim ask As QueryContinueDragEventHandler = Sub(s, e)
                                                       If e.Action <> DragAction.Drop OrElse ready Then Return
                                                       ' let go above this window: nothing to unpack
                                                       If Main.Bounds.Contains(Cursor.Position) AndAlso Form.ActiveForm Is Main Then e.Action = DragAction.Cancel : Return
                                                       ready = ProgressForm.Run(Main, T("Αποσυμπίεση", "Extracting"), Sub(w) _a.ExtractItems(w, p.Select(Function(n) n.Path).ToList(), _at, dir, Overwrite.Replace), stay:=True)
                                                       If Not ready Then e.Action = DragAction.Cancel
                                                   End Sub
        AddHandler _g.QueryContinueDrag, ask
        Try
            _g.DoDragDrop(data, DragDropEffects.Copy)
        Finally
            RemoveHandler _g.QueryContinueDrag, ask
        End Try
    End Sub

    Private Shared ReadOnly Programs As String() = {".exe", ".msi", ".bat", ".cmd", ".com", ".ps1", ".vbs", ".js", ".scr", ".lnk", ".reg", ".hta", ".wsf", ".jar", ".pif", ".msix", ".appx", ".url"}

    Private Sub OpenNode(n As Node)
        If n.IsDir Then GoTo1(n.Path) : Return
        Dim ext = Path.GetExtension(n.Name).ToLowerInvariant()
        If Programs.Contains(ext) AndAlso Not Notice.Ask(Main, T("Να τρέξει το ", "Run ") & n.Name & T(";", "?"),
            T("Είναι πρόγραμμα. Άνοιξέ το μόνο αν ξέρεις από πού ήρθε το αρχείο. Αν χρειάζεται και τα διπλανά του αρχεία, κάνε πρώτα «Αποσυμπίεση όλων».", "This is a program. Only open it if you trust where the archive came from. If it needs the files next to it, use ""Extract all"" first."), T("Άνοιγμα", "Open"), True) Then Return
        Dim dir = Temp.NewFolder(), got As List(Of String) = Nothing, cut = n.Path.LastIndexOf("\"c)
        If Not ProgressForm.Run(Main, T("Άνοιγμα", "Opening"), Sub(w) got = _a.ExtractItems(w, {n.Path}, If(cut < 0, "", n.Path.Substring(0, cut)), dir, Overwrite.Replace), stay:=True) OrElse got.Count = 0 Then Return
        If Formats.IsArchive(n.Name) AndAlso Not {".msi", ".jar", ".chm"}.Contains(ext) Then
            Dim inner As Archive = Nothing
            If Not ProgressForm.Run(Main, T("Άνοιγμα", "Opening"), Sub(w) inner = Archive.Open(w, got(0)), stay:=True) Then Return
            inner.LockedWhy = T("Είναι μέσα σε άλλο αρχείο και μόνο διαβάζεται από εδώ.", "It is inside another archive and can only be read from here.")
            _outer.Push((_a, _at)) : _a = inner : _at = "" : _find.Text = "" : Build()
            Return
        End If
        If Editable() Then _opened.Add((_a, n.Path, got(0), File.GetLastWriteTimeUtc(got(0))))
        Shell.Start(got(0))
    End Sub

    ''' <summary>Back in this window: did a file opened from here change?</summary>
    Public Sub LookForChanges()
        If _asking OrElse _a Is Nothing Then Return
        _asking = True
        Try
            For i = _opened.Count - 1 To 0 Step -1
                Dim o = _opened(i)
                If Not File.Exists(o.File) OrElse o.Archive IsNot _a Then Continue For
                Dim now1 = File.GetLastWriteTimeUtc(o.File)
                If now1 = o.Stamp Then Continue For
                _opened(i) = (o.Archive, o.Item, o.File, now1)
                If Notice.Ask(Main, T("Άλλαξε το ", "Changed: ") & Path.GetFileName(o.File), T("Να μπει η νέα μορφή του στο ", "Put the new version into ") & _a.Name & T(";", "?"), T("Ναι, αποθήκευση", "Yes, save it")) Then
                    Dim cut = o.Item.LastIndexOf("\"c)
                    Change(T("Αποθήκευση", "Saving"), Sub(w) _a.Add(w, {o.File}, If(cut < 0, "", o.Item.Substring(0, cut))))
                End If
            Next
        Finally
            _asking = False
        End Try
    End Sub

    ' ---------------------------------------------------------------- changing

    Private Sub Change(title As String, work As Action(Of Work))
        If Not Editable() Then Notice.Show(Main, T("Αυτό το αρχείο δεν αλλάζει", "This archive can't be changed"), _a.LockedWhy) : Return
        ProgressForm.Run(Main, title, work, True)
        Build()
    End Sub
    Private Sub DroppedIn(files As String())
        If Editable() Then
            Dim here = If(_at = "", _a.Name, _a.Name & " › " & _at.Replace("\", " › "))
            If Notice.Ask(Main, T("Προσθήκη στο ", "Add to ") & here & T(";", "?"), String.Join(vbCrLf, files.Take(6).Select(Function(f) Path.GetFileName(f))) & If(files.Length > 6, vbCrLf & "…", ""), T("Προσθήκη", "Add")) Then AddFiles(files)
        ElseIf files.Length = 1 AndAlso Formats.IsArchive(files(0)) Then
            Main.OpenArchive(files(0))
        Else
            Change("", Nothing)
        End If
    End Sub
    Private Sub AddFiles(files As String())
        If files.Length = 0 Then Return
        Dim at1 = _at
        Change(T("Προσθήκη", "Adding"), Sub(w) _a.Add(w, files, at1))
    End Sub
    Private Sub NewFolder()
        If Not Editable() Then Change("", Nothing) : Return
        Using d As New InputDialog(T("Νέος φάκελος", "New folder"), T("Όνομα:", "Name:"), T("Νέος φάκελος", "New folder"), T("Δημιουργία", "Create"))
            If d.ShowDialog(Main) <> DialogResult.OK Then Return
            Dim name = d.Value, at1 = _at
            Change(T("Νέος φάκελος", "New folder"), Sub(w) _a.NewFolder(w, at1, name))
        End Using
    End Sub
    Private Sub Rename()
        Dim n = Picked()(0)
        Using d As New InputDialog(T("Μετονομασία", "Rename"), T("Νέο όνομα:", "New name:"), n.Name, T("Μετονομασία", "Rename"))
            If d.ShowDialog(Main) <> DialogResult.OK Then Return
            Dim name = d.Value
            Change(T("Μετονομασία", "Renaming"), Sub(w) _a.Rename(w, n.Path, name))
        End Using
    End Sub
    Private Sub Comment()
        Using d As New CommentDialog(_a.Name, _a.Info.Comment)
            If d.ShowDialog(Main) <> DialogResult.OK OrElse d.Value = _a.Info.Comment Then Return
            Dim text = d.Value
            Change(T("Σχόλιο", "Comment"), Sub(w) _a.SetComment(w, text))
        End Using
    End Sub
    Private Sub Delete()
        Dim p = Picked()
        If p.Count = 0 OrElse Not Notice.Ask(Main, If(p.Count = 1, T("Διαγραφή του ", "Delete ") & p(0).Name & T(";", "?"), T("Διαγραφή ", "Delete ") & p.Count & T(" επιλεγμένων;", " selected items?")),
                                             If(p.Count = 1 AndAlso Not p(0).IsDir, T("Θα φύγει από το ", "It will be removed from "), T("Θα φύγουν από το ", "They will be removed from ")) & _a.Name & T(" χωρίς επιστροφή.", " and can't come back."), T("Διαγραφή", "Delete"), True) Then Return
        Change(T("Διαγραφή", "Deleting"), Sub(w) _a.Delete(w, p.Select(Function(n) n.Path).ToList()))
    End Sub
    Private Sub Test()
        If ProgressForm.Run(Main, T("Έλεγχος", "Testing"), Sub(w) _a.Test(w)) Then Main.Notify(T("Το ", "") & _a.Name & T(" είναι εντάξει.", " is fine."))
    End Sub
    Private Sub Info()
        Dim i = _a.Info, methods = i.Items.Where(Function(x) Not x.IsDir AndAlso x.Method <> "").Select(Function(x) x.Method).Distinct().Take(4).ToList()
        Dim lines As New List(Of String) From {T("Είδος: ", "Type: ") & i.Type.ToUpperInvariant() & If(i.Solid, " (solid)", ""), T("Αρχεία: ", "Files: ") & i.FileCount.ToString("N0", Fmt.Culture) & T(", φάκελοι: ", ", folders: ") & Below(_root).Where(Function(n) n.IsDir).Count().ToString("N0", Fmt.Culture),
            T("Μέγεθος: ", "Size: ") & Fmt.Size(i.TotalSize) & T(", συμπιεσμένο: ", ", packed: ") & Fmt.Size(i.PhysicalSize)}
        If i.Level <> "" Then lines.Add(T("Επίπεδο: ", "Level: ") & i.Level)
        If i.Recovery > 0 Then lines.Add("Recovery record: " & i.Recovery & "%")
        If _a.IsOmni Then lines.Add(vbCrLf & Omni.Warning())
        If methods.Count > 0 Then lines.Add(T("Μέθοδος: ", "Method: ") & String.Join(", ", methods))
        If i.AnyEncrypted Then lines.Add(If(_a.HiddenNames, T("Κλειδωμένο, και τα ονόματα", "Locked, names too"), T("Κλειδωμένο με κωδικό", "Locked with a password")))
        If _a.LockedWhy <> "" Then lines.Add("" & vbCrLf & _a.LockedWhy)
        If i.Comment <> "" Then lines.Add(vbCrLf & T("Σχόλιο:", "Comment:") & vbCrLf & If(i.Comment.Length > 1200, i.Comment.Substring(0, 1200) & "…", i.Comment))
        Notice.Show(Main, _a.Name, String.Join(vbCrLf, lines))
    End Sub
End Class
