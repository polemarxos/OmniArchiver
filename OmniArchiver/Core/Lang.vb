Imports System.Globalization

Public Module Lang
    Public Property Greek As Boolean = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName = "el"

    ''' <summary>The Greek or the English text.</summary>
    Public Function T(el As String, en As String) As String
        Return If(Greek, el, en)
    End Function
End Module

Public Module Fmt
    Public Function Size(bytes As Long) As String
        If bytes < 0 Then Return ""
        If bytes < 1024 Then Return bytes & " B"
        Dim v = CDbl(bytes), units = {"KB", "MB", "GB", "TB", "PB"}, i = -1
        Do
            v /= 1024 : i += 1
        Loop While v >= 1023.5 AndAlso i < units.Length - 1
        Return v.ToString(If(v < 10, "0.##", If(v < 100, "0.#", "0")), Culture) & " " & units(i)
    End Function

    Public Function Culture() As CultureInfo
        Return CultureInfo.GetCultureInfo(If(Lang.Greek, "el-GR", "en-GB"))
    End Function

    Public Function Count(n As Long, elOne As String, elMany As String, enOne As String, enMany As String) As String
        Return n.ToString("N0", Culture) & " " & If(n = 1, T(elOne, enOne), T(elMany, enMany))
    End Function

    Public Function Files(n As Long) As String
        Return Count(n, "αρχείο", "αρχεία", "file", "files")
    End Function

    ''' <summary>A running clock: 0:07, 12:30, 1:05:00.</summary>
    Public Function Clock(t As TimeSpan) As String
        Return If(t.TotalHours >= 1, CInt(Math.Floor(t.TotalHours)) & ":" & t.Minutes.ToString("00"), t.Minutes.ToString()) & ":" & t.Seconds.ToString("00")
    End Function
    Public Function Time(seconds As Double) As String
        If seconds < 1 Then Return T("λιγότερο από 1 δευτ.", "less than 1 s")
        If seconds < 90 Then Return Math.Ceiling(seconds).ToString("0") & T(" δευτ.", " s")
        If seconds < 5400 Then Return Math.Round(seconds / 60).ToString("0") & T(" λεπτά", " min")
        Return (seconds / 3600).ToString("0.#", Culture) & T(" ώρες", " h")
    End Function
End Module
