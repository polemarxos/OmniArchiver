package com.polemarxos.omniarchiver.core

import org.brotli.dec.BrotliInputStream
import java.io.File
import java.io.FileInputStream
import java.io.IOException
import java.io.OutputStream
import java.text.SimpleDateFormat
import java.util.Locale
import java.util.TimeZone
import java.util.concurrent.CancellationException

/** An open archive of any kind. "file" is what the user chose; "work" what is read, a tar taken out of a .tar.gz for example. */
class Archive private constructor(val file: File, private val work: File, private val kind: Kind, val password: String, val items: List<ArcItem>, val type: String, val comment: String, private val temp: File?) : AutoCloseable {
    enum class Kind { SEVEN, OMNI, ACE, ZPAQ, SINGLE }

    val encrypted = items.any { it.encrypted }
    val size = items.sumOf { if (it.isDir) 0 else it.size }
    val count = items.count { !it.isDir }
    private val tops = items.map { it.path.substringBefore('/') }.distinct()

    override fun close() { temp?.deleteRecursively() }

    /**
     * Takes everything or the chosen ones out, next to each other in "dest". Written aside first, so a stopped job leaves nothing
     * behind; what has a name that exists already gets a new one. Returns what was made.
     */
    fun extract(w: Work, dest: File, chosen: List<ArcItem>? = null, inside: String = ""): File {
        w.stage = t("Αποσυμπίεση", "Extracting")
        if (!dest.isDirectory && !dest.mkdirs()) throw UserException(t("Δεν γίνεται γράψιμο στον φάκελο ", "Can't write to the folder ") + dest.path)
        val want = chosen?.let { c -> items.filter { i -> c.any { under(i.path, it.path) } } }
        val need = (want ?: items).sumOf { if (it.isDir) 0 else it.size }
        if (dest.usableSpace in 1 until need) throw UserException(t("Δεν χωράει: χρειάζονται ", "Not enough room: it needs ") + Fmt.size(need) + t(" και υπάρχουν ", " and there are ") + Fmt.size(dest.usableSpace) + ".")
        val stage = File(dest, ".omniarchiver-" + java.util.UUID.randomUUID().toString().take(8))
        try {
            if (!stage.mkdirs()) throw UserException(t("Το Android δεν επιτρέπει γράψιμο εκεί. Διάλεξε άλλον φάκελο.", "Android doesn't allow writing there. Choose another folder."))
            // the names were looked at when the archive was opened; the tools also keep to the folder by themselves
            unpack(w, stage, want, chosen)
            val root = if (inside == "") stage else File(stage, inside).takeIf { it.exists() } ?: stage
            val made = root.listFiles()?.toList().orEmpty()
            if (made.isEmpty()) return dest
            if (made.size == 1) return settle(made[0], dest)
            if (chosen != null) { made.forEach { settle(it, dest) }; return dest }
            val home = Names.free(dest, Names.safeBase(Names.base(file.name)), "")
            if (!root.renameTo(home)) throw UserException(t("Δεν γίνεται γράψιμο στον φάκελο ", "Can't write to the folder ") + dest.path)
            return home
        } finally { stage.deleteRecursively() }
    }

    private fun settle(f: File, dest: File): File {
        val dot = if (f.isDirectory) -1 else f.name.lastIndexOf('.')
        val to = if (dot > 0) Names.free(dest, f.name.take(dot), f.name.drop(dot)) else Names.free(dest, f.name, "")
        if (!f.renameTo(to)) throw UserException(t("Δεν γίνεται γράψιμο στον φάκελο ", "Can't write to the folder ") + dest.path)
        return to
    }

    private fun unpack(w: Work, to: File, want: List<ArcItem>?, chosen: List<ArcItem>?) {
        when (kind) {
            Kind.SEVEN -> {
                val list = chosen?.let { c -> File.createTempFile("list", ".txt", Tools.temp).apply { writeText(c.joinToString("\n") { it.path } + "\n") } }
                try { check7(w, Tools.seven(w, listOf("x", "-y", "-snl-", "-o${to.path}") + listOfNotNull(list?.let { "-i@${it.path}" }) + listOf("--", work.path), password)) } finally { list?.delete() }
            }
            Kind.OMNI -> OmniEngine.Archive(work.path, password).use { a -> damaged(a.extract(w, to.path, want)) }
            Kind.ACE -> ace(w, want) { File(to, it) }
            Kind.ZPAQ -> {
                val names = want?.filter { !it.isDir }?.map { zpaqNames[it.path] ?: it.path }
                for (part in names?.chunked(60) ?: listOf(null)) check(zpaq(w, listOf("x", work.path, "-force") + (part?.let { listOf("-only") + it } ?: emptyList()) + listOf("-to", to.path + "/"), password))
            }
            Kind.SINGLE -> if (work.isDirectory) (want ?: items).forEach { i -> val f = File(to, i.path); f.parentFile?.mkdirs(); File(work, i.path).copyTo(f) } else work.copyTo(File(to, items[0].path))
        }
    }
    private var zpaqNames: Map<String, String> = emptyMap()

    fun test(w: Work) {
        w.stage = t("Έλεγχος", "Testing")
        when (kind) {
            Kind.SEVEN -> check7(w, Tools.seven(w, listOf("t", "--", work.path), password))
            Kind.OMNI -> OmniEngine.Archive(work.path, password).use { a -> damaged(a.extract(w, "")) }
            Kind.ACE -> ace(w, null, null)
            Kind.ZPAQ -> check(zpaq(w, listOf("x", work.path, "-test"), password))
            Kind.SINGLE -> {}
        }
    }

    private fun ace(w: Work, want: List<ArcItem>?, place: ((String) -> File)?) {
        val pick = want?.map { it.path }?.toHashSet(); val bad = mutableListOf<String>()
        val a = openAce(work)
        a.extract(w, password, { m ->
            if (pick != null && m.item.path !in pick) null
            else if (place == null) Nowhere else { val f = place(m.item.path); f.parentFile?.mkdirs(); f.outputStream().buffered(1 shl 17) }
        }, { m -> if (place != null && (pick == null || m.item.path in pick)) { val f = place(m.item.path); if (m.item.isDir) f.mkdirs() else if (m.item.modified > 0) f.setLastModified(m.item.modified) } },
        { m, _ -> if (pick == null || m.item.path in pick) { bad += m.item.path; place?.invoke(m.item.path)?.delete() } })
        damaged(bad)
    }
    private object Nowhere : OutputStream() { override fun write(b: Int) {} ; override fun write(b: ByteArray, off: Int, len: Int) {} }

    companion object {
        fun under(path: String, folder: String) = path == folder || path.startsWith("$folder/")

        private fun check(r: ToolRun) { if (r.badPassword) throw WrongPassword(); if (r.code > 1) throw UserException(Tools.explain(r)) }
        private fun check7(w: Work, r: ToolRun) {
            if (r.code == 0) return
            if (r.badPassword) throw WrongPassword()
            val bad = Regex("""ERROR: (?:CRC Failed|Data Error|Headers Error|Unsupported Method|Unexpected end of data)[^:\r\n]*: ([^\r\n]+)""").findAll(r.output).map { it.groupValues[1] }.distinct().toList()
            if (bad.isNotEmpty()) throw UserException(Tools.explain(r) + "\n" + t("Χαλασμένα: ", "Damaged: ") + bad.take(4).joinToString() + if (bad.size > 4) "…" else "")
            check(r)
            w.warnings += t("Το 7-Zip έδωσε μια προειδοποίηση, αλλά τα αρχεία βγήκαν.", "7-Zip gave a warning, but the files are there.")
        }
        private fun damaged(bad: List<String>) { if (bad.isNotEmpty()) throw UserException(t("Το αρχείο είναι χαλασμένο. Δοκίμασε να το ξανακατεβάσεις.", "The archive is damaged. Try to download it again.") + "\n" + t("Χαλασμένα: ", "Damaged: ") + bad.take(4).joinToString() + if (bad.size > 4) "…" else "") }
        private fun openAce(f: File) = try { AceFile(f) } catch (e: AceException) { throw UserException(t("Δεν είναι αρχείο ACE ή είναι χαλασμένο.", "This is not an ACE archive, or it is damaged.")) }
        private fun zpaq(w: Work, args: List<String>, password: String): ToolRun {
            val r = Tools.launch(w, Tools.tool("zpaq"), args + if (password == "") emptyList() else listOf("-key", password))
            if (r.code != 0 && (r.output.contains("password incorrect") || r.output.contains("contains no data"))) throw WrongPassword()
            return r
        }

        /** password "" = none yet; throws WrongPassword when one is needed or this one is wrong. */
        fun open(w: Work, chosen: File, password: String = ""): Archive {
            w.stage = t("Άνοιγμα", "Opening")
            val f = Names.first(chosen.absoluteFile); val low = f.name.lowercase()
            if (!f.canRead()) throw UserException(t("Το αρχείο δεν διαβάζεται.", "The file can't be read."))
            val head = ByteArray(8).also { b -> FileInputStream(f).use { it.read(b) } }; val start = String(head, Charsets.ISO_8859_1)
            if (start.startsWith("OMNI") || low.endsWith(".omni")) return OmniEngine.Archive(f.path, password).use { Archive(f, f, Kind.OMNI, password, sane(it.items), ".omni", it.comment, null) }
            if (low.endsWith(".ace") || (low.endsWith(".exe") && AceFile.find(f) >= 0)) {
                val a = openAce(f); if (a.incomplete) w.warnings += t("Το αρχείο ACE δεν είναι ολόκληρο: λείπει κομμάτι του (.c00, .c01…).", "The ACE archive is not complete: a piece is missing (.c00, .c01…).")
                val items = a.members.map { it.item }; val made = Archive(f, f, Kind.ACE, password, items, "ACE", a.comment, null)
                if (made.encrypted) tryAce(w, a, password)
                return made
            }
            if (start.startsWith("7kSt") || start.startsWith("zPQ") || low.endsWith(".zpaq")) return openZpaq(w, f, password, start)
            val single = listOf(".lpaq8", ".paq8o", ".br", ".tbr").firstOrNull { low.endsWith(it) } ?: if (start.startsWith("paq8o -")) ".paq8o" else if (start.startsWith("pQ8")) ".lpaq8" else null
            if (single != null) return openSingle(w, f, single)
            val run = list(w, f, password); val a = parse(run.output, f.name)
            if (Names.isPackedTar(low) || (a.items.size == 1 && a.items[0].path.endsWith(".tar", true) && a.type in listOf("gzip", "bzip2", "xz", "zstd", "lzma", "Z", "lzip"))) {
                val dir = Tools.newTemp()
                try {
                    check7(w, Tools.seven(w, listOf("x", "-y", "-o${dir.path}", "--", f.path), password))
                    val tar = dir.walk().firstOrNull { it.isFile } ?: throw UserException(t("Το αρχείο είναι άδειο.", "The archive is empty."))
                    val inner = runCatching { parse(list(w, tar, "").output, tar.name) }.getOrElse { if (it is CancellationException) throw it; null }
                    if (inner != null) return Archive(f, tar, Kind.SEVEN, "", sane(inner.items), "TAR (" + a.type + ")", "", dir)
                    return Archive(f, tar, Kind.SINGLE, "", listOf(ArcItem(tar.name, false, tar.length(), f.length(), tar.lastModified(), false)), a.type, "", dir)
                } catch (e: Throwable) { dir.deleteRecursively(); throw e }
            }
            val made = Archive(f, f, Kind.SEVEN, password, sane(a.items), a.type, a.comment, null)
            if (made.encrypted) {
                val small = made.items.filter { it.encrypted && !it.isDir }.let { l -> l.filter { it.size > 0 }.minByOrNull { it.size } ?: l.first() }
                val l = File.createTempFile("list", ".txt", Tools.temp).apply { writeText(small.path + "\n") }
                val quiet = Work(); val stage = w.stage
                try { if (password == "" || w.during({ quiet.cancel() }, {}) { Tools.seven(quiet, listOf("t", "-i@${l.path}", "--", f.path), password) }.badPassword) throw WrongPassword() } finally { l.delete(); w.stage = stage }
            }
            return made
        }
        private fun tryAce(w: Work, a: AceFile, password: String) {
            if (password == "") throw WrongPassword()
            val small = a.members.filter { it.item.encrypted && it.item.size > 0 }.minByOrNull { it.item.size } ?: return
            if (a.solid && small.item.size > 50_000_000) return
            var ok = true
            a.extract(w, password, { if (it === small) Nowhere else null }, {}, { m, _ -> if (m === small) ok = false })
            if (!ok) throw WrongPassword()
        }

        private fun openZpaq(w: Work, f: File, password: String, start: String): Archive {
            if (password == "" && start.take(4) != "7kSt" && !start.startsWith("zPQ")) throw WrongPassword()
            val r = zpaq(w, listOf("l", f.path), password); val real = HashMap<String, String>(); val items = mutableListOf<ArcItem>()
            val row = Regex("""^- (\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)\s+(\d+) (.{5,}?) (.+)$"""); val time = SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.ROOT).apply { timeZone = TimeZone.getTimeZone("UTC") }
            for (l in r.output.lines()) {
                val m = row.find(l.trimEnd()) ?: continue; val name = m.groupValues[4].trim(); val path = name.trimEnd('/').replace(":/", "/").trimStart('/')
                if (path == "") continue
                real[path] = name.trimEnd('/')
                items += ArcItem(path, name.endsWith("/"), if (name.endsWith("/")) 0 else m.groupValues[2].toLong(), -1, runCatching { time.parse(m.groupValues[1])!!.time }.getOrDefault(0), password != "", "ZPAQ")
            }
            if (r.code != 0 && items.isEmpty()) throw UserException(t("Το αρχείο είναι χαλασμένο ή δεν υποστηρίζεται.", "The archive is damaged or not supported."))
            return Archive(f, f, Kind.ZPAQ, password, sane(items), "ZPAQ", "", null).apply { zpaqNames = real }
        }

        /** One packed file, often a tar: it is unpacked to a temporary place first. */
        private fun openSingle(w: Work, f: File, end: String): Archive {
            w.stage = t("Ξεπακετάρεται", "Unpacking"); val dir = Tools.newTemp()
            try {
                val name = if (f.name.lowercase().endsWith(".tbr")) f.name.dropLast(4) + ".tar" else if (f.name.lowercase().endsWith(end)) f.name.dropLast(end.length) else f.name + ".out"
                val out = File(dir, name)
                when (end) {
                    ".lpaq8" -> { val full = FileInputStream(f).use { s -> val b = ByteArray(8); s.read(b); ((b[4].toLong() and 255) shl 24) or ((b[5].toLong() and 255) shl 16) or ((b[6].toLong() and 255) shl 8) or (b[7].toLong() and 255) }
                        val r = Tools.launch(w, Tools.tool("lpaq8"), listOf("d", f.path, out.path)) { if (full > 0) out.length() * 100.0 / full else -1.0 }
                        if (r.code != 0 || !out.exists() || (full > 0 && out.length() != full)) throw UserException(t("Το αρχείο είναι χαλασμένο ή δεν υποστηρίζεται.", "The archive is damaged or not supported.")) }
                    ".paq8o" -> { // the program decides by the ending what it does; the archive names the file inside
                        val full = FileInputStream(f).use { s -> val b = ByteArray(4096); val n = s.read(b); Regex("""\n(\d+)\t""").findAll(String(b, 0, maxOf(n, 0), Charsets.ISO_8859_1).substringBefore('\u001a')).sumOf { it.groupValues[1].toLong() } }
                        val home = File(dir, "x").apply { mkdirs() }
                        val r = Tools.launch(w, Tools.tool("paq8o"), listOf("-d", f.path, home.path)) { if (full > 0) home.walk().filter { it.isFile }.sumOf { it.length() } * 100.0 / full else -1.0 }
                        val got = home.walk().filter { it.isFile }.toList()
                        if (r.code != 0 || got.isEmpty() || got.sumOf { it.length() } != full) throw UserException(t("Το αρχείο είναι χαλασμένο ή δεν υποστηρίζεται.", "The archive is damaged or not supported."))
                        if (got.size > 1) return Archive(f, home, Kind.SINGLE, "", sane(got.map { ArcItem(it.relativeTo(home).path, false, it.length(), -1, 0, false) }), "PAQ8O", "", dir)
                        got[0].renameTo(out)
                    }
                    else -> try {
                        val s = FileInputStream(f); val n = f.length().coerceAtLeast(1)
                        s.use { BrotliInputStream(s, 1 shl 16).use { z -> out.outputStream().use { o -> val b = ByteArray(1 shl 16); while (true) { w.breathe(); val k = z.read(b); if (k < 0) break; o.write(b, 0, k); w.report(s.channel.position() * 100.0 / n) } } } }
                    } catch (e: IOException) { throw UserException(t("Το αρχείο είναι χαλασμένο.", "The archive is damaged.")) }
                }
                if (out.name.endsWith(".tar", true)) { val r = list(w, out, ""); return Archive(f, out, Kind.SEVEN, "", sane(parse(r.output, out.name).items), "TAR (" + end.drop(1).uppercase() + ")", "", dir) }
                return Archive(f, out, Kind.SINGLE, "", listOf(ArcItem(out.name, false, out.length(), f.length(), f.lastModified(), false)), end.drop(1).uppercase(), "", dir)
            } catch (e: Throwable) { dir.deleteRecursively(); throw e }
        }

        private fun list(w: Work, f: File, password: String): ToolRun {
            val r = Tools.seven(w, listOf("l", "-slt", "--", f.path), password)
            if (r.badPassword) throw WrongPassword()
            if (r.code > 1 && !r.output.contains("\n----------")) throw UserException(Tools.explain(r))
            return r
        }

        /** Names that lead out of the folder are refused before anything runs. */
        private fun sane(items: List<ArcItem>): List<ArcItem> {
            items.firstOrNull { it.path.startsWith("/") || it.path.split('/').any { p -> p == ".." } }?.let { throw UserException(t("Το αρχείο θέλει να γράψει έξω από τον φάκελο που διάλεξες, και αυτό δεν είναι ασφαλές: ", "The archive wants to write outside the folder you chose, which is not safe: ") + it.path) }
            return items
        }

        internal class Listing(val items: List<ArcItem>, val type: String, val comment: String)
        internal fun parse(text: String, fileName: String): Listing {
            val lines = text.split('\n').map { it.trimEnd('\r') }; var body = lines.indexOfFirst { it.startsWith("----------") }; if (body < 0) body = lines.size
            var type = ""; var comment = ""; var i = 0
            while (i < body) {
                val s = lines[i]
                if (s.startsWith("Comment =")) { comment = s.drop(9).trim(); if (comment == "" && i + 1 < body && lines[i + 1] == "{") { val end = (i + 2 until body).firstOrNull { lines[it] == "}" }; if (end != null) { comment = lines.subList(i + 2, end).joinToString("\n"); i = end } } }
                else if (s.startsWith("Type = ") && s != "Type = Split") type = s.drop(7)
                i++
            }
            val time = SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.ROOT); val items = mutableListOf<ArcItem>(); var m = HashMap<String, String>()
            fun put() {
                if (m.isEmpty()) return
                var p = m["Path"] ?: Names.base(fileName); while (p.startsWith("./")) p = p.drop(2); p = p.trim('/').let { if (m["Path"]?.startsWith("/") == true) "/$it" else it }.trimStart('/')
                if (p != "" && p != ".") items += ArcItem(p, m["Folder"] == "+" || m["Attributes"]?.startsWith("D") == true, m["Size"]?.toLongOrNull() ?: 0, m["Packed Size"]?.toLongOrNull() ?: -1, m["Modified"]?.take(19)?.let { runCatching { time.parse(it)?.time }.getOrNull() } ?: 0, m["Encrypted"] == "+", m["Method"] ?: "")
                m = HashMap()
            }
            for (k in body + 1 until lines.size) {
                if (lines[k] == "") { put(); continue }
                val e = lines[k].indexOf(" = "); if (e > 0) m.putIfAbsent(lines[k].take(e), lines[k].drop(e + 3)) else if (lines[k].endsWith(" =")) m.putIfAbsent(lines[k].dropLast(2), "")
            }
            put()
            return Listing(items, type, comment)
        }
    }
}

object Fmt {
    fun size(n: Long): String {
        if (n < 1024) return "$n B"
        var v = n.toDouble(); var i = -1; while (v >= 1024 && i < 3) { v /= 1024; i++ }
        return String.format(if (Lang.greek) Locale("el") else Locale.ENGLISH, if (v < 10) "%.1f %s" else "%.0f %s", v, listOf("KB", "MB", "GB", "TB")[i])
    }
    fun time(s: Double): String { val n = s.toLong().coerceAtLeast(1); return when { n < 60 -> "$n " + t("δευτ.", "sec"); n < 3600 -> "${n / 60}:%02d ".format(n % 60) + t("λεπτά", "min"); else -> "${n / 3600}:%02d ".format(n % 3600 / 60) + t("ώρες", "hours") } }
    fun clock(s: Double): String { val n = s.toLong(); return if (n >= 3600) "%d:%02d:%02d".format(n / 3600, n % 3600 / 60, n % 60) else "%d:%02d".format(n / 60, n % 60) }
    fun things(n: Int) = "$n " + t("επιλογές", "items")
    fun files(n: Int) = "$n " + if (n == 1) t("αρχείο", "file") else t("αρχεία", "files")
}
