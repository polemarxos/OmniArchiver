package com.polemarxos.omniarchiver.core

import java.io.File
import java.io.InputStream
import java.util.concurrent.CancellationException

class ToolRun(val code: Int, val output: String) {
    val badPassword get() = code != 0 && (output.contains("Wrong password") || output.contains("Enter password") || output.contains("password is incorrect") || output.contains("password incorrect"))
}

/** Runs the helper programs (7-Zip, zpaq, lpaq8, paq8o) and reads their answers, which are always in English. */
object Tools {
    /** The folder with lib7zz.so, libzpaq.so …: programs under the only names that Android installs next to an app. */
    lateinit var dir: File
    lateinit var temp: File
    var threads = Runtime.getRuntime().availableProcessors()

    fun tool(name: String) = File(dir, "lib$name.so")
    fun newTemp(): File = File(temp, "t" + java.util.UUID.randomUUID().toString().take(8)).apply { mkdirs() }

    fun seven(w: Work, args: List<String>, password: String = "", toFile: File? = null): ToolRun {
        if (password.contains('"')) throw UserException(t("Ο κωδικός δεν μπορεί να έχει διπλά εισαγωγικά (\").", "The password can't contain double quotes (\")."))
        val all = args.toMutableList()
        // when reading always a password: without one 7-Zip would wait for an answer at a screen that does not exist
        if (password != "" || args[0] != "a") all.add(1, "-p$password")
        all.addAll(1, listOf("-sccUTF-8", "-scsUTF-8", "-spd", if (toFile == null) "-bsp1" else "-bsp2"))
        return launch(w, tool("7zz"), all, toFile = toFile)
    }

    fun launch(w: Work, program: File, args: List<String>, cwd: File = temp, toFile: File? = null, watch: (() -> Double)? = null): ToolRun {
        w.breathe()
        val b = ProcessBuilder(listOf(program.path) + args).directory(cwd)
        b.environment()["TMPDIR"] = temp.path; b.environment()["HOME"] = temp.path
        if (toFile != null) b.redirectOutput(toFile)
        val p = b.start()
        w.add(p)
        try {
            p.outputStream.close()
            val err = StringBuilder(); val out = StringBuilder()
            val other = Thread { if (toFile == null) runCatching { err.append(p.errorStream.readBytes().decodeToString()) } else runCatching { read(p.errorStream, w, err) } }.apply { start() }
            val eyes = watch?.let { look -> Thread { runCatching { while (true) { Thread.sleep(200); val x = look(); if (x > 0) w.report(x.coerceAtMost(99.9)) } } }.apply { isDaemon = true; start() } }
            if (toFile == null) runCatching { read(p.inputStream, w, out) }
            val code = p.waitFor(); other.join(); eyes?.interrupt()
            if (w.cancelled) throw CancellationException()
            return ToolRun(code, "$out\n$err")
        } finally { p.destroyForcibly(); w.remove(p) }
    }

    private val progress = Regex("""^\s*(\d{1,3})%(?:\s+\d+)?(?:\s+[-+UTDR=.]\s+(.+?))?\s*$""")
    private val zpaq = Regex("""^\s*(\d{1,3}(?:\.\d+)?)%\s+\d+:\d\d:\d\d.*$""")
    private val scan = Regex("""^\s*(\d+)M\s+(?:(\d+)\s+)?Scan\b.*$""")

    /** 7-Zip rewrites one line with backspaces; every piece like " 42% 3 + name" is a progress report, the rest is text. */
    private fun read(s: InputStream, w: Work, text: StringBuilder) {
        val r = s.reader(Charsets.UTF_8); val buf = CharArray(8192); val line = StringBuilder()
        fun piece(x: String): Boolean {
            if (x.length > 3000) return false
            (progress.find(x) ?: zpaq.find(x))?.let { m -> w.report(m.groupValues[1].toDouble()); m.groupValues.getOrNull(2)?.takeIf { it != "" }?.let { w.fileName = it }; return true }
            return scan.matches(x)
        }
        fun flush() { if (line.isEmpty()) return; val x = line.toString(); line.clear(); if (!piece(x)) text.append(x) }
        while (true) {
            val n = r.read(buf); if (n < 0) break
            for (i in 0 until n) when (val c = buf[i]) { '\b', '\r' -> flush(); '\n' -> { flush(); text.append('\n') } else -> line.append(c) }
            // 7-Zip waits between reports, so what has arrived is shown at once
            if (line.length in 1..600) progress.find(line)?.let { m -> w.report(m.groupValues[1].toDouble()); if (m.groupValues[2] != "") w.fileName = m.groupValues[2] }
        }
        flush()
    }

    fun explain(r: ToolRun): String {
        val o = r.output
        fun has(s: String) = o.contains(s, true)
        return when {
            r.badPassword -> t("Λάθος κωδικός.", "Wrong password.")
            has("Missing volume") || has("Unexpected end of archive") -> t("Το αρχείο δεν είναι ολόκληρο: λείπει κομμάτι του ή δεν κατέβηκε μέχρι το τέλος.", "The archive is not complete: a piece is missing or the download stopped early.")
            has("No space left") || has("not enough space") -> t("Γέμισε ο χώρος του κινητού.", "The phone's storage is full.")
            has("Unsupported Method") -> t("Το αρχείο έχει μέθοδο συμπίεσης που δεν υποστηρίζεται.", "The archive uses a compression method that is not supported.")
            has("CRC Failed") || has("Data Error") || has("Headers Error") -> t("Το αρχείο είναι χαλασμένο. Δοκίμασε να το ξανακατεβάσεις.", "The archive is damaged. Try to download it again.")
            has("Cannot open the file as") || has("Can not open the file as") -> t("Δεν είναι συμπιεσμένο αρχείο ή είναι χαλασμένο.", "This is not an archive, or it is damaged.")
            has("Permission denied") || has("Operation not permitted") -> t("Το Android δεν επιτρέπει γράψιμο εκεί. Διάλεξε άλλον φάκελο.", "Android doesn't allow writing there. Choose another folder.")
            r.code == 8 || has("Can't allocate required memory") || r.code == 137 -> t("Δεν έφτασε η μνήμη. Κλείσε άλλες εφαρμογές ή διάλεξε μικρότερη συμπίεση.", "Not enough memory. Close other apps or choose a lower compression.")
            else -> o.lines().map { it.trim() }.firstOrNull { it.startsWith("ERROR: ") && it.length > 7 }?.drop(7) ?: (t("Το πρόγραμμα σταμάτησε με κωδικό ", "The program stopped with code ") + r.code + ".")
        }
    }
}
