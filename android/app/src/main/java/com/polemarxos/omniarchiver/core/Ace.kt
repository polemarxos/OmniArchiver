// Reading of ACE archives (1.0 and 2.0), written after acefile by Daniel Roethlisberger:
//   Copyright (c) 2017-2026, Daniel Roethlisberger and contributors. All rights reserved.
//   Licensed under the 2-clause BSD license (see assets/licences.txt).
package com.polemarxos.omniarchiver.core

import java.io.ByteArrayInputStream
import java.io.File
import java.io.InputStream
import java.io.OutputStream
import java.io.RandomAccessFile
import java.nio.charset.CharacterCodingException
import java.nio.charset.Charset
import java.util.Calendar
import java.util.GregorianCalendar
import kotlin.math.abs
import kotlin.math.max
import kotlin.math.min

class AceException(message: String) : Exception(message)

private fun bad(why: String): Nothing = throw AceException(why)
private fun u16(b: ByteArray, i: Int) = (b[i].toInt() and 255) or ((b[i + 1].toInt() and 255) shl 8)
private fun u32(b: ByteArray, i: Int) = (u16(b, i).toLong() or (u16(b, i + 2).toLong() shl 16))
private fun i64(b: ByteArray, i: Int) = u32(b, i) or (u32(b, i + 4) shl 32)
private fun InputStream.fill(b: ByteArray, n: Int = b.size): Int {
    var k = 0
    while (k < n) { val r = read(b, k, n - k); if (r <= 0) break; k += r }
    return k
}

/** 32-bit little-endian words, highest bit first. After the end up to 31 zero bits may be looked at, not read. */
private class AceBits(private val s: InputStream) {
    private val buf = ByteArray(65536)
    private var n = 0; private var i = 0; private var acc = 0L; private var bits = 0; private var pad = 0
    private fun word(): Boolean {
        if (i >= n) { n = s.fill(buf); i = 0; if (n == 0) return false; if (n % 4 != 0) bad("odd size") }
        acc = (acc shl 32) or u32(buf, i); i += 4; bits += 32
        return true
    }
    fun peek(k: Int): Int {
        if (k == 0) return 0
        if (bits < k && !word()) { if (pad > 0) bad("end of data"); acc = acc shl 32; bits += 32; pad = 32 }
        return ((acc ushr (bits - k)) and ((1L shl k) - 1)).toInt()
    }
    fun skip(k: Int) { if (bits < k) peek(k); bits -= k; if (pad > 0 && bits < 32) bad("end of data") }
    fun read(k: Int): Int { val v = peek(k); skip(k); return v }
    fun golomb(r: Int, signed: Boolean): Int {
        var v = read(r)
        while (read(1) == 1) { if (v > 0x3FFFFFFF) bad("number too big"); v += 1 shl r }
        return if (!signed) v else if (v and 1 == 1) -(v shr 1) - 1 else v shr 1
    }
    fun knownWidth(k: Int) = if (k < 2) k else read(k - 1) + (1 shl (k - 1))
}

private class AceTree private constructor(private val widths: IntArray, private val max: Int) {
    private val codes = IntArray(1 shl max); private var used = 0
    init {
        val n = widths.size; val keys = widths.clone(); val syms = IntArray(n) { it }
        sort(keys, syms, 0, n - 1)
        var u = 0; while (u < n && keys[u] != 0) u++
        if (u < 2) { widths[syms[0]] = 1; if (u == 0) u = 1 }
        for (i in u - 1 downTo 0) {
            if (keys[i] > max) bad("bad code table")
            val repeat = 1 shl (max - keys[i])
            if (used + repeat > codes.size) bad("bad code table")
            codes.fill(syms[i], used, used + repeat); used += repeat
        }
    }
    fun read(bs: AceBits): Int { val c = bs.peek(max); if (c >= used) bad("bad code"); val s = codes[c]; bs.skip(widths[s]); return s }

    companion object {
        /** The order of equal widths matters, so this is the original's own quicksort, step by step. */
        private fun sort(k: IntArray, v: IntArray, left: Int, right: Int) {
            var a = left; var b = right; val m = k[right]
            do {
                while (k[a] > m) a++
                while (k[b] < m) b--
                if (a <= b) { swap(k, v, a, b); a++; b-- }
            } while (a < b)
            if (left < b) { if (left < b - 1) sort(k, v, left, b) else if (k[left] < k[b]) swap(k, v, left, b) }
            if (right > a) { if (a < right - 1) sort(k, v, a, right) else if (k[a] < k[right]) swap(k, v, a, right) }
        }
        private fun swap(k: IntArray, v: IntArray, a: Int, b: Int) { var t = k[a]; k[a] = k[b]; k[b] = t; t = v[a]; v[a] = v[b]; v[b] = t }

        fun load(bs: AceBits, maxWidth: Int, codes: Int): AceTree {
            val n = min(bs.read(9) + 1, codes + 1); val lower = bs.read(4); val upper = bs.read(4)
            val wt = AceTree(IntArray(upper + 1) { bs.read(3) }, 7); val w = IntArray(n); var at = 0
            while (at < n) { val s = wt.read(bs); if (s < upper) { w[at] = s; at++ } else at = min(n, at + bs.read(4) + 4) }
            if (upper > 0) for (i in 1 until n) w[i] = (w[i] + w[i - 1]) % upper
            for (i in 0 until n) if (w[i] > 0) w[i] += lower
            return AceTree(w, maxWidth)
        }
    }
}

private class AceOut {
    var data = ByteArray(1 shl 17); var count = 0
    fun add(b: Int) { if (count == data.size) data = data.copyOf(data.size * 2); data[count++] = b.toByte() }
}

/** The unpacker. One for the whole archive, because solid archives go on from file to file. */
private class AceEngine {
    private class Mode(val id: Int = 0, val dist: Int = 0, val len: Int = 0, val exe: Int = 0)
    private val win = ByteArray(WIN); private var total = 0L
    private var changed = false; private var next = Mode()

    private fun readMode(bs: AceBits): Mode {
        val id = bs.read(8)
        return when (id) { 1 -> { val d = bs.read(8); Mode(id, d, bs.read(17)) } 2 -> Mode(id, exe = bs.read(8)); else -> Mode(id) }
    }
    private fun learn(d: ByteArray, count: Int) { for (i in 0 until count) { win[(total and WINMASK).toInt()] = d[i]; total++ } }

    private var main: AceTree? = null; private var lens: AceTree? = null; private var left = 0; private val hist = IntArray(4)

    private fun lz(bs: AceBits, want: Long, pause: Int, o: AceOut) {
        var have = 0L; changed = false
        while (have < want && have < pause) {
            if (left == 0) { main = AceTree.load(bs, 11, 284); lens = AceTree.load(bs, 11, 255); left = bs.read(15); if (left == 0) bad("empty block") }
            left--
            val s = main!!.read(bs)
            if (s < 256) { win[(total and WINMASK).toInt()] = s.toByte(); total++; o.add(s); have++ }
            else if (s < 283) {
                var len: Int; var dist: Int
                if (s < 260) {
                    len = lens!!.read(bs); val off = s and 3; val k = 3 - off; dist = hist[k]
                    for (i in k..2) hist[i] = hist[i + 1]
                    hist[3] = dist; len += if (off > 1) 3 else 2
                } else {
                    dist = bs.knownWidth(s - 260); len = lens!!.read(bs)
                    hist[0] = hist[1]; hist[1] = hist[2]; hist[2] = hist[3]; hist[3] = dist
                    len += if (dist <= 255) 2 else if (dist <= 8191) 3 else 4
                }
                dist++
                if (have + len > want || dist > total) bad("bad copy")
                for (i in 1..len) { val b = win[((total - dist) and WINMASK).toInt()]; win[(total and WINMASK).toInt()] = b; total++; o.add(b.toInt()) }
                have += len
            } else if (s == 283) { changed = true; next = readMode(bs); return } else bad("bad symbol")
        }
    }

    private class Channel(val base: Int) { val predCnt = IntArray(2); val lastCnt = IntArray(2); val difCnt = IntArray(4); val coeff = IntArray(4); val dif = IntArray(9); var bytes = 0; var lastSample = 0; var lastDelta = 0; var modelCnt = 0; var modelUse = 0; var state = 0; var code = 0 }
    private var snd = arrayOf<Channel>(); private var sndTrees = arrayOf<AceTree?>(); private var sndLeft = 0; private var sndMode = 0
    private fun width(v: Int) = 32 - v.countLeadingZeroBits()
    private fun s8(v: Int) = v.toByte().toInt()
    private fun quant(x: Int): Int { val v = x and 255; return width(if (v > 128) 256 - v else v) }
    private fun startSound(id: Int) { sndMode = id - 3; val n = intArrayOf(1, 2, 3, 3)[sndMode]; snd = Array(n) { Channel(3 * it) }; sndTrees = arrayOfNulls(3 * n); sndLeft = 0 }
    private fun predict(c: Channel) = ((8 * c.lastSample + c.coeff[0] * c.difCnt[0] + c.coeff[1] * c.difCnt[1] + c.coeff[2] * c.difCnt[2] + c.coeff[3] * c.difCnt[3]) shr 3) and 255

    private fun sound(bs: AceBits, want: Long, pause: Int, o: AceOut) {
        changed = false
        val n = min(want and 3L.inv(), pause.toLong()).toInt()
        for (i in 0 until n) {
            val c = snd[USES[sndMode][i and 3]]; var value = 0
            if (c.state != 2) {
                var model = c.state shl 1; if (model == 0) model = c.modelUse
                if (sndLeft == 0) { for (k in sndTrees.indices) sndTrees[k] = AceTree.load(bs, 10, 289); sndLeft = bs.read(15); if (sndLeft == 0) bad("empty block") }
                sndLeft--
                c.code = sndTrees[c.base + model]!!.read(bs)
                if (c.code == 288) { changed = true; next = readMode(bs); return }
            }
            if (c.state == 0) { if (c.code >= 32) { value = c.code - 32; c.modelCnt = ((c.modelCnt * 7) shr 3) + value; c.modelUse = if (c.modelCnt > 40) 1 else 0 } else c.state = 2 }
            else if (c.state == 1) { value = c.code; c.state = 0 }
            if (c.state == 2) { if (c.code == 0) c.state = 1 else c.code--; value = 0 }
            value = if (value and 1 == 1) 255 - (value shr 1) else value shr 1
            val sample = (value + if (c.predCnt[0] > c.predCnt[1]) c.lastSample else predict(c)) and 255
            o.add(sample); adjust(c, s8(sample))
        }
        if (n == 0) bad("sound block too short")
    }
    private fun adjust(c: Channel, sample: Int) {
        c.bytes++
        val pd = s8(predict(c) - sample) * 8
        for (i in 0..3) { c.dif[2 * i] += abs(pd - c.difCnt[i]); c.dif[2 * i + 1] += abs(pd + c.difCnt[i]) }
        c.dif[8] += abs(pd); c.lastDelta = s8(sample - c.lastSample)
        c.predCnt[0] += quant(pd shr 3); c.predCnt[1] += quant(c.lastSample - sample); c.lastSample = sample
        if (c.bytes and 31 == 0) {
            var least = 0xFFFF; var pos = 8
            for (i in 8 downTo 0) { if (c.dif[i] <= least) { least = c.dif[i]; pos = i }; c.dif[i] = 0 }
            if (pos != 8) { val i = pos shr 1; if (pos and 1 == 0) { if (c.coeff[i] >= -16) c.coeff[i]-- } else if (c.coeff[i] <= 16) c.coeff[i]++ }
            if (c.bytes and 255 == 0) for (i in 0..1) { c.predCnt[i] -= c.lastCnt[i]; c.lastCnt[i] = c.predCnt[i] }
        }
        c.difCnt[3] = c.difCnt[2]; c.difCnt[2] = c.difCnt[1]; c.difCnt[1] = c.lastDelta - c.difCnt[0]; c.difCnt[0] = c.lastDelta
    }

    private class Context { var used = 0; var pred = 0; var avg = 4; val err = IntArray(4) }
    private var w = 0; private var planes = 0; private var ctx0 = arrayOf<Context>(); private var ctxN = arrayOf<Context>(); private var prev = IntArray(0); private var rest: IntArray? = null; private var restAt = 0
    private val bitWidth = IntArray(256) { if (it < 128) width(2 * it) else width(-2 * (it - 256) - 1) }
    private fun startPic(bs: AceBits) {
        w = bs.golomb(12, false); planes = bs.golomb(2, false)
        if (w < 1 || planes < 1 || w > 1 shl 24 || planes > 1 shl 16) bad("bad picture")
        ctx0 = Array(365) { Context() }; ctxN = Array(365) { Context() }; prev = IntArray(w + planes); rest = null
    }
    private fun q(v: Int): Int { val a = abs(v); val r = if (a == 0) 0 else if (a < 3) 1 else if (a < 7) 2 else if (a < 21) 3 else 4; return if (v < 0) -r else r }
    private fun below(kind: Int, here: Int, ref: Int) = when (kind) { 0 -> here; 1 -> (128 + here - ref) and 255; else -> (128 + here - ((ref * 11) shr 4)) and 255 }
    private fun picRow(bs: AceBits): IntArray {
        val row = IntArray(w + planes); val guess = IntArray(4)
        for (plane in 0 until planes) {
            val kind = if (plane == 0) 0 else bs.read(2); val ctxs = if (plane == 0) ctx0 else ctxN
            if (kind > 2) bad("bad picture")
            val start = if (kind == 0) 0 else 128; var a = start; var b: Int; var c: Int; var x = start
            var d = below(kind, prev[plane], if (plane == 0) 0 else prev[plane - 1])
            var col = plane
            while (col < w) {
                c = a; a = d; b = x
                val at = col + planes
                d = below(kind, prev[at], prev[at - 1])
                val ctx = ctxs[abs(81 * q(d - a) + 9 * q(a - c) + q(c - b))]
                ctx.used++
                val eps = bs.golomb(width(ctx.avg / ctx.used), true)
                guess[0] = a; guess[1] = b; guess[2] = (a + b) shr 1; guess[3] = (a + b - c) and 255
                x = (guess[ctx.pred] + eps) and 255
                ctx.avg += abs(eps)
                if (ctx.used == 128) { ctx.used = ctx.used shr 1; ctx.avg = ctx.avg shr 1 }
                var best = 0
                for (i in 0..3) { ctx.err[i] += bitWidth[(x - guess[i]) and 255]; if (ctx.err[i] < ctx.err[best]) best = i }
                ctx.pred = best
                if (ctx.err.any { it > 127 }) for (i in 0..3) ctx.err[i] = ctx.err[i] shr 1
                row[col] = when (kind) { 0 -> x; 1 -> (x + row[col - 1] - 128) and 255; else -> (x + ((row[col - 1] * 11) shr 4) - 128) and 255 }
                col += planes
            }
        }
        prev = row
        return row
    }
    private fun pic(bs: AceBits, want: Long, pause: Int, o: AceOut) {
        changed = false; var have = 0L
        while (true) {
            rest?.let { r -> while (restAt < w && have < want) { o.add(r[restAt]); restAt++; have++ }; if (restAt >= w) rest = null }
            if (have >= want || have >= pause) return
            if (bs.read(1) == 0) { changed = true; next = readMode(bs); return }
            rest = picRow(bs); restAt = 0
        }
    }

    fun unpack(src: InputStream, type: Int, size: Long, sink: (ByteArray, Int) -> Unit) {
        if (type == 0) {
            val buf = ByteArray(131072); var l = size
            while (l > 0) { val n = src.read(buf, 0, min(buf.size.toLong(), l).toInt()); if (n <= 0) bad("end of data"); learn(buf, n); sink(buf, n); l -= n }
            return
        }
        if (type > 2) bad("unknown method")
        left = 0; hist.fill(0)
        val bs = AceBits(src); var o = AceOut(); var done = 0L; var m = Mode(); var pending = false; var lastDelta = 0; var carry = ByteArray(0); var idle = 0
        next = Mode()
        while (done < size) {
            if (pending) { if (m.id != next.id) { if (next.id in 3..6) startSound(next.id); if (next.id == 7) startPic(bs) }; m = next; pending = false }
            o.count = 0
            when (m.id) {
                0, 2 -> {
                    for (b in carry) o.add(b.toInt())
                    carry = ByteArray(0)
                    var scan = 0
                    while (true) {
                        val want = size - done - o.count
                        if (want > 0) { lz(bs, want, SOFT, o); pending = changed }
                        if (pending && type == 1) bad("mode change in an old archive")
                        val over = pending || size - done - o.count <= 0
                        if (m.id == 2) {
                            while (scan + 4 < o.count) {
                                val op = o.data[scan].toInt() and 255
                                if (op == 0xE8 && m.exe != 0) { val v = u32(o.data, scan + 1) - (done + scan); for (k in 0..3) o.data[scan + 1 + k] = (v shr (8 * k)).toByte(); scan += 5 }
                                else if (op == 0xE8 || op == 0xE9) { val v = u16(o.data, scan + 1) - (done + scan); for (k in 0..1) o.data[scan + 1 + k] = (v shr (8 * k)).toByte(); scan += 3 }
                                else scan++
                            }
                        } else scan = o.count
                        if (over) break
                        // a long run goes out piece by piece; the last bytes stay, an address may start there
                        val go = min(scan, o.count)
                        sink(o.data, go); done += go
                        o.data.copyInto(o.data, 0, go, o.count); o.count -= go; scan -= go
                    }
                    if (m.id == 2 && done + o.count < size) for (i in scan + 1 until o.count) {
                        val op = o.data[i].toInt() and 255
                        if (op == 0xE8 || op == 0xE9) { carry = o.data.copyOfRange(i, o.count); o.count = i; break }
                    }
                }
                1 -> {
                    if (m.len == 0 || m.dist == 0) bad("bad mode")
                    while (o.count < m.len) { lz(bs, (m.len - o.count).toLong(), Int.MAX_VALUE, o); if (changed) { if (pending) bad("bad mode"); pending = true; if (o.count == 0) break } }
                    if (o.count == 0) { if (++idle > 1000) bad("no data"); continue }
                    for (i in 0 until o.count) { lastDelta = (o.data[i] + lastDelta) and 255; o.data[i] = lastDelta.toByte() }
                    val planeSize = m.len / m.dist; val mixed = AceOut()
                    for (p in 0 until planeSize) { var at = p; while (at < m.len) { mixed.add(o.data[at].toInt()); at += planeSize } }
                    o = mixed
                }
                in 3..6 -> { sound(bs, size - done, SOFT, o); pending = changed; learn(o.data, o.count) }
                7 -> { pic(bs, size - done, SOFT, o); pending = changed; learn(o.data, o.count) }
                else -> bad("unknown mode")
            }
            if (o.count == 0) { if (++idle > 1000) bad("no data") } else idle = 0
            if (done + o.count > size) bad("too much data")
            sink(o.data, o.count); done += o.count
        }
    }
    private companion object { const val WIN = 1 shl 23; const val WINMASK = (WIN - 1).toLong(); const val SOFT = 1 shl 20; val USES = arrayOf(intArrayOf(0, 0, 0, 0), intArrayOf(0, 1, 0, 1), intArrayOf(0, 1, 0, 2), intArrayOf(1, 0, 2, 0)) }
}

/** ACE's cipher: Blowfish in CBC mode, the key is made with a SHA-1 of their own. */
private class AceCipher(private val src: InputStream, password: String) : InputStream() {
    private val p = IntArray(18); private val s = IntArray(1024); private val block = ByteArray(8); private val plain = ByteArray(8)
    private var lastL = 0; private var lastR = 0; private var have = 0; private var l = 0; private var r = 0
    init {
        val pw = password.toByteArray().let { if (it.size > 50) it.copyOf(50) else it }; val buf = ByteArray(60)
        pw.copyInto(buf); buf[pw.size] = 0x80.toByte()
        val w = IntArray(80); for (i in 0..14) w[i] = u32(buf, i * 4).toInt()
        w[15] = pw.size shl 3
        for (i in 16..79) w[i] = w[i - 16] xor w[i - 14] xor w[i - 8] xor w[i - 3] // no rotation here, unlike the real SHA-1
        val h = intArrayOf(0x67452301, 0xEFCDAB89.toInt(), 0x98BADCFE.toInt(), 0x10325476, 0xC3D2E1F0.toInt())
        var a = h[0]; var b = h[1]; var c = h[2]; var d = h[3]; var e = h[4]
        for (i in 0..79) {
            val f: Int; val k: Int
            when (i / 20) { 0 -> { f = (b and c) or (b.inv() and d); k = 0x5A827999 } 1 -> { f = b xor c xor d; k = 0x6ED9EBA1 } 2 -> { f = (b and c) or (b and d) or (c and d); k = 0x8F1BBCDC.toInt() } else -> { f = b xor c xor d; k = 0xCA62C1D6.toInt() } }
            val t = a.rotateLeft(5) + f + e + w[i] + k; e = d; d = c; c = b.rotateLeft(30); b = a; a = t
        }
        val key = intArrayOf(a + h[0], b + h[1], c + h[2], d + h[3], e + h[4]); val table = Blowfish.table()
        for (i in 0..17) p[i] = table[i] xor key[i % 5]
        table.copyInto(s, 0, 18, 18 + 1024)
        for (i in 0..17 step 2) { encrypt(); p[i] = l; p[i + 1] = r }
        for (i in 0..1023 step 2) { encrypt(); s[i] = l; s[i + 1] = r }
    }
    private fun f(x: Int) = ((s[x ushr 24] + s[256 + ((x ushr 16) and 255)]) xor s[512 + ((x ushr 8) and 255)]) + s[768 + (x and 255)]
    private fun encrypt() { for (i in 0..15 step 2) { l = l xor p[i]; r = r xor f(l) xor p[i + 1]; l = l xor f(r) }; val t = l xor p[16]; l = r xor p[17]; r = t }
    private fun decrypt() { for (i in 16 downTo 2 step 2) { l = l xor p[i + 1]; r = r xor f(l) xor p[i]; l = l xor f(r) }; val t = l xor p[1]; l = r xor p[0]; r = t }
    override fun read(): Int { val b = ByteArray(1); return if (read(b, 0, 1) <= 0) -1 else b[0].toInt() and 255 }
    override fun read(b: ByteArray, off: Int, len: Int): Int {
        var got = 0
        while (got < len) {
            if (have == 0) {
                val n = src.fill(block); if (n == 0) break; if (n < 8) bad("odd size")
                val cl = u32(block, 0).toInt(); val cr = u32(block, 4).toInt(); l = cl; r = cr; decrypt()
                val x = l xor lastL; val y = r xor lastR
                for (k in 0..3) { plain[k] = (x ushr (8 * k)).toByte(); plain[4 + k] = (y ushr (8 * k)).toByte() }
                lastL = cl; lastR = cr; have = 8
            }
            val take = min(have, len - got); plain.copyInto(b, off + got, 8 - have, 8 - have + take); have -= take; got += take
        }
        return if (got == 0) -1 else got
    }
    override fun close() = src.close()
}

/** One file in an ACE archive, maybe spread over several volumes. */
class AceMember(val type: Int, val item: ArcItem) { val parts = mutableListOf<Triple<File, Long, Long>>(); var crc = 0 }

/** The structure of an ACE archive: .ace, .c00, .c01 … or a self-extracting .exe. */
class AceFile(file: File) {
    val members = mutableListOf<AceMember>(); var solid = false; private set; var multiVolume = false; private set; var comment = ""; private set; var incomplete = false; private set
    private var open: AceMember? = null; private var number = -1

    init {
        var volume = file
        while (readVolume(volume)) { volume = after(volume); if (!volume.exists()) { incomplete = true; break } }
        if (open != null) incomplete = true
    }
    private fun after(f: File): File {
        val n = Regex("""\.[cC](\d+)$""").find(f.name)?.groupValues?.get(1)?.toInt()?.plus(1) ?: 0; val base = f.name.substringBeforeLast('.')
        return sequenceOf("c", "C").map { File(f.parentFile, "$base.$it%02d".format(n)) }.let { s -> s.firstOrNull { it.exists() } ?: s.first() }
    }
    private fun readVolume(file: File): Boolean {
        val start = find(file); var wants = false
        if (start < 0) bad("no ACE header")
        RandomAccessFile(file, "r").use { s ->
            val length = s.length(); var at = start; val head = ByteArray(4)
            while (at + 4 <= length) {
                s.seek(at); s.readFully(head)
                val crc = u16(head, 0); val size = u16(head, 2)
                if (at + 4 + size > length || size < 3) { incomplete = true; break }
                val h = ByteArray(size); s.readFully(h); at += 4 + size
                if (sum(h, 0, size, -1) and 0xFFFF != crc) bad("bad header")
                try {
                    val type = h[0].toInt(); val flags = u16(h, 1); var add = 0L
                    if (flags and 1 != 0) add = if (flags and 4 != 0) i64(h, 3) else u32(h, 3)
                    if (add < 0 || at + add > length) { incomplete = true; add = max(0L, length - at) }
                    if (type == 0) {
                        val vol = h[13].toInt() and 255; var x = 26
                        if (flags and 2048 != 0) { multiVolume = true; wants = true; if (number >= 0 && vol != number + 1) bad("volumes do not match"); number = vol }
                        if (flags and 32768 != 0) solid = true
                        if (flags and 4096 != 0) x += 1 + (h[x].toInt() and 255)
                        if (flags and 2 != 0 && comment == "") { val n = u16(h, x); comment = words(small(h.copyOfRange(x + 2, min(size, x + 2 + n)))) }
                    } else if (type == 1 || type == 3) {
                        val packed: Long; val full: Long; var x: Int
                        if (type == 3) { packed = i64(h, 3); full = i64(h, 11); x = 19 } else { packed = u32(h, 3); full = u32(h, 7); x = 11 }
                        val time = u32(h, x); val attr = u32(h, x + 4).toInt(); val sum1 = u32(h, x + 8).toInt(); val method = h[x + 12].toInt(); x += 18
                        val n = u16(h, x); val name = h.copyOfRange(x + 2, min(size, x + 2 + n))
                        if (full < 0 || packed < 0) bad("bad header")
                        if (flags and 4096 == 0) {
                            if (open != null) bad("file goes on in a missing volume")
                            open = AceMember(method, ArcItem(safe(words(name)).ifEmpty { "file${members.size + 1}" }, (attr and 16) != 0, full, 0, dos(time), (flags and 16384) != 0, if (method == 0) "ACE store" else "ACE $method.0"))
                        }
                        open?.let { o ->
                            o.parts += Triple(file, at, add); o.item.packed += add
                            if (flags and 8192 == 0) { o.crc = sum1; members += o; open = null; wants = false } else wants = true
                        }
                    }
                    at += add
                } catch (e: IndexOutOfBoundsException) { bad("bad header") }
            }
        }
        // a last volume ends with a finished file; the next one is tried only if it is there
        if (open == null && multiVolume) wants = after(file).exists()
        return multiVolume && wants
    }

    /** Unpacks in order. "want" says where a file goes, null = not needed (solid archives still have to read it). */
    fun extract(w: Work, password: String, want: (AceMember) -> OutputStream?, after: (AceMember) -> Unit, failed: (AceMember, String) -> Unit) {
        val engine = AceEngine(); val total = max(1L, members.sumOf { it.item.size }); var done = 0L; var broken = false
        for (m in members) {
            if (m.item.isDir) { after(m); continue }
            val target = want(m)
            if (target == null && !solid) { done += m.item.size; w.report(done * 100.0 / total); continue }
            w.fileName = m.item.name; var ok = false; var why = ""
            try {
                if (broken) bad("solid archive damaged earlier")
                if (m.item.size > 0) {
                    var crc = -1
                    AceParts(m.parts).use { src ->
                        if (m.item.encrypted && password == "") bad("password")
                        engine.unpack(if (m.item.encrypted) AceCipher(src, password) else src, m.type, m.item.size) { b, n -> w.breathe(); crc = sum(b, 0, n, crc); target?.write(b, 0, n); done += n; w.report(done * 100.0 / total) }
                    }
                    if (crc != m.crc) bad("CRC")
                }
                ok = true
            } catch (e: AceException) { why = e.message ?: ""; if (solid) broken = true } catch (e: IndexOutOfBoundsException) { why = "damaged"; if (solid) broken = true } finally { target?.close() }
            if (!ok) failed(m, why) else if (target != null) after(m)
        }
    }

    private class AceParts(private val parts: List<Triple<File, Long, Long>>) : InputStream() {
        private var i = -1; private var left = 0L; private var s: RandomAccessFile? = null
        override fun read(): Int { val b = ByteArray(1); return if (read(b, 0, 1) <= 0) -1 else b[0].toInt() and 255 }
        override fun read(b: ByteArray, off: Int, len: Int): Int {
            while (left == 0L) { if (i + 1 >= parts.size) return -1; i++; s?.close(); s = RandomAccessFile(parts[i].first, "r").apply { seek(parts[i].second) }; left = parts[i].third }
            val n = s!!.read(b, off, min(len.toLong(), left).toInt())
            if (n <= 0) { left = 0; return read(b, off, len) }
            left -= n
            return n
        }
        override fun close() { s?.close() }
    }

    companion object {
        private val MAGIC = "**ACE**".toByteArray()
        private val TABLE = IntArray(256) { var c = it; repeat(8) { c = if (c and 1 == 1) (c ushr 1) xor 0xEDB88320.toInt() else c ushr 1 }; c }
        /** The usual CRC-32 without the last inversion. */
        private fun sum(b: ByteArray, from: Int, count: Int, start: Int): Int { var c = start; for (i in from until from + count) c = TABLE[(c xor b[i].toInt()) and 255] xor (c ushr 8); return c }

        /** Where the archive starts in the file, -1 = there is none. */
        fun find(file: File): Long {
            val buf = ByteArray(524288); val n = file.inputStream().use { it.fill(buf) }; var at = 7
            while (at + 7 <= n) {
                if (buf[at] == MAGIC[0] && MAGIC.indices.all { buf[at + it] == MAGIC[it] } && buf[at - 3].toInt() == 0) {
                    val size = u16(buf, at - 5)
                    if (size >= 26 && at - 3 + size <= n && (sum(buf, at - 3, size, -1) and 0xFFFF) == u16(buf, at - 7)) return (at - 7).toLong()
                }
                at++
            }
            return -1
        }
        /** New archives write UTF-8 or Windows' DOS code page; nobody says which. */
        private fun words(bytes: ByteArray): String {
            val end = bytes.indexOf(0); val b = if (end >= 0) bytes.copyOf(end) else bytes
            return try { Charsets.UTF_8.newDecoder().decode(java.nio.ByteBuffer.wrap(b)).toString() }
            catch (e: CharacterCodingException) { String(b, runCatching { Charset.forName(if (Lang.greek) "IBM737" else "IBM437") }.getOrDefault(Charsets.ISO_8859_1)) }
        }
        private fun dos(t: Long): Long = runCatching { GregorianCalendar((1980 + (t shr 25)).toInt(), ((t shr 21) and 15).toInt() - 1, ((t shr 16) and 31).toInt(), ((t shr 11) and 31).toInt(), ((t shr 5) and 63).toInt(), min(58L, (t and 31) * 2).toInt()).apply { set(Calendar.MILLISECOND, 0) }.timeInMillis }.getOrDefault(0)
        /** A name that can only lead into the chosen folder. */
        fun safe(name: String): String = name.split('\\', '/').map { p -> p.map { if (it < ' ' || it in ":*?\"<>|") '_' else it }.joinToString("").trimEnd(' ', '.').trimStart(' ') }.filter { it != "" }.joinToString("/")
        /** Comments have a small packer of their own. */
        private fun small(b: ByteArray): ByteArray = try {
            val bs = AceBits(ByteArrayInputStream(b.copyOf((b.size + 3) / 4 * 4))); val want = bs.read(15); val tree = AceTree.load(bs, 11, 284); val o = ArrayList<Byte>(); val seen = IntArray(512)
            while (o.size < want) {
                var from = 0
                if (o.size > 1) { val h = (o[o.size - 1].toInt() and 255) + (o[o.size - 2].toInt() and 255); from = seen[h]; seen[h] = o.size }
                val c = tree.read(bs)
                if (c < 256) o.add(c.toByte()) else for (i in 0..(c - 256 + 1)) o.add(o[from + i])
            }
            o.toByteArray()
        } catch (e: AceException) { ByteArray(0) } catch (e: IndexOutOfBoundsException) { ByteArray(0) }
    }
}
