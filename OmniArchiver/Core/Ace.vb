' Reading of ACE archives (1.0 and 2.0), written after acefile by Daniel Roethlisberger:
'   Copyright (c) 2017-2026, Daniel Roethlisberger and contributors. All rights reserved.
'   Licensed under the 2-clause BSD license (see installer/THIRD-PARTY.txt).
' It runs inside this program on purpose: the old UNACEV2.DLL that others use can be tricked into writing anywhere.
Imports System.IO
Imports System.Text

Public Class AceException
    Inherits Exception
    Public Sub New(message As String)
        MyBase.New(message)
    End Sub
End Class

''' <summary>32-bit little-endian words, highest bit first. After the end up to 31 zero bits may be looked at, not read.</summary>
Friend Class AceBits
    Private ReadOnly _s As Stream, _buf(65535) As Byte
    Private _n As Integer, _i As Integer, _acc As ULong, _bits As Integer, _pad As Integer
    Public Sub New(s As Stream)
        _s = s
    End Sub
    Private Function Word() As Boolean
        If _i >= _n Then
            _n = 0 : _i = 0
            While _n < _buf.Length
                Dim r = _s.Read(_buf, _n, _buf.Length - _n)
                If r = 0 Then Exit While
                _n += r
            End While
            If _n = 0 Then Return False
            If _n Mod 4 <> 0 Then Throw New AceException("odd size")
        End If
        _acc = (_acc << 32) Or BitConverter.ToUInt32(_buf, _i)
        _i += 4 : _bits += 32
        Return True
    End Function
    Public Function Peek(n As Integer) As Integer
        If n = 0 Then Return 0
        If _bits < n AndAlso Not Word() Then
            If _pad > 0 Then Throw New AceException("end of data")
            _acc <<= 32 : _bits += 32 : _pad = 32
        End If
        Return CInt((_acc >> (_bits - n)) And ((1UL << n) - 1UL))
    End Function
    Public Sub Skip(n As Integer)
        If _bits < n Then Peek(n)
        _bits -= n
        If _pad > 0 AndAlso _bits < 32 Then Throw New AceException("end of data")
    End Sub
    Public Function Read(n As Integer) As Integer
        Dim v = Peek(n)
        Skip(n)
        Return v
    End Function
    Public Function Golomb(r As Integer, signed As Boolean) As Integer
        Dim v = Read(r)
        While Read(1) = 1
            If v > &H3FFFFFFF Then Throw New AceException("number too big")
            v += 1 << r
        End While
        If Not signed Then Return v
        Return If((v And 1) = 1, -(v >> 1) - 1, v >> 1)
    End Function
    Public Function KnownWidth(n As Integer) As Integer
        If n < 2 Then Return n
        Return Read(n - 1) + (1 << (n - 1))
    End Function
End Class

Friend Class AceTree
    Private ReadOnly _codes As UShort(), _widths As Integer(), _max As Integer, _used As Integer

    Private Sub New(widths As Integer(), maxWidth As Integer)
        Dim n = widths.Length, keys = DirectCast(widths.Clone(), Integer()), syms = Enumerable.Range(0, n).ToArray()
        Sort(keys, syms, 0, n - 1)
        Dim used = 0
        While used < n AndAlso keys(used) <> 0 : used += 1 : End While
        If used < 2 Then
            widths(syms(0)) = 1
            If used = 0 Then used = 1
        End If
        ReDim _codes((1 << maxWidth) - 1)
        For i = used - 1 To 0 Step -1
            If keys(i) > maxWidth Then Throw New AceException("bad code table")
            Dim repeat = 1 << (maxWidth - keys(i))
            If _used + repeat > _codes.Length Then Throw New AceException("bad code table")
            Array.Fill(_codes, CUShort(syms(i)), _used, repeat)
            _used += repeat
        Next
        _widths = widths : _max = maxWidth
    End Sub

    ''' <summary>The order of equal widths matters, so this is the original's own quicksort, step by step.</summary>
    Private Shared Sub Sort(k As Integer(), v As Integer(), left As Integer, right As Integer)
        Dim a = left, b = right, m = k(right)
        Do
            While k(a) > m : a += 1 : End While
            While k(b) < m : b -= 1 : End While
            If a <= b Then Swap(k, v, a, b) : a += 1 : b -= 1
        Loop Until a >= b
        If left < b Then
            If left < b - 1 Then
                Sort(k, v, left, b)
            ElseIf k(left) < k(b) Then
                Swap(k, v, left, b)
            End If
        End If
        If right > a Then
            If a < right - 1 Then
                Sort(k, v, a, right)
            ElseIf k(a) < k(right) Then
                Swap(k, v, a, right)
            End If
        End If
    End Sub
    Private Shared Sub Swap(k As Integer(), v As Integer(), a As Integer, b As Integer)
        Dim t1 = k(a) : k(a) = k(b) : k(b) = t1
        t1 = v(a) : v(a) = v(b) : v(b) = t1
    End Sub

    Public Function Read(bs As AceBits) As Integer
        Dim c = bs.Peek(_max)
        If c >= _used Then Throw New AceException("bad code")
        Dim s = _codes(c)
        bs.Skip(_widths(s))
        Return s
    End Function

    Public Shared Function Load(bs As AceBits, maxWidth As Integer, codes As Integer) As AceTree
        Dim n = Math.Min(bs.Read(9) + 1, codes + 1), lower = bs.Read(4), upper = bs.Read(4)
        Dim ww(upper) As Integer
        For i = 0 To upper : ww(i) = bs.Read(3) : Next
        Dim wt As New AceTree(ww, 7), w(n - 1) As Integer, at = 0
        While at < n
            Dim s = wt.Read(bs)
            If s < upper Then w(at) = s : at += 1 Else at = Math.Min(n, at + bs.Read(4) + 4)
        End While
        If upper > 0 Then
            For i = 1 To n - 1 : w(i) = (w(i) + w(i - 1)) Mod upper : Next
        End If
        For i = 0 To n - 1
            If w(i) > 0 Then w(i) += lower
        Next
        Return New AceTree(w, maxWidth)
    End Function
End Class

''' <summary>A piece of unpacked data on its way to the file.</summary>
Friend Class AceOut
    Public Data(1 << 17) As Byte
    Public Count As Integer
    Public Sub Add(b As Integer)
        If Count = Data.Length Then ReDim Preserve Data(Data.Length * 2 - 1)
        Data(Count) = CByte(b) : Count += 1
    End Sub
End Class

''' <summary>The unpacker. One for the whole archive, because solid archives go on from file to file.</summary>
Friend Class AceEngine
    Private Structure Mode
        Public Id As Integer, Dist As Integer, Len As Integer, Exe As Integer
    End Structure
    Private Const WinSize As Integer = 1 << 23, Soft As Integer = 1 << 20
    Private ReadOnly _win(WinSize - 1) As Byte
    Private _total As Long

    Private Shared Function ReadMode(bs As AceBits) As Mode
        Dim m As New Mode With {.Id = bs.Read(8)}
        If m.Id = 1 Then m.Dist = bs.Read(8) : m.Len = bs.Read(17)
        If m.Id = 2 Then m.Exe = bs.Read(8)
        Return m
    End Function

    Private Sub Learn(d As Byte(), from As Integer, count As Integer)
        For i = from To from + count - 1
            _win(CInt(_total And (WinSize - 1))) = d(i) : _total += 1
        Next
    End Sub

    ' ------------------------------------------------ LZ77
    Private _main As AceTree, _lens As AceTree, _left As Integer
    Private ReadOnly _hist(3) As Integer

    ''' <summary>Reads until "want" bytes are there, a mode change comes, or (for long runs) "pause" bytes are there.</summary>
    Private Function Lz(bs As AceBits, want As Long, pause As Integer, o As AceOut, ByRef changed As Boolean) As Mode
        Dim have = 0L
        changed = False
        While have < want AndAlso have < pause
            If _left = 0 Then
                _main = AceTree.Load(bs, 11, 284) : _lens = AceTree.Load(bs, 11, 255) : _left = bs.Read(15)
                If _left = 0 Then Throw New AceException("empty block")
            End If
            _left -= 1
            Dim s = _main.Read(bs)
            If s < 256 Then
                _win(CInt(_total And (WinSize - 1))) = CByte(s) : _total += 1
                o.Add(s) : have += 1
            ElseIf s < 283 Then
                Dim len, dist As Integer
                If s < 260 Then
                    len = _lens.Read(bs)
                    Dim off = s And 3, k = 3 - off
                    dist = _hist(k)
                    For i = k To 2 : _hist(i) = _hist(i + 1) : Next
                    _hist(3) = dist
                    len += If(off > 1, 3, 2)
                Else
                    dist = bs.KnownWidth(s - 260)
                    len = _lens.Read(bs)
                    _hist(0) = _hist(1) : _hist(1) = _hist(2) : _hist(2) = _hist(3) : _hist(3) = dist
                    len += If(dist <= 255, 2, If(dist <= 8191, 3, 4))
                End If
                dist += 1
                If have + len > want OrElse dist > _total Then Throw New AceException("bad copy")
                For i = 1 To len
                    Dim b = _win(CInt((_total - dist) And (WinSize - 1)))
                    _win(CInt(_total And (WinSize - 1))) = b : _total += 1
                    o.Add(b)
                Next
                have += len
            ElseIf s = 283 Then
                changed = True
                Return ReadMode(bs)
            Else
                Throw New AceException("bad symbol")
            End If
        End While
        Return Nothing
    End Function

    ' ------------------------------------------------ sound
    Private Class Channel
        Public Base As Integer
        Public PredCnt(1), LastCnt(1), DifCnt(3), Coeff(3), Dif(8), Bytes, LastSample, LastDelta, ModelCnt, ModelUse, State, Code As Integer
    End Class
    Private _snd As Channel(), _sndTrees As AceTree(), _sndLeft As Integer, _sndMode As Integer
    Private Shared ReadOnly Uses As Integer()() = {New Integer() {0, 0, 0, 0}, New Integer() {0, 1, 0, 1}, New Integer() {0, 1, 0, 2}, New Integer() {1, 0, 2, 0}}

    Private Shared Function Width(v As Integer) As Integer
        Return 32 - Numerics.BitOperations.LeadingZeroCount(CUInt(v))
    End Function
    Private Shared Function S8(v As Integer) As Integer
        v = v And 255
        Return If(v > 127, v - 256, v)
    End Function
    Private Shared Function Quant(v As Integer) As Integer
        v = v And 255
        Return Width(If(v > 128, 256 - v, v))
    End Function

    Private Sub StartSound(id As Integer)
        _sndMode = id - 3
        Dim n = {1, 2, 3, 3}(_sndMode)
        ReDim _snd(n - 1), _sndTrees(3 * n - 1)
        For i = 0 To n - 1 : _snd(i) = New Channel With {.Base = 3 * i} : Next
        _sndLeft = 0
    End Sub
    Private Shared Function Predict(c As Channel) As Integer
        Return ((8 * c.LastSample + c.Coeff(0) * c.DifCnt(0) + c.Coeff(1) * c.DifCnt(1) + c.Coeff(2) * c.DifCnt(2) + c.Coeff(3) * c.DifCnt(3)) >> 3) And 255
    End Function

    Private Function Sound(bs As AceBits, want As Long, pause As Integer, o As AceOut, ByRef changed As Boolean) As Mode
        changed = False
        Dim n = CInt(Math.Min(want And Not 3L, CLng(pause)))
        For i = 0 To n - 1
            Dim c = _snd(Uses(_sndMode)(i And 3)), value = 0
            If c.State <> 2 Then
                Dim model = c.State << 1
                If model = 0 Then model = c.ModelUse
                If _sndLeft = 0 Then
                    For k = 0 To _sndTrees.Length - 1 : _sndTrees(k) = AceTree.Load(bs, 10, 289) : Next
                    _sndLeft = bs.Read(15)
                    If _sndLeft = 0 Then Throw New AceException("empty block")
                End If
                _sndLeft -= 1
                c.Code = _sndTrees(c.Base + model).Read(bs)
                If c.Code = 288 Then changed = True : Return ReadMode(bs)
            End If
            If c.State = 0 Then
                If c.Code >= 32 Then
                    value = c.Code - 32
                    c.ModelCnt = ((c.ModelCnt * 7) >> 3) + value
                    c.ModelUse = If(c.ModelCnt > 40, 1, 0)
                Else
                    c.State = 2
                End If
            ElseIf c.State = 1 Then
                value = c.Code : c.State = 0
            End If
            If c.State = 2 Then
                If c.Code = 0 Then c.State = 1 Else c.Code -= 1
                value = 0
            End If
            value = If((value And 1) = 1, 255 - (value >> 1), value >> 1)
            Dim sample = (value + If(c.PredCnt(0) > c.PredCnt(1), c.LastSample, Predict(c))) And 255
            o.Add(sample)
            Adjust(c, S8(sample))
        Next
        If n = 0 Then Throw New AceException("sound block too short")
        Return Nothing
    End Function

    Private Shared Sub Adjust(c As Channel, sample As Integer)
        c.Bytes += 1
        Dim pd = S8(Predict(c) - sample) * 8
        For i = 0 To 3
            c.Dif(2 * i) += Math.Abs(pd - c.DifCnt(i)) : c.Dif(2 * i + 1) += Math.Abs(pd + c.DifCnt(i))
        Next
        c.Dif(8) += Math.Abs(pd)
        c.LastDelta = S8(sample - c.LastSample)
        c.PredCnt(0) += Quant(pd >> 3) : c.PredCnt(1) += Quant(c.LastSample - sample)
        c.LastSample = sample
        If (c.Bytes And 31) = 0 Then
            Dim min = &HFFFF, pos = 8
            For i = 8 To 0 Step -1
                If c.Dif(i) <= min Then min = c.Dif(i) : pos = i
                c.Dif(i) = 0
            Next
            If pos <> 8 Then
                Dim i = pos >> 1
                If (pos And 1) = 0 Then
                    If c.Coeff(i) >= -16 Then c.Coeff(i) -= 1
                ElseIf c.Coeff(i) <= 16 Then
                    c.Coeff(i) += 1
                End If
            End If
            If (c.Bytes And 255) = 0 Then
                For i = 0 To 1
                    c.PredCnt(i) -= c.LastCnt(i) : c.LastCnt(i) = c.PredCnt(i)
                Next
            End If
        End If
        c.DifCnt(3) = c.DifCnt(2) : c.DifCnt(2) = c.DifCnt(1) : c.DifCnt(1) = c.LastDelta - c.DifCnt(0) : c.DifCnt(0) = c.LastDelta
    End Sub

    ' ------------------------------------------------ pictures
    Private Class Context
        Public Used, Pred As Integer, Avg As Integer = 4, Err(3) As Integer
    End Class
    Private _w As Integer, _planes As Integer, _ctx0 As Context(), _ctxN As Context(), _prev As Integer(), _rest As Integer(), _restAt As Integer
    Private Shared ReadOnly BitWidth As Integer() = Enumerable.Range(0, 256).Select(Function(k) If(k < 128, Width(2 * k), Width(-2 * (k - 256) - 1))).ToArray()

    Private Sub StartPic(bs As AceBits)
        _w = bs.Golomb(12, False) : _planes = bs.Golomb(2, False)
        If _w < 1 OrElse _planes < 1 OrElse _w > 1 << 24 OrElse _planes > 1 << 16 Then Throw New AceException("bad picture")
        _ctx0 = Enumerable.Range(0, 365).Select(Function(i) New Context()).ToArray()
        _ctxN = Enumerable.Range(0, 365).Select(Function(i) New Context()).ToArray()
        ReDim _prev(_w + _planes - 1)
        _rest = Nothing
    End Sub
    Private Shared Function Q(v As Integer) As Integer
        Dim a = Math.Abs(v)
        Return Math.Sign(v) * If(a = 0, 0, If(a < 3, 1, If(a < 7, 2, If(a < 21, 3, 4))))
    End Function

    Private Function PicRow(bs As AceBits) As Integer()
        Dim row(_w + _planes - 1) As Integer, guess(3) As Integer
        For plane = 0 To _planes - 1
            Dim kind = If(plane = 0, 0, bs.Read(2)), ctxs = If(plane = 0, _ctx0, _ctxN)
            If kind > 2 Then Throw New AceException("bad picture")
            Dim start = If(kind = 0, 0, 128), a = start, b = start, c = start, x = start, d As Integer
            Dim below = Function(here As Integer, ref As Integer) If(kind = 0, here, If(kind = 1, (128 + here - ref) And 255, (128 + here - ((ref * 11) >> 4)) And 255))
            d = below(_prev(plane), If(plane = 0, 0, _prev(plane - 1)))
            For col = plane To _w - 1 Step _planes
                c = a : a = d : b = x
                Dim at = col + _planes
                d = below(_prev(at), _prev(at - 1))
                Dim ctx = ctxs(Math.Abs(81 * Q(d - a) + 9 * Q(a - c) + Q(c - b)))
                ctx.Used += 1
                Dim eps = bs.Golomb(Width(ctx.Avg \ ctx.Used), True)
                guess(0) = a : guess(1) = b : guess(2) = (a + b) >> 1 : guess(3) = (a + b - c) And 255
                x = (guess(ctx.Pred) + eps) And 255
                ctx.Avg += Math.Abs(eps)
                If ctx.Used = 128 Then ctx.Used >>= 1 : ctx.Avg >>= 1
                Dim best = 0
                For i = 0 To 3
                    ctx.Err(i) += BitWidth((x - guess(i)) And 255)
                    If ctx.Err(i) < ctx.Err(best) Then best = i
                Next
                ctx.Pred = best
                If ctx.Err(0) > 127 OrElse ctx.Err(1) > 127 OrElse ctx.Err(2) > 127 OrElse ctx.Err(3) > 127 Then
                    For i = 0 To 3 : ctx.Err(i) >>= 1 : Next
                End If
                row(col) = If(kind = 0, x, If(kind = 1, (x + row(col - 1) - 128) And 255, (x + ((row(col - 1) * 11) >> 4) - 128) And 255))
            Next
        Next
        _prev = row
        Return row
    End Function

    Private Function Pic(bs As AceBits, want As Long, pause As Integer, o As AceOut, ByRef changed As Boolean) As Mode
        changed = False
        Dim have = 0L
        Do
            If _rest IsNot Nothing Then
                While _restAt < _w AndAlso have < want
                    o.Add(_rest(_restAt)) : _restAt += 1 : have += 1
                End While
                If _restAt >= _w Then _rest = Nothing
            End If
            If have >= want OrElse have >= pause Then Return Nothing
            If bs.Read(1) = 0 Then changed = True : Return ReadMode(bs)
            _rest = PicRow(bs) : _restAt = 0
        Loop
    End Function

    ' ------------------------------------------------ files
    Public Sub Unpack(src As Stream, type As Integer, size As Long, sink As Action(Of Byte(), Integer))
        If type = 0 Then
            Dim buf(131071) As Byte, left = size
            While left > 0
                Dim n = src.Read(buf, 0, CInt(Math.Min(buf.Length, left)))
                If n = 0 Then Throw New AceException("end of data")
                Learn(buf, 0, n) : sink(buf, n) : left -= n
            End While
            Return
        End If
        If type > 2 Then Throw New AceException("unknown method")
        _left = 0
        Array.Clear(_hist)
        Dim bs As New AceBits(src), o As New AceOut(), done = 0L, m As New Mode(), nextMode As Mode = Nothing, pending = False, lastDelta = 0, carry As Byte() = {}, idle = 0
        While done < size
            If pending Then
                If m.Id <> nextMode.Id Then
                    If nextMode.Id >= 3 AndAlso nextMode.Id <= 6 Then StartSound(nextMode.Id)
                    If nextMode.Id = 7 Then StartPic(bs)
                End If
                m = nextMode : pending = False
            End If
            o.Count = 0
            Select Case m.Id
                Case 0, 2
                    For Each b In carry : o.Add(b) : Next
                    carry = {}
                    Dim scan = 0, sent = 0, over = False
                    Do
                        Dim want = size - done - o.Count
                        If want > 0 Then nextMode = Lz(bs, want, Soft, o, pending)
                        If pending AndAlso type = 1 Then Throw New AceException("mode change in an old archive")
                        over = pending OrElse size - done - o.Count <= 0
                        If m.Id = 2 Then
                            While scan + 4 < o.Count
                                Dim op = o.Data(scan)
                                If op = &HE8 AndAlso m.Exe <> 0 Then
                                    Dim v = CUInt((BitConverter.ToUInt32(o.Data, scan + 1) - (done + scan)) And &HFFFFFFFFL)
                                    BitConverter.TryWriteBytes(o.Data.AsSpan(scan + 1, 4), v) : scan += 5
                                ElseIf op = &HE8 OrElse op = &HE9 Then
                                    Dim v = CUShort((BitConverter.ToUInt16(o.Data, scan + 1) - (done + scan)) And &HFFFFL)
                                    BitConverter.TryWriteBytes(o.Data.AsSpan(scan + 1, 2), v) : scan += 3
                                Else
                                    scan += 1
                                End If
                            End While
                        Else
                            scan = o.Count
                        End If
                        If over Then Exit Do
                        ' a long run goes out piece by piece; the last bytes stay, an address may start there
                        Dim go = Math.Min(scan, o.Count)
                        sink(o.Data, go) : done += go
                        Array.Copy(o.Data, go, o.Data, 0, o.Count - go) : o.Count -= go : scan -= go
                    Loop
                    If m.Id = 2 AndAlso done + o.Count < size Then
                        For i = scan + 1 To o.Count - 1
                            If o.Data(i) = &HE8 OrElse o.Data(i) = &HE9 Then
                                carry = o.Data.AsSpan(i, o.Count - i).ToArray() : o.Count = i
                                Exit For
                            End If
                        Next
                    End If
                Case 1
                    If m.Len = 0 OrElse m.Dist = 0 Then Throw New AceException("bad mode")
                    While o.Count < m.Len
                        Dim changed = False, nm = Lz(bs, m.Len - o.Count, Integer.MaxValue, o, changed)
                        If changed Then
                            If pending Then Throw New AceException("bad mode")
                            pending = True : nextMode = nm
                            If o.Count = 0 Then Exit While
                        End If
                    End While
                    If o.Count = 0 Then
                        idle += 1 : If idle > 1000 Then Throw New AceException("no data")
                        Continue While
                    End If
                    For i = 0 To o.Count - 1
                        lastDelta = (o.Data(i) + lastDelta) And 255 : o.Data(i) = CByte(lastDelta)
                    Next
                    Dim planeSize = m.Len \ m.Dist, mixed As New AceOut()
                    For p = 0 To planeSize - 1
                        For at = p To m.Len - 1 Step planeSize : mixed.Add(o.Data(at)) : Next
                    Next
                    o = mixed
                Case 3 To 6
                    nextMode = Sound(bs, size - done, Soft, o, pending) : Learn(o.Data, 0, o.Count)
                Case 7
                    nextMode = Pic(bs, size - done, Soft, o, pending) : Learn(o.Data, 0, o.Count)
                Case Else
                    Throw New AceException("unknown mode")
            End Select
            If o.Count = 0 Then
                idle += 1 : If idle > 1000 Then Throw New AceException("no data")
            Else
                idle = 0
            End If
            If done + o.Count > size Then Throw New AceException("too much data")
            sink(o.Data, o.Count) : done += o.Count
        End While
    End Sub
End Class

''' <summary>ACE's cipher: Blowfish in CBC mode, the key is made with a SHA-1 of their own.</summary>
Friend Class AceCipher
    Inherits Stream
    Private ReadOnly _src As Stream, _p(17) As UInteger, _s(1023) As UInteger, _block(7) As Byte, _plain(7) As Byte
    Private _lastL As UInteger, _lastR As UInteger, _have As Integer

    Private Shared Function Add(a As UInteger, b As UInteger) As UInteger
        Return CUInt((CULng(a) + b) And &HFFFFFFFFUL)
    End Function

    Public Sub New(src As Stream, password As String)
        _src = src
        Dim pw = Encoding.UTF8.GetBytes(password)
        If pw.Length > 50 Then pw = pw.Take(50).ToArray()
        Dim buf(59) As Byte
        Array.Copy(pw, buf, pw.Length) : buf(pw.Length) = &H80
        Dim w(79) As UInteger
        For i = 0 To 14 : w(i) = BitConverter.ToUInt32(buf, i * 4) : Next
        w(15) = CUInt(pw.Length << 3)
        For i = 16 To 79 : w(i) = w(i - 16) Xor w(i - 14) Xor w(i - 8) Xor w(i - 3) : Next ' no rotation here, unlike the real SHA-1
        Dim h As UInteger() = {&H67452301UI, &HEFCDAB89UI, &H98BADCFEUI, &H10325476UI, &HC3D2E1F0UI}, a = h(0), b = h(1), c = h(2), d = h(3), e = h(4)
        For i = 0 To 79
            Dim f, k As UInteger
            Select Case i \ 20
                Case 0 : f = (b And c) Or (Not b And d) : k = &H5A827999UI
                Case 1 : f = b Xor c Xor d : k = &H6ED9EBA1UI
                Case 2 : f = (b And c) Or (b And d) Or (c And d) : k = &H8F1BBCDCUI
                Case Else : f = b Xor c Xor d : k = &HCA62C1D6UI
            End Select
            Dim t1 = Add(Add(Add(Add(Numerics.BitOperations.RotateLeft(a, 5), f), e), w(i)), k)
            e = d : d = c : c = Numerics.BitOperations.RotateLeft(b, 30) : b = a : a = t1
        Next
        Dim key = {Add(a, h(0)), Add(b, h(1)), Add(c, h(2)), Add(d, h(3)), Add(e, h(4))}, table = AceTables.Blowfish()
        For i = 0 To 17 : _p(i) = table(i) Xor key(i Mod 5) : Next
        Array.Copy(table, 18, _s, 0, 1024)
        Dim l = 0UI, r = 0UI
        For i = 0 To 17 Step 2 : Encrypt(l, r) : _p(i) = l : _p(i + 1) = r : Next
        For i = 0 To 1023 Step 2 : Encrypt(l, r) : _s(i) = l : _s(i + 1) = r : Next
    End Sub
    Private Function F(x As UInteger) As UInteger
        Return Add(Add(_s(CInt(x >> 24)), _s(256 + CInt((x >> 16) And 255UI))) Xor _s(512 + CInt((x >> 8) And 255UI)), _s(768 + CInt(x And 255UI)))
    End Function
    Private Sub Encrypt(ByRef l As UInteger, ByRef r As UInteger)
        For i = 0 To 15 Step 2
            l = l Xor _p(i) : r = r Xor F(l) Xor _p(i + 1) : l = l Xor F(r)
        Next
        Dim t1 = l Xor _p(16)
        l = r Xor _p(17) : r = t1
    End Sub
    Private Sub Decrypt(ByRef l As UInteger, ByRef r As UInteger)
        For i = 16 To 2 Step -2
            l = l Xor _p(i + 1) : r = r Xor F(l) Xor _p(i) : l = l Xor F(r)
        Next
        Dim t1 = l Xor _p(1)
        l = r Xor _p(0) : r = t1
    End Sub

    Public Overrides Function Read(buffer1 As Byte(), offset As Integer, count As Integer) As Integer
        Dim got = 0
        While got < count
            If _have = 0 Then
                Dim n = _src.ReadAtLeast(_block, 8, False)
                If n = 0 Then Exit While
                If n < 8 Then Throw New AceException("odd size")
                Dim cl = BitConverter.ToUInt32(_block, 0), cr = BitConverter.ToUInt32(_block, 4), l = cl, r = cr
                Decrypt(l, r)
                BitConverter.TryWriteBytes(_plain.AsSpan(0, 4), l Xor _lastL) : BitConverter.TryWriteBytes(_plain.AsSpan(4, 4), r Xor _lastR)
                _lastL = cl : _lastR = cr : _have = 8
            End If
            Dim take = Math.Min(_have, count - got)
            Array.Copy(_plain, 8 - _have, buffer1, offset + got, take)
            _have -= take : got += take
        End While
        Return got
    End Function
    Public Overrides ReadOnly Property CanRead As Boolean = True
    Public Overrides ReadOnly Property CanSeek As Boolean = False
    Public Overrides ReadOnly Property CanWrite As Boolean = False
    Public Overrides ReadOnly Property Length As Long
        Get
            Throw New NotSupportedException()
        End Get
    End Property
    Public Overrides Property Position As Long
        Get
            Throw New NotSupportedException()
        End Get
        Set(value As Long)
            Throw New NotSupportedException()
        End Set
    End Property
    Public Overrides Sub Flush()
    End Sub
    Public Overrides Function Seek(offset As Long, origin As SeekOrigin) As Long
        Throw New NotSupportedException()
    End Function
    Public Overrides Sub SetLength(value As Long)
        Throw New NotSupportedException()
    End Sub
    Public Overrides Sub Write(buffer1 As Byte(), offset As Integer, count As Integer)
        Throw New NotSupportedException()
    End Sub
End Class

''' <summary>One file in an ACE archive, maybe spread over several volumes.</summary>
Public Class AceMember
    Public Property Item As New ArcItem()
    Friend Property Parts As New List(Of (File As String, Offset As Long, Length As Long))
    Friend Property Type As Integer
    Friend Property Crc32 As UInteger
    Friend Property Attributes As Integer
End Class

''' <summary>The structure of an ACE archive: .ace, .c00, .c01 … or a self-extracting .exe.</summary>
Public Class AceFile
    Public ReadOnly Property Members As New List(Of AceMember)
    Public Property Solid As Boolean
    Public Property MultiVolume As Boolean
    Public Property Comment As String = ""
    Public Property Incomplete As Boolean
    Private Shared ReadOnly Magic As Byte() = Encoding.ASCII.GetBytes("**ACE**")

    ''' <summary>Where the archive starts in the file, -1 = there is none.</summary>
    Public Shared Function Find(file As String) As Long
        Using s = New FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            Dim buf(524287) As Byte, n = s.ReadAtLeast(buf, buf.Length, False), at = 0
            Do
                Dim k = buf.AsSpan(at, n - at).IndexOf(Magic)
                If k < 0 Then Return -1
                at += k
                If at >= 7 AndAlso buf(at - 3) = 0 Then
                    Dim size = BitConverter.ToUInt16(buf, at - 5)
                    If size >= 26 AndAlso at - 3 + size <= n AndAlso (Sum(buf, at - 3, size, UInteger.MaxValue) And &HFFFFUI) = BitConverter.ToUInt16(buf, at - 7) Then Return at - 7
                End If
                at += 1
            Loop
        End Using
    End Function

    Private Shared ReadOnly CrcTable As UInteger() = Enumerable.Range(0, 256).Select(Function(i)
                                                                                         Dim c = CUInt(i)
                                                                                         For k = 1 To 8 : c = If((c And 1UI) = 1UI, (c >> 1) Xor &HEDB88320UI, c >> 1) : Next
                                                                                         Return c
                                                                                     End Function).ToArray()
    ''' <summary>The usual CRC-32 without the last inversion.</summary>
    Friend Shared Function Sum(b As Byte(), from As Integer, count As Integer, c As UInteger) As UInteger
        For i = from To from + count - 1 : c = CrcTable(CInt((c Xor b(i)) And 255UI)) Xor (c >> 8) : Next
        Return c
    End Function

    Public Sub New(file As String)
        Dim open As AceMember = Nothing, volume = file, number = -1
        Do
            Dim more = ReadVolume(volume, open, number)
            If Not more Then Exit Do
            Dim ext = Path.GetExtension(volume), n = 0
            If Text.RegularExpressions.Regex.IsMatch(ext, "^\.[cC]\d+$") Then n = Integer.Parse(ext.Substring(2)) + 1
            volume = Path.ChangeExtension(volume, ".c" & n.ToString("00"))
            If Not IO.File.Exists(volume) Then Incomplete = True : Exit Do
        Loop
        If open IsNot Nothing Then Incomplete = True
    End Sub

    Private Function ReadVolume(file As String, ByRef open As AceMember, ByRef number As Integer) As Boolean
        Dim start = Find(file), wants = False
        If start < 0 Then Throw New AceException("no ACE header")
        Using s = New FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), r As New BinaryReader(s)
            s.Position = start
            While s.Position + 4 <= s.Length
                Dim crc = r.ReadUInt16(), size = r.ReadUInt16(), h = r.ReadBytes(size)
                If h.Length < size OrElse size < 3 Then Incomplete = True : Exit While
                If (Sum(h, 0, size, UInteger.MaxValue) And &HFFFFUI) <> crc Then Throw New AceException("bad header")
                Dim type = h(0), flags = CInt(BitConverter.ToUInt16(h, 1)), addSize = 0L, x As New BinaryReader(New MemoryStream(h, 3, size - 3))
                Try
                    If (flags And 1) <> 0 Then addSize = If((flags And 4) <> 0, BitConverter.ToInt64(h, 3), BitConverter.ToUInt32(h, 3))
                    If addSize < 0 OrElse s.Position + addSize > s.Length Then Incomplete = True : addSize = Math.Max(0, s.Length - s.Position)
                    If type = 0 Then
                        x.ReadBytes(10)
                        Dim vol = x.ReadByte()
                        x.ReadBytes(12)
                        If (flags And 2048) <> 0 Then
                            MultiVolume = True : wants = True
                            If number >= 0 AndAlso vol <> number + 1 Then Throw New AceException("volumes do not match")
                            number = vol
                        End If
                        If (flags And 32768) <> 0 Then Solid = True
                        If (flags And 4096) <> 0 Then x.ReadBytes(x.ReadByte())
                        If (flags And 2) <> 0 AndAlso Comment = "" Then Comment = Words(Unpack(x.ReadBytes(x.ReadUInt16())))
                    ElseIf type = 1 OrElse type = 3 Then
                        Dim packed, full As Long
                        If type = 3 Then packed = x.ReadInt64() : full = x.ReadInt64() Else packed = x.ReadUInt32() : full = x.ReadUInt32()
                        Dim time = x.ReadUInt32(), attr = x.ReadInt32(), sum1 = x.ReadUInt32(), method = x.ReadByte()
                        x.ReadBytes(5)
                        Dim name = x.ReadBytes(x.ReadUInt16())
                        If full < 0 Then Throw New AceException("bad header")
                        If (flags And 4096) = 0 Then
                            If open IsNot Nothing Then Throw New AceException("file goes on in a missing volume")
                            open = New AceMember With {.Type = method, .Attributes = attr}
                            open.Item = New ArcItem With {.Path = Safe(Words(name)), .Size = full, .Packed = 0, .IsDir = (attr And 16) <> 0, .Encrypted = (flags And 16384) <> 0,
                                .Modified = Dos(time), .Method = If(method = 0, "ACE store", If(method = 1, "ACE 1.0", "ACE 2.0"))}
                            If open.Item.Path = "" Then open.Item.Path = "file" & (Members.Count + 1)
                        End If
                        If open IsNot Nothing Then
                            open.Parts.Add((file, s.Position, addSize)) : open.Item.Packed += addSize
                            If (flags And 8192) = 0 Then
                                open.Crc32 = sum1 : open.Item.Crc = (Not sum1).ToString("X8")
                                Members.Add(open) : open = Nothing : wants = False
                            Else
                                wants = True
                            End If
                        End If
                    End If
                Catch ex As EndOfStreamException
                    Throw New AceException("bad header")
                End Try
                s.Position += addSize
            End While
        End Using
        ' a last volume ends with a finished file; the next one is tried only if it is there
        If open Is Nothing AndAlso MultiVolume Then
            Dim ext = Path.GetExtension(file), n = If(Text.RegularExpressions.Regex.IsMatch(ext, "^\.[cC]\d+$"), Integer.Parse(ext.Substring(2)) + 1, 0)
            wants = IO.File.Exists(Path.ChangeExtension(file, ".c" & n.ToString("00")))
        End If
        Return MultiVolume AndAlso wants
    End Function

    ''' <summary>New archives write UTF-8 or Windows' DOS code page; nobody says which.</summary>
    Private Shared Function Words(b As Byte()) As String
        Dim n = Array.IndexOf(b, CByte(0))
        If n >= 0 Then b = b.Take(n).ToArray()
        Try
            Return New UTF8Encoding(False, True).GetString(b)
        Catch ex As DecoderFallbackException
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)
            Dim page = Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage
            Return Encoding.GetEncoding(If(page > 1, page, 437)).GetString(b)
        End Try
    End Function

    Private Shared Function Dos(t1 As UInteger) As Date
        Try
            Return New Date(CInt(1980 + (t1 >> 25)), CInt((t1 >> 21) And 15UI), CInt((t1 >> 16) And 31UI), CInt((t1 >> 11) And 31UI), CInt((t1 >> 5) And 63UI), CInt(Math.Min(58UI, (t1 And 31UI) * 2UI)))
        Catch ex As ArgumentOutOfRangeException
            Return Date.MinValue
        End Try
    End Function

    ''' <summary>A name that can only lead into the chosen folder.</summary>
    Public Shared Function Safe(name As String) As String
        Dim good As New List(Of String)
        For Each p In name.Split("\"c, "/"c)
            Dim t1 = New String(p.Select(Function(c) If(c < " "c OrElse ":*?""<>|".Contains(c), "_"c, c)).ToArray()).TrimEnd(" "c, "."c).TrimStart(" "c)
            If t1 = "" Then Continue For
            If Text.RegularExpressions.Regex.IsMatch(t1, "^(con|prn|aux|nul|com\d|lpt\d)(\..*)?$", Text.RegularExpressions.RegexOptions.IgnoreCase) Then t1 = "_" & t1
            good.Add(t1)
        Next
        Return String.Join("\", good)
    End Function

    ''' <summary>Comments have a small packer of their own.</summary>
    Private Shared Function Unpack(b As Byte()) As Byte()
        Try
            Array.Resize(b, (b.Length + 3) \ 4 * 4)
            Dim bs As New AceBits(New MemoryStream(b)), want = bs.Read(15), tree = AceTree.Load(bs, 11, 284), o As New List(Of Byte), seen(511) As Integer
            While o.Count < want
                Dim from = 0
                If o.Count > 1 Then
                    Dim h = CInt(o(o.Count - 1)) + o(o.Count - 2)
                    from = seen(h) : seen(h) = o.Count
                End If
                Dim c = tree.Read(bs)
                If c < 256 Then
                    o.Add(CByte(c))
                Else
                    For i = 0 To c - 256 + 1 : o.Add(o(from + i)) : Next
                End If
            End While
            Return o.ToArray()
        Catch ex As Exception When TypeOf ex Is AceException OrElse TypeOf ex Is ArgumentException
            Return {}
        End Try
    End Function

    ''' <summary>Unpacks in order. "want" says where a file goes, Nothing = not needed (solid archives still have to read it).</summary>
    Public Sub Extract(w As Work, password As String, want As Func(Of AceMember, Stream), Optional after As Action(Of AceMember) = Nothing, Optional bad As Action(Of AceMember, String) = Nothing)
        Dim engine As New AceEngine(), total = Math.Max(1, Members.Sum(Function(m) m.Item.Size)), done = 0L, broken = False
        For Each m In Members
            If m.Item.IsDir Then after?.Invoke(m) : Continue For
            Dim target = want(m)
            If (target Is Nothing AndAlso Not Solid) Then done += m.Item.Size : w.Report(done * 100.0 / total) : Continue For
            w.FileName = m.Item.Name
            Dim ok = False, why = ""
            Try
                If broken Then Throw New AceException("solid archive damaged earlier")
                If m.Item.Size > 0 Then
                    Dim crc = UInteger.MaxValue
                    Using src As New AceParts(m.Parts)
                        If m.Item.Encrypted AndAlso password = "" Then Throw New AceException("password")
                        engine.Unpack(If(m.Item.Encrypted, CType(New AceCipher(src, password), Stream), src), m.Type, m.Item.Size, Sub(b, n)
                                                                                                                                     w.Breathe()
                                                                                                                                     crc = Sum(b, 0, n, crc)
                                                                                                                                     target?.Write(b, 0, n)
                                                                                                                                     done += n
                                                                                                                                     w.Report(done * 100.0 / total)
                                                                                                                                 End Sub)
                    End Using
                    If crc <> m.Crc32 Then Throw New AceException("CRC")
                End If
                ok = True
            Catch ex As Exception When TypeOf ex Is AceException OrElse TypeOf ex Is IndexOutOfRangeException OrElse TypeOf ex Is OverflowException
                why = ex.Message : If Solid Then broken = True
            Finally
                target?.Dispose()
            End Try
            If ok Then
                If target IsNot Nothing Then after?.Invoke(m)
            ElseIf bad Is Nothing Then
                Throw New AceException(why)
            Else
                bad.Invoke(m, why)
            End If
        Next
    End Sub

    ''' <summary>The packed bytes of one file, one volume after the other.</summary>
    Private Class AceParts
        Inherits Stream
        Private ReadOnly _parts As List(Of (File As String, Offset As Long, Length As Long))
        Private _i As Integer = -1, _left As Long, _s As FileStream
        Public Sub New(parts As List(Of (File As String, Offset As Long, Length As Long)))
            _parts = parts
        End Sub
        Public Overrides Function Read(buffer1 As Byte(), offset As Integer, count As Integer) As Integer
            While _left = 0
                _i += 1
                If _i >= _parts.Count Then _i = _parts.Count : Return 0
                _s?.Dispose()
                _s = New FileStream(_parts(_i).File, FileMode.Open, FileAccess.Read, FileShare.ReadWrite) With {.Position = _parts(_i).Offset}
                _left = _parts(_i).Length
            End While
            Dim n = _s.Read(buffer1, offset, CInt(Math.Min(count, _left)))
            If n = 0 Then _left = 0
            _left -= n
            Return n
        End Function
        Protected Overrides Sub Dispose(disposing As Boolean)
            _s?.Dispose()
            MyBase.Dispose(disposing)
        End Sub
        Public Overrides ReadOnly Property CanRead As Boolean = True
        Public Overrides ReadOnly Property CanSeek As Boolean = False
        Public Overrides ReadOnly Property CanWrite As Boolean = False
        Public Overrides ReadOnly Property Length As Long
            Get
                Throw New NotSupportedException()
            End Get
        End Property
        Public Overrides Property Position As Long
            Get
                Throw New NotSupportedException()
            End Get
            Set(value As Long)
                Throw New NotSupportedException()
            End Set
        End Property
        Public Overrides Sub Flush()
        End Sub
        Public Overrides Function Seek(offset As Long, origin As SeekOrigin) As Long
            Throw New NotSupportedException()
        End Function
        Public Overrides Sub SetLength(value As Long)
            Throw New NotSupportedException()
        End Sub
        Public Overrides Sub Write(buffer1 As Byte(), offset As Integer, count As Integer)
            Throw New NotSupportedException()
        End Sub
    End Class
End Class
