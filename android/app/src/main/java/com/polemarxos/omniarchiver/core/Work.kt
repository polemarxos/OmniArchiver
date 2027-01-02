package com.polemarxos.omniarchiver.core

import java.io.File
import java.util.concurrent.CancellationException
import kotlin.math.exp
import kotlin.math.max
import kotlin.math.min

object Lang {
    @Volatile var greek = false
    fun t(el: String, en: String) = if (greek) el else en
}
fun t(el: String, en: String) = Lang.t(el, en)

/** A problem explained in words the user can act on. */
open class UserException(message: String) : Exception(message)
class WrongPassword : UserException(t("Λάθος κωδικός.", "Wrong password."))

/** modified: milliseconds, 0 = not known. Paths have "/" between folders. */
class ArcItem(val path: String, val isDir: Boolean, val size: Long, var packed: Long, val modified: Long, val encrypted: Boolean, val method: String = "", val index: Int = -1) {
    val name get() = path.substringAfterLast('/')
}

/** Seconds left by the speed of the last while. */
class TimeLeft {
    private val seen = ArrayDeque<Pair<Double, Double>>(); private var shown = -1.0; private var last = 0.0; private var moved = 0.0; private var at = -1.0
    /** -1 = not known. known = what the work itself says, or -1. */
    fun ask(now: Double, percent: Double, known: Double): Double {
        if (percent < 0) return -1.0
        if (kotlin.math.abs(percent - at) > 0.05) { at = percent; moved = now }
        if (seen.isNotEmpty() && percent < seen.last().second - 0.01) { seen.clear(); shown = -1.0 }
        if (seen.isEmpty() || now - seen.last().first >= 0.4) seen.addLast(now to percent)
        while (seen.size > 2 && seen[1].first <= now - max(15.0, now / 3)) seen.removeFirst()
        val (t0, p0) = seen.first(); var left = known
        if (known < 0 && shown >= 0 && now - moved > max(3.0, shown * 2)) return -1.0
        if (known < 0) {
            if (now - t0 < 2 || percent - p0 < 0.3) { if (shown >= 0) { shown = max(1.0, shown - (now - last)); last = now }; return shown }
            left = (now - t0) * (100 - percent) / (percent - p0)
        }
        if (shown < 0) shown = left else {
            val d = max(0.0, now - last); shown = max(0.0, shown - d)
            shown += (left - shown) * (1 - exp(-d / if (known >= 0) 0.5 else (left * 0.06).coerceIn(1.0, 5.0)))
        }
        last = now
        return shown
    }
}

/** One running job: progress, pause and cancel. The screen looks at the values a few times a second. */
class Work {
    private val lock = Object(); private val processes = mutableListOf<Process>()
    @Volatile var cancelled = false; private set
    @Volatile var paused = false; private set
    @Volatile var percent = -1.0; private set
    /** Seconds left, when whoever does the work knows it. */
    @Volatile var left = -1.0
    @Volatile var stage = ""
    @Volatile var fileName = ""
    val warnings = mutableListOf<String>()
    private val stops = mutableListOf<() -> Unit>(); private val pauses = mutableListOf<(Boolean) -> Unit>()
    private var from = 0.0; private var span = 100.0

    fun part(a: Double, b: Double) { from = a; span = b - a; left = -1.0 }
    fun report(p: Double) { percent = if (p < 0) -1.0 else from + span * min(100.0, p) / 100 }
    /** Called between pieces by the parts that run inside this program. */
    fun breathe() {
        if (paused) synchronized(lock) { while (paused && !cancelled) lock.wait() }
        if (cancelled) throw CancellationException()
    }
    fun cancel() {
        synchronized(lock) { cancelled = true; paused = false; lock.notifyAll(); processes.forEach { signal(it, "CONT"); it.destroyForcibly() }; stops.toList() }.forEach { it() }
    }
    fun pause(on: Boolean) {
        synchronized(lock) { if (paused == on || cancelled) return; paused = on; lock.notifyAll(); processes.forEach { signal(it, if (on) "STOP" else "CONT") }; pauses.toList() }.forEach { it(on) }
    }
    fun <R> during(stop: () -> Unit, pausing: (Boolean) -> Unit, body: () -> R): R {
        synchronized(lock) { stops += stop; pauses += pausing }
        if (cancelled) stop()
        if (paused) pausing(true)
        try { return body() } finally { synchronized(lock) { stops -= stop; pauses -= pausing } }
    }
    internal fun add(p: Process) = synchronized(lock) { processes += p; if (cancelled) p.destroyForcibly() else if (paused) signal(p, "STOP"); Unit }
    internal fun remove(p: Process) = synchronized(lock) { processes -= p; Unit }

    private fun signal(p: Process, name: String) { runCatching { Runtime.getRuntime().exec(arrayOf("kill", "-$name", Regex("""pid=(\d+)""").find(p.toString())!!.groupValues[1])).waitFor() } }
}

object Names {
    private val tarEnds = listOf(".tar.gz", ".tgz", ".tpz", ".tar.bz2", ".tbz2", ".tbz", ".tar.xz", ".txz", ".tar.zst", ".tzst", ".tar.lzma", ".tlz", ".tar.z", ".taz", ".tar.lz", ".tar.lpaq8", ".tar.paq8o", ".tar.br", ".tbr", ".cpgz")
    private val known = (".omni .ace .zpaq .paq8o .lpaq8 .zip .7z .rar .zipx .cbz .cbr .cb7 .cbt .tar .gz .tgz .tpz .bz2 .bz .tbz .tbz2 .xz .txz .zst .tzst .lzma .tlz .lz .z .taz .br .tbr " +
        ".arj .cab .cpio .cpgz .lzh .lha .wim .swm .esd .iso .udf .img .dmg .hfs .vhd .vhdx .vmdk .vdi .qcow2 .squashfs .deb .rpm .xar .pkg .ar .msi .chm .jar .war .ear .apk .xapk .apks .apkm .aab .ipa .appx .msix .nupkg .whl .crx .xpi .snap .001 .r00").split(" ").toHashSet()
    fun isArchive(name: String) = known.contains("." + name.substringAfterLast('.', "").lowercase()) || Regex("""\.\d{3}$""").containsMatchIn(name)
    fun isPackedTar(name: String) = tarEnds.any { name.lowercase().endsWith(it) }
    /** The name without the ending(s) of the archive. */
    fun base(name: String): String {
        val low = name.lowercase()
        (tarEnds + ".tar").firstOrNull { low.endsWith(it) && name.length > it.length }?.let { return name.dropLast(it.length) }
        var n = name
        if (Regex("""\.\d{3}$""").containsMatchIn(n)) n = n.dropLast(4)
        n = n.replace(Regex("""\.part\d+\.rar$""", RegexOption.IGNORE_CASE), ".rar")
        return if (n.lastIndexOf('.') > 0 && isArchive(n)) n.substringBeforeLast('.') else if (n != name) n else n.substringBeforeLast('.', n)
    }
    /** The first piece of a split archive. */
    fun first(f: File): File {
        val n = f.name
        val one = when {
            Regex("""\.\d{3}$""").containsMatchIn(n) -> n.dropLast(3) + "001"
            Regex("""\.part\d+\.rar$""", RegexOption.IGNORE_CASE).containsMatchIn(n) -> Regex("""(\.part)(\d+)(\.rar)$""", RegexOption.IGNORE_CASE).replace(n) { it.groupValues[1] + "1".padStart(it.groupValues[2].length, '0') + it.groupValues[3] }
            Regex("""\.r\d\d$""", RegexOption.IGNORE_CASE).containsMatchIn(n) -> n.dropLast(4) + ".rar"
            Regex("""\.z\d\d$""", RegexOption.IGNORE_CASE).containsMatchIn(n) -> n.dropLast(4) + ".zip"
            Regex("""\.c\d\d$""", RegexOption.IGNORE_CASE).containsMatchIn(n) -> n.dropLast(4) + ".ace"
            else -> n
        }
        return File(f.parentFile, one).takeIf { it.exists() } ?: f
    }
    /** A name that is not taken yet: "a.zip", "a (2).zip" … */
    fun free(dir: File, base: String, ending: String): File {
        var f = File(dir, base + ending); var i = 2
        while (f.exists()) f = File(dir, "$base (${i++})$ending")
        return f
    }
    fun safeBase(s: String) = s.map { if (it < ' ' || it in "/\\:*?\"<>|") '_' else it }.joinToString("").trim().trimEnd('.').ifEmpty { "archive" }
}
