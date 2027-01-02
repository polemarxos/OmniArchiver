Imports System.Drawing
Imports System.IO
Imports System.Text.Json
Imports System.Windows.Forms

''' <summary>Shows how to bring Rar.exe, once. It can't come with the program: it is not free.</summary>
Public Class RarDialog
    Inherits Dlg
    Private ReadOnly _state As Label

    Public Sub New()
        MyBase.New("RAR")
        Say(T("Για να φτιάχνεις RAR χρειάζεται το Rar.exe", "Making RAR needs Rar.exe"), True)
        Say(T("Δεν είναι δωρεάν, γι' αυτό δεν έρχεται μαζί με το OmniArchiver. Το βάζεις εσύ μία φορά, χωρίς να εγκαταστήσεις το WinRAR. Τα αρχεία RAR ανοίγουν και χωρίς αυτό.", "It is not free, so it does not come with OmniArchiver. You add it yourself, once, without installing WinRAR. RAR archives open without it too."))
        StepRow("1.", T("Κατέβασε το WinRAR από την επίσημη σελίδα του. Δεν χρειάζεται να το τρέξεις.", "Download WinRAR from its official page. There is no need to run it."),
            New Btn(T("Άνοιγμα σελίδας", "Open the page"), "", Look.Plain, Sub() Shell.Start(RarTool.Page)))
        StepRow("2.", T("Διάλεξε εδώ το αρχείο που κατέβηκε (winrar-x64-…exe) ή ρίξ' το σε αυτό το παράθυρο. Κάνει και ένα Rar.exe που έχεις ήδη.", "Choose the downloaded file here (winrar-x64-…exe) or drop it on this window. A Rar.exe you already have works too."),
            New Btn(T("Διάλεξε αρχείο…", "Choose the file…"), "", Look.Take, Sub()
                                                                              Using d As New OpenFileDialog With {.Title = T("WinRAR ή Rar.exe", "WinRAR or Rar.exe"), .Filter = "WinRAR, Rar.exe|*.exe", .CheckFileExists = True}
                                                                                  If d.ShowDialog(Me) = DialogResult.OK Then Take(d.FileName)
                                                                              End Using
                                                                          End Sub))
        _state = Say(" ", True) : _state.MaximumSize = New Size(520, 0)
        Dim small = Theme.Txt(T("Το WinRAR δοκιμάζεται δωρεάν για 40 μέρες, μετά θέλει αγορά. Αν έχεις αγοράσει, βάλε στον ίδιο φάκελο και το rarreg.key σου.", "WinRAR is free to try for 40 days, after that it has to be bought. If you own it, put your rarreg.key in the same folder."), 9.0F, c:=Theme.Muted)
        small.MaximumSize = New Size(520, 0) : Body.Controls.Add(small)
        Buttons.Controls.Add(New Btn(T("Ο φάκελος", "The folder"), "folder", Look.Ghost, Sub()
                                                                                         Try
                                                                                             Shell.Start(RarTool.Folder())
                                                                                         Catch ex As UserException
                                                                                             Notice.Show(Me, ex.Message, "", True)
                                                                                         End Try
                                                                                     End Sub))
        AddButton(T("Εντάξει", "OK"), DialogResult.OK) : Body.Controls.Add(Buttons)
        For Each l In Body.Controls.OfType(Of Label)() : l.MaximumSize = New Size(520, 0) : Next
        AllowDrop = True
        AddHandler DragEnter, Sub(s, e) If e.Data.GetDataPresent(DataFormats.FileDrop) Then e.Effect = DragDropEffects.Copy
        AddHandler DragDrop, Sub(s, e)
                                 Dim f = TryCast(e.Data.GetData(DataFormats.FileDrop), String())
                                 If f IsNot Nothing AndAlso f.Length > 0 Then BeginInvoke(Sub() Take(f(0)))
                             End Sub
        ' also when the file is put into the folder by hand
        AddHandler Activated, Sub() Fresh()
        Fresh()
    End Sub

    Private Sub StepRow(number As String, text As String, b As Btn)
        Dim row As New TableLayoutPanel With {.AutoSize = True, .ColumnCount = 3, .Margin = New Padding(0, 0, 0, 10)}
        Dim n = Theme.Txt(number, 11.0F, True), l = Theme.Txt(text)
        n.Margin = New Padding(0, 4, 6, 0) : l.MaximumSize = New Size(320, 0) : l.Margin = New Padding(0, 6, 12, 0) : b.Margin = New Padding(0) : b.Anchor = AnchorStyles.Top Or AnchorStyles.Right
        row.Controls.Add(n, 0, 0) : row.Controls.Add(l, 1, 0) : row.Controls.Add(b, 2, 0) : Body.Controls.Add(row)
    End Sub

    Friend Sub Take(file As String)
        If ProgressForm.Run(Me, "RAR", Sub(w) RarTool.Add(w, file), stay:=True) Then Fresh()
    End Sub
    Private Sub Fresh()
        _state.Text = State() : _state.ForeColor = If(RarTool.Ready(), Theme.Green, Theme.Muted)
    End Sub
    Public Shared Function State() As String
        If Not RarTool.Ready() Then Return T("Δεν υπάρχει Rar.exe ακόμη.", "There is no Rar.exe yet.")
        Return T("Έτοιμο: RAR ", "Ready: RAR ") & RarTool.Version() & If(RarTool.IsInstalled(), T(", από το εγκατεστημένο WinRAR", ", from the installed WinRAR"), "") &
            If(RarTool.CanMakeExe(), "", T(". Για EXE δώσε ολόκληρο το αρχείο εγκατάστασης του WinRAR.", ". For EXE give WinRAR's whole setup file."))
    End Function
End Class

''' <summary>All the choices of WinRAR for an archive, and with "exe" for a self-extracting file too.</summary>
Public Class RarOptionsDialog
    Inherits Dlg
    Private ReadOnly _pages As New List(Of (Tab As Btn, Body As FlowLayoutPanel))
    Private ReadOnly _side As New FlowLayoutPanel With {.FlowDirection = FlowDirection.TopDown, .WrapContents = False, .Size = New Size(182, 430), .Margin = New Padding(0, 0, 18, 0)}
    Private ReadOnly _room As New Panel With {.Size = New Size(560, 430), .Margin = New Padding(0)}
    ' every field knows how to show a set of options and how to write into one
    Private ReadOnly _show As New List(Of Action(Of RarOptions)), _keep As New List(Of Action(Of RarOptions))
    Private ReadOnly _exe As Boolean, _preview As TextBox
    Private _links As New List(Of RarShortcut)
    Private Const Wide As Integer = 530

    Public ReadOnly Property Result As RarOptions
        Get
            Dim o As New RarOptions()
            For Each k In _keep : k(o) : Next
            Return o
        End Get
    End Property

    Public Sub New(start As RarOptions, exe As Boolean)
        MyBase.New(If(exe, T("Επιλογές για το EXE", "Options for the EXE"), T("Επιλογές για το RAR", "Options for the RAR")))
        _exe = exe
        Dim two As New FlowLayoutPanel With {.AutoSize = True, .WrapContents = False, .Margin = New Padding(0)}
        two.Controls.Add(_side) : two.Controls.Add(_room) : Body.Controls.Add(two)
        If Not exe Then _side.Visible = False : _room.Height = 250

        Dim p = Page(T("Αρχείο", "Archive"))
        Dim percents = {0, 1, 2, 3, 5, 10, 15, 20, 30, 50, 100}, sizes = {"", "1m", "4m", "16m", "32m", "64m", "128m", "256m", "512m", "1g", "2g", "4g", "8g", "16g", "32g", "64g"}
        Tick(p, T("Solid: τα αρχεία μαζί, μικρότερο αποτέλεσμα", "Solid: files together, a smaller result"), Function(o) o.Solid, Sub(o, v) o.Solid = v)
        Choice(p, T("Recovery record, για επισκευή αν χαλάσει", "Recovery record, for repair if it gets damaged"), percents.Select(Function(n) If(n = 0, T("Όχι", "No"), n & "%")), Function(o) Array.IndexOf(percents, o.Recovery), Sub(o, i) o.Recovery = percents(i))
        Choice(p, T("Λεξικό. Μεγαλύτερο: μικρότερο αρχείο, περισσότερη μνήμη", "Dictionary. Larger: a smaller archive, more memory"), sizes.Select(Function(s) If(s = "", T("Αυτόματα", "Automatic"), s.Replace("m", " MB").Replace("g", " GB") & If({"8g", "16g", "32g", "64g"}.Contains(s), T("  (ανοίγει μόνο με RAR 7)", "  (opens only with RAR 7)"), ""))), Function(o) Array.IndexOf(sizes, o.Dictionary), Sub(o, i) o.Dictionary = sizes(i))
        Tick(p, T("Τα ίδια αρχεία μόνο μία φορά", "Identical files only once"), Function(o) o.SameOnce, Sub(o, v) o.SameOnce = v)
        Tick(p, T("Πιο αυστηρός έλεγχος αρχείων (BLAKE2)", "Stricter file check (BLAKE2)"), Function(o) o.Blake, Sub(o, v) o.Blake = v)
        Tick(p, T("Κλείδωμα: το αρχείο δεν αλλάζει μετά", "Lock: the archive can't be changed later"), Function(o) o.Lock, Sub(o, v) o.Lock = v)

        If exe Then
            p = Page(T("Φάκελος", "Folder"))
            Choice(p, T("Πού να αποσυμπιέζει", "Where to extract"), {T("Μέσα στο Program Files", "Inside Program Files"), T("Εκεί που βρίσκεται το EXE", "Where the EXE is"), T("Σε δική μου διαδρομή", "In a path of my own")}, Function(o) o.Place, Sub(o, i) o.Place = i)
            Field(p, T("Φάκελος, π.χ. Το παιχνίδι μου  ή  C:\Παιχνίδια  ή  %APPDATA%\MyApp", "Folder, for example My game  or  C:\Games  or  %APPDATA%\MyApp"), Function(o) o.Folder, Sub(o, v) o.Folder = v)
            Tick(p, T("Να θυμάται τον φάκελο που διάλεξε ο χρήστης", "Remember the folder the user chose"), Function(o) o.KeepFolder, Sub(o, v) o.KeepFolder = v)

            p = Page(T("Προγράμματα", "Programs"))
            Area(p, T("Να τρέξει μετά την αποσυμπίεση (ένα σε κάθε γραμμή)", "Run after extracting (one on each line)"), 62, Function(o) o.RunAfter, Sub(o, v) o.RunAfter = v)
            Area(p, T("Να τρέξει πριν την αποσυμπίεση", "Run before extracting"), 62, Function(o) o.RunBefore, Sub(o, v) o.RunBefore = v)
            Hint(p, T("Όνομα με κενά μπαίνει σε εισαγωγικά: ""My setup.exe"" /quiet. Με <Hide>, <Min> ή <Max> μπροστά ανοίγει κρυφό, μικρό ή μεγάλο.", "A name with spaces goes in quotes: ""My setup.exe"" /quiet. With <Hide>, <Min> or <Max> in front it starts hidden, small or large."))
            Tick(p, T("Να περιμένει και να δίνει τον κωδικό εξόδου του προγράμματος", "Wait, and return the program's exit code"), Function(o) o.Wait, Sub(o, v) o.Wait = v)
            Field(p, T("Προσαρμογή κωδικού εξόδου (κενό = 1000)", "Exit code adjustment (empty = 1000)"), Function(o) o.CodeShift, Sub(o, v) o.CodeShift = v, 120)

            p = Page(T("Λειτουργία", "Modes"))
            Dim silents = {0, 2, 1}
            Choice(p, T("Τι να δείχνει", "What it shows"), {T("Όλα", "Everything"), T("Χωρίς το αρχικό παράθυρο, μόνο την πρόοδο", "No start window, only the progress"), T("Τίποτα", "Nothing")}, Function(o) Array.IndexOf(silents, o.Silent), Sub(o, i) o.Silent = silents(i))
            Tick(p, T("Σε προσωρινό φάκελο, που σβήνεται όταν κλείσει το πρόγραμμα", "In a temporary folder, deleted when the program closes"), Function(o) o.Temporary, Sub(o, v) o.Temporary = v)
            Tick(p, T("Μόνο αυτός ο χρήστης να μπαίνει στον προσωρινό φάκελο", "Only this user may open the temporary folder"), Function(o) o.OnlyThisUser, Sub(o, v) o.OnlyThisUser = v)
            Field(p, T("Ερώτηση πριν ξεκινήσει (προαιρετικά)", "Question before it starts (optional)"), Function(o) o.Question, Sub(o, v) o.Question = v)
            Field(p, T("Τίτλος της ερώτησης", "Title of the question"), Function(o) o.QuestionTitle, Sub(o, v) o.QuestionTitle = v)
            Hint(p, T("Ο προσωρινός φάκελος και η ερώτηση θέλουν και πρόγραμμα μετά την αποσυμπίεση.", "The temporary folder and the question also need a program after extracting."))

            p = Page(T("Ενημέρωση", "Update"))
            Dim ways = {"", "U", "F"}
            Choice(p, T("Ποια αρχεία", "Which files"), {T("Όλα", "All of them"), T("Όσα λείπουν ή είναι παλιότερα", "Those missing or older"), T("Μόνο όσα υπάρχουν ήδη και είναι παλιότερα", "Only those already there and older")}, Function(o) Array.IndexOf(ways, o.Update), Sub(o, i) o.Update = ways(i))
            Choice(p, T("Αν υπάρχουν ήδη", "If they are already there"), {T("Να ρωτάει", "Ask"), T("Αντικατάσταση χωρίς ερώτηση", "Replace without asking"), T("Να μένουν τα παλιά", "Leave the old ones")}, Function(o) o.Replace, Sub(o, i) o.Replace = i)

            p = Page(T("Κείμενο", "Text"))
            Field(p, T("Τίτλος του παραθύρου", "Title of the window"), Function(o) o.Title, Sub(o, v) o.Title = v)
            Area(p, T("Κείμενο στο παράθυρο (απλό ή HTML)", "Text in the window (plain or HTML)"), 120, Function(o) o.Message, Sub(o, v) o.Message = v, True)
            Field(p, T("Τίτλος του μηνύματος στο τέλος", "Title of the message at the end"), Function(o) o.DoneTitle, Sub(o, v) o.DoneTitle = v)
            Area(p, T("Μήνυμα στο τέλος", "Message at the end"), 62, Function(o) o.DoneMessage, Sub(o, v) o.DoneMessage = v)

            p = Page(T("Εμφάνιση", "Look"))
            Choose(p, T("Εικονίδιο του EXE (.ico)", "Icon of the EXE (.ico)"), "*.ico", Function(o) o.Icon, Sub(o, v) o.Icon = v)
            Choose(p, T("Λογότυπο στο παράθυρο (.png, 93 × 302)", "Logo in the window (.png, 93 × 302)"), "*.png", Function(o) o.Logo, Sub(o, v) o.Logo = v)
            Choose(p, T("Λογότυπο για οθόνες με μεγέθυνση (.png, 186 × 604)", "Logo for zoomed screens (.png, 186 × 604)"), "*.png", Function(o) o.LargeLogo, Sub(o, v) o.LargeLogo = v)

            p = Page(T("Άδεια χρήσης", "License"))
            Field(p, T("Τίτλος", "Title"), Function(o) o.LicenceTitle, Sub(o, v) o.LicenceTitle = v)
            Area(p, T("Κείμενο που πρέπει να δεχτεί ο χρήστης (απλό ή HTML)", "Text the user has to accept (plain or HTML)"), 250, Function(o) o.Licence, Sub(o, v) o.Licence = v, True)

            p = Page(T("Τύπος EXE", "Kind of EXE"))
            Dim modules = {"Default.SFX", "Default32.SFX", "WinCon.SFX", "WinCon32.SFX"}
            Choice(p, T("Τύπος", "Kind"), {T("Με παράθυρο, για Windows 64-bit", "With a window, for 64-bit Windows"), T("Με παράθυρο, και για παλιά Windows 32-bit", "With a window, for old 32-bit Windows too"), T("Γραμμή εντολών, 64-bit", "Command line, 64-bit"), T("Γραμμή εντολών, 32-bit", "Command line, 32-bit")}, Function(o) Array.IndexOf(modules, o.SfxModule), Sub(o, i) o.SfxModule = modules(i))
            Hint(p, T("Στη γραμμή εντολών δεν ισχύουν ο φάκελος, τα προγράμματα, τα κείμενα και οι συντομεύσεις.", "On the command line the folder, programs, texts and shortcuts don't count."))

            p = Page(T("Για προχωρημένους", "Advanced"))
            Tick(p, T("Να ζητάει δικαιώματα διαχειριστή", "Ask for administrator rights"), Function(o) o.Admin, Sub(o, v) o.Admin = v)
            Area(p, T("Αρχεία που σβήνει πρώτα από τον φάκελο (ένα σε κάθε γραμμή)", "Files it deletes from the folder first (one on each line)"), 62, Function(o) o.Delete, Sub(o, v) o.Delete = v)
            Links(p)

            p = Page(T("Εντολές", "Commands"))
            Hint(p, T("Αυτές οι εντολές μπαίνουν στο EXE. Βγαίνουν από όσα διάλεξες.", "These commands go into the EXE. They come from your choices."))
            _preview = NewArea(350) : _preview.ReadOnly = True : _preview.Font = New Font("Consolas", 9.5F) : p.Controls.Add(_preview)
        End If

        For Each s In _show : s(start) : Next
        Dim left = Theme.Txt(" ")
        If exe Then
            Buttons.Controls.Add(New Btn(T("Άνοιγμα…", "Open…"), "", Look.Ghost, AddressOf LoadSet)) : Buttons.Controls.Add(New Btn(T("Αποθήκευση…", "Save…"), "", Look.Ghost, AddressOf SaveSet))
        End If
        Buttons.Controls.Add(New Btn(T("Όλα όπως στην αρχή", "All as at first"), "", Look.Ghost, Sub() ShowSet(New RarOptions())))
        Finish("OK", Look.Pack)
        AcceptButton = Nothing ' Enter belongs to the long texts
        GoTo1(0)
    End Sub

    Private Sub ShowSet(o As RarOptions)
        For Each s In _show : s(o) : Next
        If _preview IsNot Nothing Then _preview.Text = Result.Script()
    End Sub
    Private Shared Function Filter() As String
        Return T("Επιλογές EXE", "EXE options") & "|*.omnisfx"
    End Function
    Private Sub SaveSet()
        Using d As New SaveFileDialog With {.Filter = Filter(), .FileName = T("Επιλογές", "Options")}
            If d.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                File.WriteAllText(d.FileName, JsonSerializer.Serialize(Result, New JsonSerializerOptions With {.WriteIndented = True}))
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                Notice.Show(Me, T("Δεν αποθηκεύτηκε", "Not saved"), ex.Message, True)
            End Try
        End Using
    End Sub
    Private Sub LoadSet()
        Using d As New OpenFileDialog With {.Filter = Filter(), .CheckFileExists = True}
            If d.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                Dim o = JsonSerializer.Deserialize(Of RarOptions)(File.ReadAllText(d.FileName))
                If o IsNot Nothing Then ShowSet(o)
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is JsonException
                Notice.Show(Me, T("Δεν διαβάζεται", "It can't be read"), ex.Message, True)
            End Try
        End Using
    End Sub

    ' ---------- pages and fields ----------
    Friend ReadOnly Property PageCount As Integer
        Get
            Return _pages.Count
        End Get
    End Property
    Friend Sub GoTo1(index As Integer)
        For i = 0 To _pages.Count - 1
            _pages(i).Tab.Chosen = i = index : _pages(i).Body.Visible = i = index
        Next
        If _preview IsNot Nothing AndAlso index = _pages.Count - 1 Then _preview.Text = Result.Script()
    End Sub
    Private Function Page(name As String) As FlowLayoutPanel
        Dim at = _pages.Count, f As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .FlowDirection = FlowDirection.TopDown, .WrapContents = False, .AutoScroll = True, .Visible = False}
        Dim b As New Btn(name, "", Look.Plain, Sub() GoTo1(at)) With {.AutoSize = False, .Size = New Size(176, 34), .Margin = New Padding(0, 0, 0, 4)}
        _pages.Add((b, f)) : _side.Controls.Add(b) : _room.Controls.Add(f)
        Return f
    End Function
    Private Shared Function Head(p As Control, text As String) As Label
        Dim l = Theme.Txt(text)
        l.Margin = New Padding(0, 8, 0, 4) : l.MaximumSize = New Size(Wide, 0) : p.Controls.Add(l)
        Return l
    End Function
    Private Shared Sub Hint(p As Control, text As String)
        Dim l = Theme.Txt(text, 9.0F, c:=Theme.Muted)
        l.Margin = New Padding(0, 4, 0, 6) : l.MaximumSize = New Size(Wide, 0) : p.Controls.Add(l)
    End Sub
    Private Sub Tick(p As Control, text As String, read As Func(Of RarOptions, Boolean), write As Action(Of RarOptions, Boolean))
        Dim t1 = Theme.Tick(text)
        t1.Margin = New Padding(0, 6, 0, 4) : p.Controls.Add(t1)
        _show.Add(Sub(o) t1.Checked = read(o)) : _keep.Add(Sub(o) write(o, t1.Checked))
    End Sub
    Private Sub Choice(p As Control, text As String, items As IEnumerable(Of String), read As Func(Of RarOptions, Integer), write As Action(Of RarOptions, Integer))
        Head(p, text)
        Dim c = Theme.Combo(items, 0, 360)
        c.AccessibleName = text : c.MaxDropDownItems = 20 : p.Controls.Add(c)
        _show.Add(Sub(o) c.SelectedIndex = Math.Max(0, Math.Min(c.Items.Count - 1, read(o)))) : _keep.Add(Sub(o) write(o, c.SelectedIndex))
    End Sub
    Private Function Field(p As Control, text As String, read As Func(Of RarOptions, String), write As Action(Of RarOptions, String), Optional width As Integer = Wide) As TextBox
        Head(p, text)
        Dim b = Theme.Box(width)
        b.AccessibleName = text : p.Controls.Add(b)
        _show.Add(Sub(o) b.Text = read(o)) : _keep.Add(Sub(o) write(o, b.Text))
        Return b
    End Function
    Private Shared Function NewArea(height As Integer) As TextBox
        Return New TextBox With {.Multiline = True, .AcceptsReturn = True, .ScrollBars = ScrollBars.Vertical, .Size = New Size(Wide, height), .MaxLength = 100000, .BorderStyle = BorderStyle.FixedSingle, .BackColor = Theme.Card, .ForeColor = Theme.Ink, .Margin = New Padding(0, 0, 0, 6)}
    End Function
    Private Sub Area(p As Control, text As String, height As Integer, read As Func(Of RarOptions, String), write As Action(Of RarOptions, String), Optional fromFile As Boolean = False)
        Head(p, text)
        Dim b = NewArea(height)
        b.AccessibleName = text : p.Controls.Add(b)
        _show.Add(Sub(o) b.Text = read(o).Replace(vbCrLf, vbLf).Replace(vbLf, vbCrLf)) : _keep.Add(Sub(o) write(o, b.Text))
        If Not fromFile Then Return
        p.Controls.Add(New Btn(T("Από αρχείο…", "From a file…"), "", Look.Plain, Sub()
                                                                                 Using d As New OpenFileDialog With {.Filter = T("Κείμενο ή HTML", "Text or HTML") & "|*.txt;*.htm;*.html|" & T("Όλα τα αρχεία", "All files") & "|*.*"}
                                                                                     If d.ShowDialog(Me) <> DialogResult.OK Then Return
                                                                                     Try
                                                                                         b.Text = File.ReadAllText(d.FileName).Replace(vbCrLf, vbLf).Replace(vbLf, vbCrLf)
                                                                                     Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                                                                                         Notice.Show(Me, T("Δεν διαβάζεται", "It can't be read"), ex.Message, True)
                                                                                     End Try
                                                                                 End Using
                                                                             End Sub) With {.Margin = New Padding(0, 0, 0, 4)})
    End Sub
    Private Sub Choose(p As Control, text As String, kinds As String, read As Func(Of RarOptions, String), write As Action(Of RarOptions, String))
        Head(p, text)
        Dim b = Theme.Box(470), row As New FlowLayoutPanel With {.AutoSize = True, .WrapContents = False, .Margin = New Padding(0)}
        b.AccessibleName = text : b.Anchor = AnchorStyles.Left : row.Controls.Add(b)
        row.Controls.Add(New Btn("…", "", Look.Plain, Sub()
                                                          Using d As New OpenFileDialog With {.Filter = text & "|" & kinds, .CheckFileExists = True}
                                                              If d.ShowDialog(Me) = DialogResult.OK Then b.Text = d.FileName
                                                          End Using
                                                      End Sub) With {.Margin = New Padding(6, 0, 0, 4), .AccessibleName = text})
        p.Controls.Add(row)
        _show.Add(Sub(o) b.Text = read(o)) : _keep.Add(Sub(o) write(o, b.Text.Trim().Trim(""""c)))
    End Sub

    ''' <summary>The shortcuts: a list, and add, change, remove.</summary>
    Private Sub Links(p As Control)
        Head(p, T("Συντομεύσεις που φτιάχνει", "Shortcuts it makes"))
        Dim list As New ListBox With {.Size = New Size(Wide, 96), .BorderStyle = BorderStyle.FixedSingle, .BackColor = Theme.Card, .ForeColor = Theme.Ink, .IntegralHeight = False, .Margin = New Padding(0, 0, 0, 6), .AccessibleName = T("Συντομεύσεις", "Shortcuts")}
        Dim places = {("D", T("Επιφάνεια εργασίας", "Desktop")), ("P", T("Μενού Έναρξη", "Start menu")), ("T", T("Ξεκινάει με τα Windows", "Starts with Windows"))}
        Dim fill = Sub()
                       list.Items.Clear()
                       For Each s In _links : list.Items.Add(places.First(Function(x) x.Item1 = s.Kind).Item2 & ":  " & If(s.Name = "", s.File, s.Name & "  (" & s.File & ")")) : Next
                   End Sub
        Dim edit = Sub(s As RarShortcut, isNew As Boolean)
                       Using d As New ShortcutDialog(s, places)
                           If d.ShowDialog(Me) <> DialogResult.OK Then Return
                           d.Write(s) : If isNew Then _links.Add(s)
                           fill()
                       End Using
                   End Sub
        AddHandler list.DoubleClick, Sub() If list.SelectedIndex >= 0 Then edit(_links(list.SelectedIndex), False)
        p.Controls.Add(list)
        Dim row As New FlowLayoutPanel With {.AutoSize = True, .WrapContents = False, .Margin = New Padding(0)}
        row.Controls.Add(New Btn(T("Προσθήκη…", "Add…"), "plus", Look.Plain, Sub() edit(New RarShortcut(), True)) With {.Margin = New Padding(0, 0, 6, 0)})
        row.Controls.Add(New Btn(T("Αλλαγή…", "Change…"), "", Look.Plain, Sub() If list.SelectedIndex >= 0 Then edit(_links(list.SelectedIndex), False)) With {.Margin = New Padding(0, 0, 6, 0)})
        row.Controls.Add(New Btn(T("Αφαίρεση", "Remove"), "x", Look.Plain, Sub()
                                                                                If list.SelectedIndex < 0 Then Return
                                                                                _links.RemoveAt(list.SelectedIndex) : fill()
                                                                            End Sub) With {.Margin = New Padding(0)})
        p.Controls.Add(row)
        _show.Add(Sub(o)
                      _links = o.Copy().Shortcuts.Where(Function(s) places.Any(Function(x) x.Item1 = s.Kind)).ToList() : fill()
                  End Sub)
        _keep.Add(Sub(o) o.Shortcuts = New RarOptions With {.Shortcuts = _links}.Copy().Shortcuts)
    End Sub

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If DialogResult = DialogResult.OK Then
            Dim wrong = If(_exe, Result.Problem(), "")
            If wrong <> "" Then e.Cancel = True : Notice.Show(Me, T("Κάτι δεν ταιριάζει", "Something doesn't fit"), wrong)
        End If
        MyBase.OnFormClosing(e)
    End Sub
End Class

Public Class ShortcutDialog
    Inherits Dlg
    Private ReadOnly _place As ComboBox, _kinds As String(), _boxes As New List(Of TextBox)
    Public Sub New(s As RarShortcut, places As IEnumerable(Of (String, String)))
        MyBase.New(T("Συντόμευση", "Shortcut"))
        _kinds = places.Select(Function(x) x.Item1).ToArray()
        Body.Controls.Add(Theme.Txt(T("Πού", "Where"))) : _place = Theme.Combo(places.Select(Function(x) x.Item2), Array.IndexOf(_kinds, s.Kind), 380) : Body.Controls.Add(_place)
        For Each f In {(T("Ποιο αρχείο ανοίγει, π.χ. bin\game.exe", "Which file it opens, for example bin\game.exe"), s.File), (T("Όνομα της συντόμευσης", "Name of the shortcut"), s.Name), (T("Περιγραφή", "Description"), s.About),
                       (T("Μέσα σε φάκελο (προαιρετικά)", "Inside a folder (optional)"), s.Folder), (T("Εικονίδιο (προαιρετικά)", "Icon (optional)"), s.Icon)}
            Body.Controls.Add(Theme.Txt(f.Item1))
            Dim b = Theme.Box(380)
            b.Text = f.Item2 : b.AccessibleName = f.Item1 : Body.Controls.Add(b) : _boxes.Add(b)
        Next
        Finish("OK") : ActiveControl = _boxes(0)
    End Sub
    Public Sub Write(s As RarShortcut)
        s.Kind = _kinds(_place.SelectedIndex) : s.File = _boxes(0).Text.Trim() : s.Name = _boxes(1).Text.Trim() : s.About = _boxes(2).Text.Trim() : s.Folder = _boxes(3).Text.Trim() : s.Icon = _boxes(4).Text.Trim()
    End Sub
    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If DialogResult = DialogResult.OK AndAlso _boxes(0).Text.Trim() = "" Then e.Cancel = True : ActiveControl = _boxes(0)
        MyBase.OnFormClosing(e)
    End Sub
End Class
