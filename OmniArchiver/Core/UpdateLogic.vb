Public Module UpdateLogic
    Public Function ParseVersion(tag As String) As Version
        Dim v As Version = Nothing
        Return If(Version.TryParse(If(tag, "").Trim().TrimStart("v"c, "V"c), v), v, New Version(0, 0))
    End Function
    Public Function IsNewer(a As Version, b As Version) As Boolean
        Return New Version(a.Major, a.Minor, Math.Max(0, a.Build)) > New Version(b.Major, b.Minor, Math.Max(0, b.Build))
    End Function
    ''' <summary>The release with the highest version. Betas count only for a beta copy. Undefined when there is none.</summary>
    Public Function Newest(releases As Text.Json.JsonElement, beta As Boolean) As Text.Json.JsonElement
        Dim best As Text.Json.JsonElement = Nothing, top As New Version(0, 0)
        For Each r In releases.EnumerateArray()
            If r.GetProperty("draft").GetBoolean() OrElse (r.GetProperty("prerelease").GetBoolean() AndAlso Not beta) Then Continue For
            Dim v = ParseVersion(r.GetProperty("tag_name").GetString())
            If v > top Then best = r : top = v
        Next
        Return best
    End Function
    Public Function HashFromSums(sums As String, file As String) As String
        For Each l In sums.Split(ControlChars.Lf)
            Dim p = l.Trim().Split({" "c, "*"c}, 2, StringSplitOptions.RemoveEmptyEntries)
            If p.Length = 2 AndAlso p(1).Trim(" "c, "*"c) = file Then Return p(0).ToLowerInvariant()
        Next
        Return ""
    End Function
End Module
