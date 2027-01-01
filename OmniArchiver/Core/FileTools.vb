Imports System.IO
Imports System.IO.Hashing
Imports System.Security.Cryptography

''' <summary>The small tools: checksums, split and join, duplicates, wiping, passwords.</summary>
Public Module FileTools
    ''' <summary>All checksums in one pass over the file.</summary>
    Public Function Hashes(w As Work, file As String) As List(Of (Name As String, Value As String))
        w.FileName = Path.GetFileName(file)
        Dim crc As New Crc32(), result As New List(Of (Name As String, Value As String))
        Dim names = {HashAlgorithmName.MD5, HashAlgorithmName.SHA1, HashAlgorithmName.SHA256, HashAlgorithmName.SHA512}
        Dim all = names.Select(Function(n) IncrementalHash.CreateHash(n)).ToArray()
        Try
            Using s As New FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite Or FileShare.Delete, 1, FileOptions.SequentialScan)
                Dim buf((1 << 20) - 1) As Byte, done = 0L, total = Math.Max(1, s.Length)
                Do
                    w.Breathe()
                    Dim n = s.Read(buf, 0, buf.Length)
                    If n = 0 Then Exit Do
                    crc.Append(If(n = buf.Length, buf, buf.Take(n).ToArray()))
                    Threading.Tasks.Parallel.ForEach(all, Sub(h) h.AppendData(buf, 0, n))
                    done += n
                    w.Report(done * 100.0 / total)
                Loop
            End Using
            result.Add(("CRC32", crc.GetCurrentHashAsUInt32().ToString("X8")))
            For i = 0 To names.Length - 1 : result.Add((names(i).Name, System.Convert.ToHexString(all(i).GetHashAndReset()).ToLowerInvariant())) : Next
        Finally
            For Each h In all : h.Dispose() : Next
        End Try
        Return result
    End Function

    ''' <summary>name.ext → name.ext.001, .002 … Any program (or copy /b) can join them again.</summary>
    Public Function Split(w As Work, file As String, piece As Long, folder As String) As Integer
        Dim size = New FileInfo(file).Length
        If piece < 1024 Then Throw New UserException(T("Το κομμάτι είναι πολύ μικρό.", "The pieces are too small."))
        If size <= piece Then Throw New UserException(T("Το αρχείο χωράει ήδη σε ένα κομμάτι.", "The file already fits in one piece."))
        Dim count = CInt((size + piece - 1) \ piece), made As New List(Of String)
        If count > 999 Then Throw New UserException(T("Θα έβγαιναν πάνω από 999 κομμάτια. Βάλε μεγαλύτερο μέγεθος.", "This would make more than 999 pieces. Choose a bigger size."))
        Archive.NeedSpace(folder, size)
        If Enumerable.Range(1, count).Any(Function(i) IO.File.Exists(Path.Combine(folder, Path.GetFileName(file) & "." & i.ToString("000")))) Then Throw New UserException(T("Υπάρχουν ήδη κομμάτια αυτού του αρχείου εκεί.", "There are already pieces of this file there."))
        w.Stage = T("Κόψιμο", "Splitting")
        Try
            Using src = IO.File.OpenRead(file)
                Dim buf(262143) As Byte, done = 0L
                For i = 1 To count
                    Dim target = Path.Combine(folder, Path.GetFileName(file) & "." & i.ToString("000")), left = Math.Min(piece, size - done)
                    made.Add(target) : w.FileName = Path.GetFileName(target)
                    Using dst = IO.File.Create(target)
                        While left > 0
                            w.Breathe()
                            Dim n = src.Read(buf, 0, CInt(Math.Min(buf.Length, left)))
                            If n = 0 Then Throw New EndOfStreamException()
                            dst.Write(buf, 0, n)
                            left -= n : done += n
                            w.Report(done * 100.0 / size)
                        End While
                    End Using
                Next
            End Using
        Catch ex As Exception
            For Each m In made : Temp.Remove(m) : Next
            Throw
        End Try
        Return count
    End Function

    ''' <summary>Joins name.ext.001, .002 … and returns the whole file.</summary>
    Public Function Join(w As Work, anyPiece As String, folder As String) As String
        Dim ext = Path.GetExtension(anyPiece)
        If ext.Length <> 4 OrElse Not ext.Skip(1).All(Function(c) Char.IsAsciiDigit(c)) Then Throw New UserException(T("Διάλεξε ένα κομμάτι που τελειώνει σε .001, .002…", "Choose a piece that ends in .001, .002…"))
        Dim stem = anyPiece.Substring(0, anyPiece.Length - 4), parts As New List(Of String)
        While IO.File.Exists(stem & "." & (parts.Count + 1).ToString("000")) : parts.Add(stem & "." & (parts.Count + 1).ToString("000")) : End While
        If parts.Count = 0 Then Throw New UserException(T("Λείπει το πρώτο κομμάτι (.001).", "The first piece (.001) is missing."))
        ' a hole in the numbers means that a piece is missing
        Dim there = Directory.GetFiles(Path.GetDirectoryName(stem)).Where(Function(f) f.Length = stem.Length + 4 AndAlso f.StartsWith(stem & ".", StringComparison.OrdinalIgnoreCase) AndAlso f.Substring(stem.Length + 1).All(Function(c) Char.IsAsciiDigit(c))).Count()
        If there > parts.Count Then Throw New UserException(T("Λείπει το κομμάτι ", "This piece is missing: ") & "." & (parts.Count + 1).ToString("000"))
        Dim total = parts.Sum(Function(p) New FileInfo(p).Length), name = Path.GetFileName(stem), done = 0L
        Archive.NeedSpace(folder, total)
        Dim target = Formats.Free(folder, Path.GetFileNameWithoutExtension(name), Path.GetExtension(name))
        w.Stage = T("Ένωση", "Joining")
        Try
            Using dst = IO.File.Create(target)
                Dim buf(262143) As Byte
                For Each p In parts
                    w.FileName = Path.GetFileName(p)
                    Using src = IO.File.OpenRead(p)
                        Do
                            w.Breathe()
                            Dim n = src.Read(buf, 0, buf.Length)
                            If n = 0 Then Exit Do
                            dst.Write(buf, 0, n) : done += n
                            w.Report(done * 100.0 / Math.Max(1, total))
                        Loop
                    End Using
                Next
            End Using
        Catch ex As Exception
            Temp.Remove(target)
            Throw
        End Try
        Return target
    End Function

    ''' <summary>Groups of files with exactly the same contents, the ones that waste most room first.</summary>
    Public Function Duplicates(w As Work, folder As String) As List(Of List(Of FileInfo))
        w.Stage = T("Ψάχνω", "Searching") : w.Report(-1)
        Dim bySize As New Dictionary(Of Long, List(Of FileInfo))
        For Each f In New DirectoryInfo(folder).EnumerateFiles("*", New EnumerationOptions With {.RecurseSubdirectories = True, .IgnoreInaccessible = True, .AttributesToSkip = FileAttributes.ReparsePoint Or FileAttributes.System})
            w.Breathe()
            If f.Length = 0 Then Continue For
            Dim l As List(Of FileInfo) = Nothing
            If Not bySize.TryGetValue(f.Length, l) Then l = New List(Of FileInfo) : bySize(f.Length) = l
            l.Add(f)
        Next
        Dim todo = bySize.Values.Where(Function(l) l.Count > 1).ToList(), total = todo.Sum(Function(l) l.Sum(Function(f) f.Length)), done = 0L, result As New List(Of List(Of FileInfo))
        w.Stage = T("Σύγκριση", "Comparing")
        For Each group In todo
            Dim byHash As New Dictionary(Of String, List(Of FileInfo))
            For Each f In group
                w.Breathe()
                w.FileName = f.Name
                Dim h As String
                Try
                    Using s = f.OpenRead(), sha = SHA256.Create()
                        Dim buf(262143) As Byte
                        Do
                            w.Breathe()
                            Dim n = s.Read(buf, 0, buf.Length)
                            If n = 0 Then Exit Do
                            sha.TransformBlock(buf, 0, n, Nothing, 0) : done += n
                            w.Report(done * 100.0 / total)
                        Loop
                        sha.TransformFinalBlock(buf, 0, 0)
                        h = System.Convert.ToHexString(sha.Hash)
                    End Using
                Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                    Continue For
                End Try
                Dim l As List(Of FileInfo) = Nothing
                If Not byHash.TryGetValue(h, l) Then l = New List(Of FileInfo) : byHash(h) = l
                l.Add(f)
            Next
            result.AddRange(byHash.Values.Where(Function(l) l.Count > 1))
        Next
        For Each g In result : g.Sort(Function(a, b) a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc)) : Next
        Return result.OrderByDescending(Function(g) g(0).Length * (g.Count - 1)).ToList()
    End Function

    ''' <summary>Overwrites with random data, renames and deletes. No way back.</summary>
    Public Sub Wipe(w As Work, paths As IReadOnlyList(Of String))
        w.Stage = T("Οριστική διαγραφή", "Deleting for good")
        Dim opts As New EnumerationOptions With {.RecurseSubdirectories = True, .AttributesToSkip = FileAttributes.ReparsePoint}
        Dim files As New List(Of String)
        For Each p In paths
            If Directory.Exists(p) Then files.AddRange(Directory.GetFiles(p, "*", opts)) Else files.Add(p)
        Next
        Dim total = Math.Max(1, files.Sum(Function(f) New FileInfo(f).Length)), done = 0L, buf(262143) As Byte
        For Each f In files
            w.FileName = Path.GetFileName(f)
            IO.File.SetAttributes(f, FileAttributes.Normal)
            Using s As New FileStream(f, FileMode.Open, FileAccess.Write, FileShare.None, 1, FileOptions.WriteThrough)
                Dim left = s.Length
                While left > 0
                    w.Breathe()
                    RandomNumberGenerator.Fill(buf)
                    Dim n = CInt(Math.Min(buf.Length, left))
                    s.Write(buf, 0, n) : left -= n : done += n
                    w.Report(done * 100.0 / total)
                End While
                s.Flush(True)
                s.SetLength(0)
            End Using
            Dim blank = Path.Combine(Path.GetDirectoryName(f), Guid.NewGuid().ToString("N"))
            IO.File.Move(f, blank)
            IO.File.Delete(blank)
        Next
        For Each p In paths
            If Directory.Exists(p) Then Directory.Delete(p, True)
        Next
    End Sub

    ''' <summary>Without the letters that look alike (l, I, 1, O, 0) and without quotes.</summary>
    Public Function NewPassword(length As Integer, Optional symbols As Boolean = True) As String
        Const Letters = "abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ", Digits = "23456789", Signs = "!#%+-=?@_"
        Dim all = Letters & Digits & If(symbols, Signs, ""), s As Char()
        Do
            s = Enumerable.Range(0, length).Select(Function(i) all(RandomNumberGenerator.GetInt32(all.Length))).ToArray()
        Loop Until s.Any(Function(c) Digits.Contains(c)) AndAlso (Not symbols OrElse s.Any(Function(c) Signs.Contains(c)))
        Return New String(s)
    End Function

    ''' <summary>A file as second key, the way PeaZip does it: Base64 of its SHA-256 in front of the password.</summary>
    Public Function WithKeyFile(password As String, keyFile As String) As String
        If keyFile = "" Then Return password
        Using s = IO.File.OpenRead(keyFile) : Return System.Convert.ToBase64String(SHA256.HashData(s)) & password : End Using
    End Function
End Module
