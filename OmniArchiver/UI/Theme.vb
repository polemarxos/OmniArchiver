Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

''' <summary>Colours for light and dark. Green = take out, orange = pack.</summary>
Public Module Theme
    Public Property Dark As Boolean

    Private Function Pick(light As Integer, dark1 As Integer) As Color
        Return Color.FromArgb(255, Color.FromArgb(If(Dark, dark1, light)))
    End Function
    Public ReadOnly Property Back As Color
        Get
            Return Pick(&HF5F6F4, &H1C1E1D)
        End Get
    End Property
    Public ReadOnly Property Card As Color
        Get
            Return Pick(&HFFFFFF, &H262928)
        End Get
    End Property
    Public ReadOnly Property Rail As Color
        Get
            Return Pick(&HE9ECE8, &H161817)
        End Get
    End Property
    Public ReadOnly Property Line As Color
        Get
            Return Pick(&HD5DAD5, &H3A3F3D)
        End Get
    End Property
    Public ReadOnly Property Hover As Color
        Get
            Return Pick(&HDDE3DD, &H323735)
        End Get
    End Property
    Public ReadOnly Property Ink As Color
        Get
            Return Pick(&H1E2421, &HECEFED)
        End Get
    End Property
    Public ReadOnly Property Muted As Color
        Get
            Return Pick(&H5C6761, &HA3ADA8)
        End Get
    End Property
    Public ReadOnly Property Green As Color
        Get
            Return Pick(&H1C7A54, &H2E9468)
        End Get
    End Property
    Public ReadOnly Property Orange As Color
        Get
            Return Pick(&HB8580F, &HC96A20)
        End Get
    End Property
    Public ReadOnly Property Red As Color
        Get
            Return Pick(&HB3302C, &HE8807A)
        End Get
    End Property
    Public ReadOnly Property Selected As Color
        Get
            Return Pick(&HD6EBE0, &H27493A)
        End Get
    End Property

    ''' <summary>Pixels for this screen's zoom.</summary>
    Public Function Px(c As Control, n As Double) As Integer
        Return CInt(Math.Round(n * c.DeviceDpi / 96))
    End Function

    Public Function Rounded(r As RectangleF, radius As Single) As GraphicsPath
        Dim p As New GraphicsPath(), d = Math.Max(1, radius * 2)
        p.AddArc(r.X, r.Y, d, d, 180, 90)
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90)
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90)
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90)
        p.CloseFigure()
        Return p
    End Function

    Public Function Mix(a As Color, b As Color, share As Double) As Color
        Return Color.FromArgb(CInt(a.R + (CInt(b.R) - a.R) * share), CInt(a.G + (CInt(b.G) - a.G) * share), CInt(a.B + (CInt(b.B) - a.B) * share))
    End Function

    Public Function Txt(text As String, Optional size As Single = 9.75F, Optional bold As Boolean = False, Optional c As Color? = Nothing) As Label
        Return New Label With {.Text = text, .AutoSize = True, .Font = New Font("Segoe UI", size, If(bold, FontStyle.Bold, FontStyle.Regular)), .ForeColor = If(c, Ink), .BackColor = Color.Transparent, .UseMnemonic = False, .Margin = New Padding(0, 0, 0, 6)}
    End Function

    Public Function Box(Optional width As Integer = 200) As TextBox
        Return New TextBox With {.Width = width, .BorderStyle = BorderStyle.FixedSingle, .BackColor = Card, .ForeColor = Ink, .Margin = New Padding(0, 0, 0, 6)}
    End Function

    Public Function Tick(text As String, Optional on1 As Boolean = False) As CheckBox
        Return New CheckBox With {.Text = text, .AutoSize = True, .Checked = on1, .ForeColor = Ink, .BackColor = Color.Transparent, .UseMnemonic = False, .Margin = New Padding(0, 2, 0, 4), .Cursor = Cursors.Hand}
    End Function

    Public Function Combo(items As IEnumerable(Of String), index As Integer, Optional width As Integer = 200) As ComboBox
        Dim c As New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Width = width, .BackColor = Card, .ForeColor = Ink, .FlatStyle = FlatStyle.Flat, .Margin = New Padding(0, 0, 0, 6)}
        c.Items.AddRange(items.Cast(Of Object)().ToArray())
        If c.Items.Count > 0 Then c.SelectedIndex = Math.Max(0, Math.Min(index, c.Items.Count - 1))
        Return c
    End Function
End Module

''' <summary>Small line drawings on a 24 x 24 grid. No icon font is needed.</summary>
Public Module Glyph
    Private Sub Ln(g As Graphics, p As Pen, ParamArray v As Double())
        Dim pts(v.Length \ 2 - 1) As PointF
        For i = 0 To pts.Length - 1 : pts(i) = New PointF(CSng(v(i * 2)), CSng(v(i * 2 + 1))) : Next
        g.DrawLines(p, pts)
    End Sub
    Public Sub Draw(g As Graphics, name As String, r As RectangleF, c As Color)
        Dim state = g.Save()
        g.SmoothingMode = SmoothingMode.AntiAlias
        g.TranslateTransform(r.X, r.Y)
        g.ScaleTransform(r.Width / 24, r.Height / 24)
        Using p As New Pen(c, 1.8F) With {.StartCap = LineCap.Round, .EndCap = LineCap.Round, .LineJoin = LineJoin.Round}, b As New SolidBrush(c)
            Select Case name
                Case "home" : Ln(g, p, 3, 11, 12, 4, 21, 11) : Ln(g, p, 6, 9.5, 6, 20, 18, 20, 18, 9.5)
                Case "box" : g.DrawRectangle(p, 4, 9, 16, 11) : Ln(g, p, 4, 9, 6, 4, 18, 4, 20, 9) : Ln(g, p, 12, 4, 12, 12)
                Case "out" : Ln(g, p, 4, 13, 4, 20, 20, 20, 20, 13) : Ln(g, p, 12, 15, 12, 3.5) : Ln(g, p, 7.5, 8, 12, 3.5, 16.5, 8)
                Case "in" : Ln(g, p, 4, 13, 4, 20, 20, 20, 20, 13) : Ln(g, p, 12, 3.5, 12, 15) : Ln(g, p, 7.5, 10.5, 12, 15, 16.5, 10.5)
                Case "tools" : g.DrawEllipse(p, 4, 4, 6, 6) : g.DrawRectangle(p, 14, 4, 6, 6) : g.DrawRectangle(p, 4, 14, 6, 6) : Ln(g, p, 17, 13.5, 20.5, 20, 13.5, 20, 17, 13.5)
                Case "key" : g.DrawEllipse(p, 3.5F, 8, 8, 8) : Ln(g, p, 11.5, 12, 20.5, 12, 20.5, 16) : Ln(g, p, 16.5, 12, 16.5, 15)
                Case "gear"
                    g.DrawEllipse(p, 8.5F, 8.5F, 7, 7)
                    For i = 0 To 7
                        Dim a = i * Math.PI / 4
                        g.DrawLine(p, CSng(12 + 6 * Math.Cos(a)), CSng(12 + 6 * Math.Sin(a)), CSng(12 + 8.7 * Math.Cos(a)), CSng(12 + 8.7 * Math.Sin(a)))
                    Next
                Case "plus" : Ln(g, p, 12, 5, 12, 19) : Ln(g, p, 5, 12, 19, 12)
                Case "trash" : Ln(g, p, 4.5, 7, 19.5, 7) : Ln(g, p, 6.5, 7, 7.5, 20, 16.5, 20, 17.5, 7) : Ln(g, p, 9, 7, 9, 4, 15, 4, 15, 7)
                Case "check" : Ln(g, p, 5, 12.5, 10, 17.5, 19.5, 7)
                Case "swap" : Ln(g, p, 4, 8.5, 19, 8.5) : Ln(g, p, 15.5, 5, 19, 8.5, 15.5, 12) : Ln(g, p, 20, 15.5, 5, 15.5) : Ln(g, p, 8.5, 12, 5, 15.5, 8.5, 19)
                Case "more" : For Each x In {5.0F, 12.0F, 19.0F} : g.FillEllipse(b, x - 1.7F, 10.3F, 3.4F, 3.4F) : Next
                Case "up" : Ln(g, p, 12, 19, 12, 5) : Ln(g, p, 6, 11, 12, 5, 18, 11)
                Case "folder" : Ln(g, p, 3, 19, 3, 5, 9.5, 5, 11.5, 7.5, 21, 7.5, 21, 19, 3, 19)
                Case "file" : Ln(g, p, 6, 3, 14, 3, 18.5, 7.5, 18.5, 21, 6, 21, 6, 3) : Ln(g, p, 14, 3, 14, 7.5, 18.5, 7.5)
                Case "search" : g.DrawEllipse(p, 4, 4, 11.5F, 11.5F) : Ln(g, p, 14, 14, 20, 20)
                Case "eye" : g.DrawBezier(p, 2.5F, 12, 7, 4.5F, 17, 4.5F, 21.5F, 12) : g.DrawBezier(p, 2.5F, 12, 7, 19.5F, 17, 19.5F, 21.5F, 12) : g.DrawEllipse(p, 9.2F, 9.2F, 5.6F, 5.6F)
                Case "dice" : g.DrawRectangle(p, 4, 4, 16, 16) : For Each q In {New PointF(8.5F, 8.5F), New PointF(15.5F, 8.5F), New PointF(12, 12), New PointF(8.5F, 15.5F), New PointF(15.5F, 15.5F)} : g.FillEllipse(b, q.X - 1.4F, q.Y - 1.4F, 2.8F, 2.8F) : Next
                Case "lock" : g.DrawRectangle(p, 5.5F, 11, 13, 9) : g.DrawArc(p, 8, 4, 8, 10, 180, 180) : Ln(g, p, 8, 9, 8, 11) : Ln(g, p, 16, 9, 16, 11)
                Case "hash" : Ln(g, p, 9, 4, 7, 20) : Ln(g, p, 17, 4, 15, 20) : Ln(g, p, 5, 9, 20, 9) : Ln(g, p, 4, 15, 19, 15)
                Case "cut" : g.DrawRectangle(p, 4, 6, 6, 12) : g.DrawRectangle(p, 14, 6, 6, 12) : Ln(g, p, 12, 3, 12, 6) : Ln(g, p, 12, 10.5, 12, 13.5) : Ln(g, p, 12, 18, 12, 21)
                Case "join" : g.DrawRectangle(p, 3.5F, 7, 8.5F, 10) : g.DrawRectangle(p, 12, 7, 8.5F, 10)
                Case "twins" : g.DrawRectangle(p, 4, 4, 11, 12) : Ln(g, p, 18, 8, 20, 8, 20, 20, 9, 20, 9, 18.5)
                Case "fire" : g.DrawBezier(p, 12, 3, 13, 8, 19, 10, 18, 15.5F) : g.DrawBezier(p, 18, 15.5F, 17, 21, 7, 21, 6, 15.5F) : g.DrawBezier(p, 6, 15.5F, 5.5F, 12, 8, 11, 8.5F, 8) : g.DrawBezier(p, 8.5F, 8, 11, 9, 11.5F, 6, 12, 3)
                Case "copy" : g.DrawRectangle(p, 8, 8, 12, 12) : Ln(g, p, 16, 8, 16, 4, 4, 4, 4, 16, 8, 16)
                Case "mend" : Ln(g, p, 4.5, 13, 4.5, 5, 12, 3, 19.5, 5, 19.5, 13) : g.DrawBezier(p, 4.5F, 13, 5, 17, 9, 19.5F, 12, 21) : g.DrawBezier(p, 12, 21, 15, 19.5F, 19, 17, 19.5F, 13) : Ln(g, p, 12, 7.5, 12, 15.5) : Ln(g, p, 8, 11.5, 16, 11.5)
                Case "x" : Ln(g, p, 6, 6, 18, 18) : Ln(g, p, 18, 6, 6, 18)
                Case "down" : Ln(g, p, 6, 9, 12, 15, 18, 9)
                Case "info" : g.DrawEllipse(p, 3.5F, 3.5F, 17, 17) : Ln(g, p, 12, 11, 12, 16.5) : g.FillEllipse(b, 10.8F, 6.6F, 2.4F, 2.4F)
                Case "pen" : Ln(g, p, 5, 19, 6, 15, 16, 5, 19, 8, 9, 18, 5, 19)
                Case "pause" : Ln(g, p, 9, 6, 9, 18) : Ln(g, p, 15, 6, 15, 18)
                Case "play" : Ln(g, p, 8, 5, 18, 12, 8, 19, 8, 5)
            End Select
        End Using
        g.Restore(state)
    End Sub
End Module

Public Enum Look
    Plain
    Take
    Pack
    Ghost
    Nav
End Enum

''' <summary>A rounded button with an optional drawing in front of the text.</summary>
Public Class Btn
    Inherits Button
    Private _hot As Boolean, _down As Boolean, _on As Boolean
    Public Property Kind As Look
    Public Property Icon1 As String = ""
    Public Property Big As Boolean

    Public Sub New(text As String, Optional icon As String = "", Optional kind As Look = Look.Plain, Optional onClick As Action = Nothing)
        SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Me.Text = text : Icon1 = icon : Me.Kind = kind
        AutoSize = True : AutoSizeMode = AutoSizeMode.GrowAndShrink : UseMnemonic = False
        Margin = New Padding(0, 0, 8, 0) : Cursor = Cursors.Hand : FlatStyle = FlatStyle.Flat
        If kind = Look.Take OrElse kind = Look.Pack Then Font = New Font("Segoe UI Semibold", 9.75F)
        If onClick IsNot Nothing Then AddHandler Click, Sub() onClick()
    End Sub

    ''' <summary>Pressed in: the chosen one of a group.</summary>
    Public Property Chosen As Boolean
        Get
            Return _on
        End Get
        Set(value As Boolean)
            _on = value
            AccessibleDescription = If(value, T("επιλεγμένο", "selected"), "")
            Invalidate()
        End Set
    End Property

    Public Overrides Function GetPreferredSize(proposed As Size) As Size
        Dim t1 = If(Text = "", Size.Empty, TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix Or TextFormatFlags.NoPadding))
        Dim w = t1.Width + If(Icon1 = "", 0, Theme.Px(Me, 18)) + If(Text <> "" AndAlso Icon1 <> "", Theme.Px(Me, 7), 0) + Theme.Px(Me, If(Text = "", 14, If(Big, 36, 24)))
        Return New Size(Math.Max(w, MinimumSize.Width), Math.Max(Theme.Px(Me, If(Big, 42, 32)), t1.Height + Theme.Px(Me, 10)))
    End Function

    Protected Overrides Sub OnMouseEnter(e As EventArgs)
        _hot = True : Invalidate() : MyBase.OnMouseEnter(e)
    End Sub
    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        _hot = False : _down = False : Invalidate() : MyBase.OnMouseLeave(e)
    End Sub
    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        _down = True : Invalidate() : MyBase.OnMouseDown(e)
    End Sub
    Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
        _down = False : Invalidate() : MyBase.OnMouseUp(e)
    End Sub
    Protected Overrides Sub OnTextChanged(e As EventArgs)
        MyBase.OnTextChanged(e) : AccessibleName = Text : Invalidate()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics, behind = If(Parent Is Nothing, Theme.Back, SolidBehind(Parent)), fill As Color, ink As Color, border As Color
        g.Clear(behind)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Select Case Kind
            Case Look.Take, Look.Pack
                fill = If(Kind = Look.Take, Theme.Green, Theme.Orange) : ink = Color.White : border = fill
                If _hot Then fill = Theme.Mix(fill, Color.White, 0.1)
                If _down Then fill = Theme.Mix(fill, Color.Black, 0.12)
            Case Look.Nav
                fill = If(_on, Theme.Card, If(_hot, Theme.Hover, behind)) : ink = Theme.Ink : border = fill
            Case Look.Ghost
                fill = If(_hot, Theme.Hover, behind) : ink = Theme.Ink : border = fill
            Case Else
                fill = If(_on, Theme.Selected, If(_hot, Theme.Hover, Theme.Card)) : ink = Theme.Ink : border = If(_on, Theme.Green, Theme.Line)
        End Select
        If Not Enabled Then
            If Kind = Look.Take OrElse Kind = Look.Pack Then fill = Theme.Mix(Theme.Muted, behind, 0.6) : border = fill : ink = behind Else ink = Theme.Mix(Theme.Muted, behind, 0.45) : fill = behind
        End If
        Dim r As New RectangleF(0.5F, 0.5F, Width - 1.5F, Height - 1.5F)
        Using p = Theme.Rounded(r, Theme.Px(Me, 6)), b As New SolidBrush(fill), pen1 As New Pen(border)
            g.FillPath(b, p) : g.DrawPath(pen1, p)
        End Using
        If Focused AndAlso ShowFocusCues Then
            Using p = Theme.Rounded(New RectangleF(2.5F, 2.5F, Width - 5.5F, Height - 5.5F), Theme.Px(Me, 4)), pen1 As New Pen(ink) With {.DashStyle = DashStyle.Dot}
                g.DrawPath(pen1, p)
            End Using
        End If
        Dim ic = If(Icon1 = "", 0, Theme.Px(Me, 18)), gap = If(Text <> "" AndAlso Icon1 <> "", Theme.Px(Me, 7), 0)
        Dim flags = TextFormatFlags.NoPrefix Or TextFormatFlags.NoPadding Or TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis Or TextFormatFlags.SingleLine
        Dim tw = If(Text = "", 0, TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPrefix Or TextFormatFlags.NoPadding).Width)
        Dim x = If(TextAlign = ContentAlignment.MiddleLeft, Theme.Px(Me, 12), Math.Max(Theme.Px(Me, 4), (Width - ic - gap - tw) \ 2))
        If ic > 0 Then Glyph.Draw(g, Icon1, New RectangleF(x, (Height - ic) / 2.0F, ic, ic), If(Kind = Look.Nav AndAlso _on, Theme.Green, ink))
        If Text <> "" Then TextRenderer.DrawText(g, Text, Font, New Rectangle(x + ic + gap, 0, Math.Max(1, Width - x - ic - gap - Theme.Px(Me, 4)), Height), ink, flags)
    End Sub

    Friend Shared Function SolidBehind(c As Control) As Color
        While c IsNot Nothing AndAlso c.BackColor.A < 255 : c = c.Parent : End While
        Return If(c Is Nothing, Theme.Back, c.BackColor)
    End Function
End Class

''' <summary>The two big targets of the first page: click or drop files.</summary>
Public Class DropCard
    Inherits Control
    Private _hot As Boolean, _over As Boolean
    Private ReadOnly _icon As String, _title As String, _hint As String, _pack As Boolean
    Public Event Dropped(files As String())

    Public Sub New(icon As String, title As String, hint As String, pack As Boolean)
        SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.Selectable, True)
        _icon = icon : _title = title : _hint = hint : _pack = pack
        AllowDrop = True : Cursor = Cursors.Hand : TabStop = True : Dock = DockStyle.Fill
        AccessibleName = title & ". " & hint : AccessibleRole = AccessibleRole.PushButton
    End Sub
    Protected Overrides Sub OnMouseEnter(e As EventArgs)
        _hot = True : Invalidate() : MyBase.OnMouseEnter(e)
    End Sub
    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        _hot = False : Invalidate() : MyBase.OnMouseLeave(e)
    End Sub
    Protected Overrides Sub OnGotFocus(e As EventArgs)
        Invalidate() : MyBase.OnGotFocus(e)
    End Sub
    Protected Overrides Sub OnLostFocus(e As EventArgs)
        Invalidate() : MyBase.OnLostFocus(e)
    End Sub
    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        If e.KeyCode = Keys.Enter OrElse e.KeyCode = Keys.Space Then OnClick(EventArgs.Empty)
        MyBase.OnKeyDown(e)
    End Sub
    Protected Overrides Sub OnDragEnter(e As DragEventArgs)
        If e.Data.GetDataPresent(DataFormats.FileDrop) Then e.Effect = DragDropEffects.Copy : _over = True : Invalidate()
        MyBase.OnDragEnter(e)
    End Sub
    Protected Overrides Sub OnDragLeave(e As EventArgs)
        _over = False : Invalidate() : MyBase.OnDragLeave(e)
    End Sub
    Protected Overrides Sub OnDragDrop(e As DragEventArgs)
        _over = False : Invalidate()
        Dim f = TryCast(e.Data.GetData(DataFormats.FileDrop), String())
        ' after the drop is over, so that the Explorer window is not left waiting
        If f IsNot Nothing AndAlso f.Length > 0 Then BeginInvoke(Sub() RaiseEvent Dropped(f))
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics, c = If(_pack, Theme.Orange, Theme.Green)
        g.Clear(Btn.SolidBehind(Parent))
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim r As New RectangleF(1.5F, 1.5F, Width - 3.5F, Height - 3.5F)
        Using p = Theme.Rounded(r, Theme.Px(Me, 12)), b As New SolidBrush(If(_over, Theme.Mix(Theme.Card, c, 0.22), If(_hot, Theme.Mix(Theme.Card, c, 0.09), Theme.Card))),
              pen1 As New Pen(If(_over OrElse _hot OrElse Focused, c, Theme.Line), Theme.Px(Me, If(_over OrElse Focused, 2, 1.4))) With {.DashStyle = DashStyle.Dash}
            g.FillPath(b, p) : g.DrawPath(pen1, p)
        End Using
        Dim d = Theme.Px(Me, 60), top = (Height - Theme.Px(Me, 154)) \ 2, cx = Width \ 2
        Using b As New SolidBrush(c) : g.FillEllipse(b, cx - d \ 2, top, d, d) : End Using
        Dim ic = Theme.Px(Me, 32)
        Glyph.Draw(g, _icon, New RectangleF(cx - ic / 2.0F, top + (d - ic) / 2.0F, ic, ic), Color.White)
        Dim flags = TextFormatFlags.HorizontalCenter Or TextFormatFlags.NoPrefix Or TextFormatFlags.WordBreak, pad = Theme.Px(Me, 16)
        Using f As New Font("Segoe UI Semibold", 15.0F) : TextRenderer.DrawText(g, _title, f, New Rectangle(pad, top + d + Theme.Px(Me, 12), Width - 2 * pad, Theme.Px(Me, 34)), Theme.Ink, flags) : End Using
        TextRenderer.DrawText(g, _hint, Font, New Rectangle(pad, top + d + Theme.Px(Me, 50), Width - 2 * pad, Theme.Px(Me, 46)), Theme.Muted, flags)
    End Sub
End Class

''' <summary>Five steps to choose from, with their names underneath.</summary>
Public Class Steps
    Inherits Control
    Private _v As Integer
    Private _names As String()
    Public Event Changed()
    Public Sub New(names As String(), value As Integer)
        SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.Selectable, True)
        _names = names : _v = value : Height = 48 : Cursor = Cursors.Hand : TabStop = True
        AccessibleRole = AccessibleRole.Slider : AccessibleName = T("Συμπίεση", "Compression")
    End Sub
    Public Property Value As Integer
        Get
            Return _v
        End Get
        Set(value As Integer)
            value = Math.Max(0, Math.Min(_names.Length - 1, value))
            If value = _v Then Return
            _v = value : AccessibleDescription = _names(value) : Invalidate() : RaiseEvent Changed()
        End Set
    End Property
    ''' <summary>Other steps, for a format with levels of its own.</summary>
    Public Sub SetNames(names As String(), value As Integer)
        _names = names : _v = Math.Max(0, Math.Min(names.Length - 1, value)) : AccessibleDescription = _names(_v) : Invalidate() : RaiseEvent Changed()
    End Sub
    Protected Overrides Function IsInputKey(k As Keys) As Boolean
        Return k = Keys.Left OrElse k = Keys.Right OrElse MyBase.IsInputKey(k)
    End Function
    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        If e.KeyCode = Keys.Left Then Value -= 1
        If e.KeyCode = Keys.Right Then Value += 1
        MyBase.OnKeyDown(e)
    End Sub
    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        Focus() : If e.Button = MouseButtons.Left Then Value = (e.X * _names.Length) \ Math.Max(1, Width)
        MyBase.OnMouseDown(e)
    End Sub
    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        If e.Button = MouseButtons.Left Then Value = (Math.Max(0, e.X) * _names.Length) \ Math.Max(1, Width)
        MyBase.OnMouseMove(e)
    End Sub
    Protected Overrides Sub OnGotFocus(e As EventArgs)
        Invalidate() : MyBase.OnGotFocus(e)
    End Sub
    Protected Overrides Sub OnLostFocus(e As EventArgs)
        Invalidate() : MyBase.OnLostFocus(e)
    End Sub
    Protected Overrides Sub OnEnabledChanged(e As EventArgs)
        Invalidate() : MyBase.OnEnabledChanged(e)
    End Sub
    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics, back1 = Btn.SolidBehind(Parent), n = _names.Length, w = Width / CSng(n), y = Theme.Px(Me, 12), c = If(Enabled, Theme.Orange, Theme.Line)
        g.Clear(back1) : g.SmoothingMode = SmoothingMode.AntiAlias
        Using p As New Pen(Theme.Line, Theme.Px(Me, 4)) With {.StartCap = LineCap.Round, .EndCap = LineCap.Round} : g.DrawLine(p, w / 2, y, Width - w / 2, y) : End Using
        If _v > 0 Then
            Using p As New Pen(c, Theme.Px(Me, 4)) With {.StartCap = LineCap.Round} : g.DrawLine(p, w / 2, y, w / 2 + _v * w, y) : End Using
        End If
        For i = 0 To n - 1
            Dim d = Theme.Px(Me, If(i = _v, 18, 10))
            Using b As New SolidBrush(If(i <= _v, c, Theme.Line)) : g.FillEllipse(b, w / 2 + i * w - d / 2.0F, y - d / 2.0F, d, d) : End Using
        Next
        If Focused Then
            Dim d = Theme.Px(Me, 22)
            Using p As New Pen(Theme.Ink, 1.2F) : g.DrawEllipse(p, w / 2 + _v * w - d / 2.0F, y - d / 2.0F, d, d) : End Using
        End If
        ' only the chosen name: five long words don't fit side by side
        Dim size1 = TextRenderer.MeasureText(_names(_v), Font), x = CInt(Math.Max(0, Math.Min(Width - size1.Width, w / 2 + _v * w - size1.Width / 2)))
        TextRenderer.DrawText(g, _names(_v), Font, New Point(x, Theme.Px(Me, 26)), If(Enabled, Theme.Ink, Theme.Muted), TextFormatFlags.NoPrefix)
    End Sub
End Class

''' <summary>A plain progress bar; -1 = something moves but nobody knows how much is left.</summary>
Public Class Bar
    Inherits Control
    Private _p As Double = -1, _phase As Integer
    Public Property Fill1 As Color = Theme.Green
    Public Sub New()
        SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Height = 10 : AccessibleRole = AccessibleRole.ProgressBar
    End Sub
    Public Sub Show1(percent As Double)
        _p = percent : _phase = (_phase + 4) Mod 130 : AccessibleDescription = If(percent < 0, "", CInt(percent) & "%") : Invalidate()
    End Sub
    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        e.Graphics.Clear(Btn.SolidBehind(Parent))
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias
        Using p = Theme.Rounded(New RectangleF(0, 0, Width - 1, Height - 1), Height / 2.0F - 0.5F), b As New SolidBrush(Theme.Line), f As New SolidBrush(Fill1)
            e.Graphics.FillPath(b, p)
            e.Graphics.SetClip(p)
            If _p >= 0 Then e.Graphics.FillRectangle(f, 0, 0, CSng(Width * _p / 100), Height) Else e.Graphics.FillRectangle(f, Width * (_phase - 30) / 100.0F, 0, Width * 0.3F, Height)
        End Using
    End Sub
End Class

''' <summary>The list used everywhere. Dragging several selected rows works, which a normal grid doesn't allow.</summary>
Public Class Grid
    Inherits DataGridView
    Private _start As Point, _armed As Boolean, _late As Boolean
    Public Event DragRows()
    ''' <summary>Shown in the middle while the list is empty.</summary>
    Public Property Hint As String = ""

    Public Sub New()
        DoubleBuffered = True
        Dock = DockStyle.Fill : [ReadOnly] = True : RowHeadersVisible = False : BorderStyle = BorderStyle.None : VirtualMode = True
        AllowUserToAddRows = False : AllowUserToDeleteRows = False : AllowUserToResizeRows = False : AllowUserToOrderColumns = False
        SelectionMode = DataGridViewSelectionMode.FullRowSelect : BackgroundColor = Theme.Card : GridColor = Theme.Mix(Theme.Card, Theme.Line, 0.45)
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal : EnableHeadersVisualStyles = False : ShowCellToolTips = True
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None : ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
        ColumnHeadersHeight = 32 : RowTemplate.Height = 30 : AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        Dim pad As New Padding(6, 0, 6, 0)
        ColumnHeadersDefaultCellStyle = New DataGridViewCellStyle With {.BackColor = Theme.Card, .ForeColor = Theme.Muted, .SelectionBackColor = Theme.Card, .SelectionForeColor = Theme.Muted, .Padding = pad, .Alignment = DataGridViewContentAlignment.MiddleLeft, .WrapMode = DataGridViewTriState.False}
        DefaultCellStyle = New DataGridViewCellStyle With {.BackColor = Theme.Card, .ForeColor = Theme.Ink, .SelectionBackColor = Theme.Selected, .SelectionForeColor = Theme.Ink, .Padding = pad}
        StandardTab = True
    End Sub
    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        ColumnHeadersHeight = Theme.Px(Me, 32) : RowTemplate.Height = Theme.Px(Me, 30)
        For i = 0 To RowCount - 1 : Rows(i).Height = RowTemplate.Height : Next
    End Sub

    Public Function Col(name As String, header As String, weight As Single, Optional right As Boolean = False, Optional minimum As Integer = 60) As DataGridViewTextBoxColumn
        Dim c As New DataGridViewTextBoxColumn With {.Name = name, .HeaderText = header, .FillWeight = weight, .MinimumWidth = minimum, .SortMode = DataGridViewColumnSortMode.Programmatic}
        If right Then c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight : c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight
        Columns.Add(c)
        Return c
    End Function

    Public ReadOnly Property Chosen As List(Of Integer)
        Get
            Return SelectedRows.Cast(Of DataGridViewRow)().Select(Function(r) r.Index).Order().ToList()
        End Get
    End Property

    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        Dim hit = HitTest(e.X, e.Y)
        If hit.Type = DataGridViewHitTestType.None Then ClearSelection()
        If hit.RowIndex >= 0 AndAlso e.Button = MouseButtons.Right AndAlso Not Rows(hit.RowIndex).Selected Then
            ClearSelection() : CurrentCell = Me(0, hit.RowIndex) : Rows(hit.RowIndex).Selected = True
        End If
        If hit.RowIndex >= 0 AndAlso e.Button = MouseButtons.Left AndAlso e.Clicks = 1 AndAlso ModifierKeys = Keys.None Then
            _start = e.Location : _armed = True
            If SelectedRows.Count > 1 AndAlso Rows(hit.RowIndex).Selected Then _late = True : Focus() : Return ' keep the selection until it is clear that this is no drag
        End If
        MyBase.OnMouseDown(e)
    End Sub
    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        If _armed AndAlso e.Button = MouseButtons.Left AndAlso (Math.Abs(e.X - _start.X) > SystemInformation.DragSize.Width OrElse Math.Abs(e.Y - _start.Y) > SystemInformation.DragSize.Height) Then
            _armed = False : _late = False
            RaiseEvent DragRows()
            Return
        End If
        If Not (_armed AndAlso e.Button = MouseButtons.Left) Then MyBase.OnMouseMove(e)
    End Sub
    Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
        If _late Then
            Dim hit = HitTest(e.X, e.Y)
            If hit.RowIndex >= 0 Then ClearSelection() : CurrentCell = Me(0, hit.RowIndex) : Rows(hit.RowIndex).Selected = True
        End If
        _armed = False : _late = False
        MyBase.OnMouseUp(e)
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        MyBase.OnPaint(e)
        If RowCount = 0 AndAlso Hint <> "" Then
            Dim top = ColumnHeadersHeight, w = Math.Min(Width - 20, Theme.Px(Me, 420))
            TextRenderer.DrawText(e.Graphics, Hint, Font, New Rectangle((Width - w) \ 2, top, w, Height - top), Theme.Muted, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix)
        End If
    End Sub
End Class

''' <summary>Flat menus in the program's colours.</summary>
Public Class MenuLook
    Inherits ToolStripProfessionalRenderer
    Public Sub New()
        MyBase.New(New Colours())
        RoundedEdges = False
    End Sub
    Protected Overrides Sub OnRenderItemText(e As ToolStripItemTextRenderEventArgs)
        e.TextColor = If(e.Item.Enabled, Theme.Ink, Theme.Mix(Theme.Muted, Theme.Card, 0.4))
        MyBase.OnRenderItemText(e)
    End Sub
    Private Class Colours
        Inherits ProfessionalColorTable
        Public Overrides ReadOnly Property ToolStripDropDownBackground As Color = Theme.Card
        Public Overrides ReadOnly Property ImageMarginGradientBegin As Color = Theme.Card
        Public Overrides ReadOnly Property ImageMarginGradientMiddle As Color = Theme.Card
        Public Overrides ReadOnly Property ImageMarginGradientEnd As Color = Theme.Card
        Public Overrides ReadOnly Property MenuBorder As Color = Theme.Line
        Public Overrides ReadOnly Property MenuItemBorder As Color = Theme.Hover
        Public Overrides ReadOnly Property MenuItemSelected As Color = Theme.Hover
        Public Overrides ReadOnly Property SeparatorDark As Color = Theme.Line
        Public Overrides ReadOnly Property SeparatorLight As Color = Theme.Card
    End Class

    Public Shared Function Make(ParamArray items As (Text As String, Run As Action)()) As ContextMenuStrip
        Dim m As New ContextMenuStrip With {.Renderer = New MenuLook(), .ShowImageMargin = False, .Font = New Font("Segoe UI", 9.75F)}
        For Each i In items
            If i.Text = "-" Then
                m.Items.Add(New ToolStripSeparator())
            Else
                Dim run = i.Run, item As New ToolStripMenuItem(i.Text.Replace("&", "&&")) With {.Enabled = run IsNot Nothing, .Padding = New Padding(4, 3, 4, 3)}
                AddHandler item.Click, Sub() run?.Invoke()
                m.Items.Add(item)
            End If
        Next
        Return m
    End Function
End Class
