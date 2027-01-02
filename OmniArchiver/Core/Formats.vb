Imports System.IO

''' <summary>A format the user can choose for a new archive.</summary>
Public Class PackFormat
    Public Property Id As String
    Public Property Ext As String
    Public Property Name As String
    Public Property About As String
    Public Property Password As Boolean
    Public Property HideNames As Boolean
    Public Property Volumes As Boolean
    Public Property Levels As Boolean = True
    ''' <summary>Nothing = the usual five.</summary>
    Public Property LevelNames As String()
    Public Property StartLevel As Integer = 4
    ''' <summary>A password always hides the names too.</summary>
    Public Property AlwaysHides As Boolean
End Class

Public Module Formats
    ''' <summary>Only when a WinRAR is installed; its Rar.exe makes the RAR files.</summary>

    Public Function Creatable() As List(Of PackFormat)
        Dim l As New List(Of PackFormat) From {
            New PackFormat With {.Id = "zip", .Ext = ".zip", .Name = "ZIP", .About = T("Ανοίγει παντού, χωρίς πρόγραμμα", "Opens everywhere, no program needed"), .Password = True, .Volumes = True},
            New PackFormat With {.Id = "7z", .Ext = ".7z", .Name = "7z", .About = T("Το πιο μικρό αρχείο", "The smallest file"), .Password = True, .HideNames = True, .Volumes = True},
            New PackFormat With {.Id = "sfx", .Ext = ".exe", .Name = "EXE", .About = T("Ανοίγει μόνο του στα Windows με διπλό κλικ", "Opens by itself on Windows with a double click"), .Password = True, .HideNames = True},
            New PackFormat With {.Id = "tar.gz", .Ext = ".tar.gz", .Name = "TAR.GZ", .About = T("Για Linux και servers", "For Linux and servers")},
            New PackFormat With {.Id = "tar.xz", .Ext = ".tar.xz", .Name = "TAR.XZ", .About = T("Για Linux, πιο μικρό και πιο αργό", "For Linux, smaller and slower")},
            New PackFormat With {.Id = "tar.zst", .Ext = ".tar.zst", .Name = "TAR.ZST", .About = T("Για Linux, πολύ γρήγορο", "For Linux, very fast")},
            New PackFormat With {.Id = "tar.bz2", .Ext = ".tar.bz2", .Name = "TAR.BZ2", .About = T("Για παλιότερα Linux", "For older Linux systems")},
            New PackFormat With {.Id = "tar.br", .Ext = ".tar.br", .Name = "TAR.BR", .About = T("Συμπίεση Brotli", "Brotli compression")},
            New PackFormat With {.Id = "tar", .Ext = ".tar", .Name = "TAR", .About = T("Όλα σε ένα αρχείο, χωρίς συμπίεση", "Everything in one file, no compression"), .Levels = False},
            New PackFormat With {.Id = "wim", .Ext = ".wim", .Name = "WIM", .About = T("Εικόνα των Windows, χωρίς συμπίεση", "Windows image, no compression"), .Levels = False}}
        If Toolbox.Has("omni") Then l.Insert(3, New PackFormat With {.Id = "omni", .Ext = Omni.Ending, .Name = "OMNI", .About = T("Δοκιμαστικό. Η μηχανή του OmniArchiver", "Experimental. OmniArchiver's own engine"), .Password = True, .HideNames = True, .AlwaysHides = True, .LevelNames = Omni.LevelNames(), .StartLevel = 1})
        If RarTool.Ready() Then l.Insert(3, New PackFormat With {.Id = "rar", .Ext = ".rar", .Name = "RAR", .About = T("Με το δικό σου Rar.exe", "With your own Rar.exe"), .Password = True, .HideNames = True, .Volumes = True})
        If RarTool.CanMakeExe() Then l.Add(New PackFormat With {.Id = "rarsfx", .Ext = ".exe", .Name = T("EXE με RAR", "EXE with RAR"), .About = T("Ανοίγει μόνο του, με όλες τις επιλογές του WinRAR", "Opens by itself, with all the options of WinRAR"), .Password = True, .HideNames = True, .Volumes = True})
        If Toolbox.Has("zpaq") Then l.Add(New PackFormat With {.Id = "zpaq", .Ext = ".zpaq", .Name = "ZPAQ", .About = T("Πολύ μικρό και πολύ αργό, για αντίγραφα ασφαλείας", "Very small and very slow, for backups"), .Password = True})
        If Toolbox.Has("arc") Then l.Add(New PackFormat With {.Id = "arc", .Ext = ".arc", .Name = "ARC", .About = T("FreeArc: μικρό και γρήγορο", "FreeArc: small and fast"), .Password = True, .HideNames = True})
        If Toolbox.Has("pea") Then l.Add(New PackFormat With {.Id = "pea", .Ext = ".pea", .Name = "PEA", .About = T("Του PeaZip, με τριπλή κρυπτογράφηση", "From PeaZip, with triple encryption"), .Password = True})
        If Toolbox.Has("lpaq8") Then l.Add(New PackFormat With {.Id = "lpaq8", .Ext = ".tar.lpaq8", .Name = "LPAQ8", .About = T("Πολύ αργό, θέλει και πολλή μνήμη", "Very slow, needs a lot of memory too")})
        If Toolbox.Has("paq8o") Then l.Add(New PackFormat With {.Id = "paq8o", .Ext = ".tar.paq8o", .Name = "PAQ8O", .About = T("Το πιο μικρό, αλλά ώρες για λίγα MB", "The smallest of all, but hours for a few MB")})
        Return l
    End Function

    Public Function ById(id As String) As PackFormat
        Dim all = Creatable()
        Return If(all.FirstOrDefault(Function(f) f.Id = id), all(0))
    End Function

    ''' <summary>Packed files around one tar file: they are unpacked to the tar first.</summary>
    Private ReadOnly TarEnds As String() = {".tar.gz", ".tgz", ".tpz", ".tar.bz2", ".tbz2", ".tbz", ".tb2", ".tar.xz", ".txz", ".tar.zst", ".tzst", ".tar.lzma", ".tlz", ".tar.z", ".taz", ".tar.lz", ".tar.lpaq8", ".tar.paq8o", ".tar.br", ".tbr", ".cpgz"}

    Private ReadOnly Archives As New HashSet(Of String)((
        ".omni .ace .arc .wrc .zpaq .pea .paq8o .lpaq8 .paq8f .paq8jd .paq8l .lpaq1 .lpaq5 .zip .7z .rar .zipx .cbz .cbr .cb7 .cbt .tar .gz .tgz .tpz .bz2 .bz .tbz .tbz2 .tb2 .xz .txz .zst .tzst .lzma .tlz .lz .z .taz .br .tbr " &
        ".arj .cab .cpio .cpgz .lzh .lha .wim .swm .esd .iso .udf .img .ima .dmg .hfs .hfsx .vhd .vhdx .vmdk .vdi .qcow .qcow2 .squashfs .cramfs .ext4 .fat .ntfs .apfs " &
        ".deb .rpm .xar .pkg .xip .ar .msi .msp .chm .jar .war .ear .apk .xapk .apks .aab .ipa .appx .msix .appxbundle .msixbundle .nupkg .vsix .whl .crx .xpi .appimage .snap .pk3 .pk4 .001 .z01 .r00").Split(" "c), StringComparer.OrdinalIgnoreCase)

    ''' <summary>Offered to Windows as "opens with this program". Not the ones that are something else to Windows (.iso, .msi, .apk…).</summary>
    Public ReadOnly Associated As String() = {".zip", ".7z", ".omni", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".tbz2", ".xz", ".txz", ".zst", ".tzst", ".br", ".lzma", ".lz", ".z", ".arj", ".cab", ".cpio", ".lzh", ".lha", ".wim", ".zipx", ".001", ".deb", ".rpm", ".ace", ".arc", ".zpaq", ".pea", ".lpaq8", ".paq8o"}

    Public Function IsArchive(file As String) As Boolean
        Dim name = Path.GetFileName(file)
        If name.EndsWith(".wim", StringComparison.OrdinalIgnoreCase) Then Return True
        Return Archives.Contains(Path.GetExtension(name)) OrElse Text.RegularExpressions.Regex.IsMatch(name, "\.(z|r|c|7z\.|zip\.|rar\.)\d{2,3}$", Text.RegularExpressions.RegexOptions.IgnoreCase)
    End Function

    Public Function IsPackedTar(file As String) As Boolean
        Return TarEnds.Any(Function(e) file.EndsWith(e, StringComparison.OrdinalIgnoreCase))
    End Function

    Public Function IsBrotli(file As String) As Boolean
        Return file.EndsWith(".br", StringComparison.OrdinalIgnoreCase) OrElse file.EndsWith(".tbr", StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>"holidays.tar.gz" → "holidays", "film.part1.rar" → "film", "disk.7z.001" → "disk".</summary>
    Public Function BaseName(file As String) As String
        Dim name = Path.GetFileName(file)
        name = Text.RegularExpressions.Regex.Replace(name, "\.(\d{3})$", "")
        name = Text.RegularExpressions.Regex.Replace(name, "\.\d{6}(\.pea)$", "$1", Text.RegularExpressions.RegexOptions.IgnoreCase)
        For Each e In TarEnds
            If name.Length > e.Length AndAlso name.EndsWith(e, StringComparison.OrdinalIgnoreCase) Then Return name.Substring(0, name.Length - e.Length)
        Next
        Dim cut = Path.GetFileNameWithoutExtension(name)
        cut = Text.RegularExpressions.Regex.Replace(cut, "\.part\d+$", "", Text.RegularExpressions.RegexOptions.IgnoreCase)
        Return If(cut = "", name, cut)
    End Function

    ''' <summary>For a later piece of a split archive, the piece to open.</summary>
    Public Function FirstVolume(file As String) As String
        Dim rx = Text.RegularExpressions.RegexOptions.IgnoreCase, found = file
        Dim m = Text.RegularExpressions.Regex.Match(file, "^(.*\.part)(\d+)(\.rar)$", rx)
        If m.Success Then found = m.Groups(1).Value & "1".PadLeft(m.Groups(2).Length, "0"c) & m.Groups(3).Value
        m = Text.RegularExpressions.Regex.Match(file, "^(.*\.)(\d{3})$", rx)
        If m.Success Then found = m.Groups(1).Value & "001"
        m = Text.RegularExpressions.Regex.Match(file, "^(.*)\.r\d{2,3}$", rx)
        If m.Success Then found = m.Groups(1).Value & ".rar"
        m = Text.RegularExpressions.Regex.Match(file, "^(.*)\.z\d{2,3}$", rx)
        If m.Success Then found = m.Groups(1).Value & ".zip"
        m = Text.RegularExpressions.Regex.Match(file, "^(.*)\.c\d{2,3}$", rx)
        If m.Success Then found = m.Groups(1).Value & ".ace"
        m = Text.RegularExpressions.Regex.Match(file, "^(.*\.)\d{6}(\.pea)$", rx)
        If m.Success Then found = m.Groups(1).Value & "000001" & m.Groups(2).Value
        Return If(IO.File.Exists(found), found, file)
    End Function

    ''' <summary>A path that does not exist yet: "name (2).zip".</summary>
    Public Function Free(folder As String, name As String, ext As String) As String
        Dim p = Path.Combine(folder, name & ext), n = 2
        While IO.File.Exists(p) OrElse Directory.Exists(p)
            p = Path.Combine(folder, name & " (" & n & ")" & ext) : n += 1
        End While
        Return p
    End Function
End Module
