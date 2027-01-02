package com.polemarxos.omniarchiver.core

/** OmniArchiver's own engine for .omni (libomni.so). Text goes through as UTF-8. */
object OmniEngine {
    const val VERSION = "0.8.0"
    /** How fast this phone was in earlier jobs; the app keeps the text between its runs. */
    @Volatile var speeds = ""
    var onSpeeds: () -> Unit = {}
    private var ready = false
    /** For the tests on a PC. */
    var path: String? = null

    @Synchronized private fun load() { if (ready) return; path?.let { System.load(it) } ?: System.loadLibrary("omni"); ready = true }

    private external fun open(path: ByteArray, password: ByteArray, error: Array<ByteArray?>): Long
    private external fun close(h: Long)
    private external fun count(h: Long): Int
    private external fun info(h: Long): IntArray
    private external fun item(h: Long, i: Int, numbers: LongArray): ByteArray?
    private external fun comment(h: Long): ByteArray
    private external fun job(): Long
    private external fun jobFree(j: Long)
    private external fun stop(j: Long)
    private external fun pause(j: Long, on: Boolean)
    private external fun phase(j: Long): Int
    private external fun remaining(j: Long): Double
    private external fun progress(j: Long, numbers: LongArray): ByteArray
    private external fun result(j: Long): Array<ByteArray>
    private external fun learned(j: Long): ByteArray
    private external fun teach(j: Long, text: ByteArray)
    private external fun write(j: Long, target: ByteArray, old: Long, keep: ByteArray?, files: ByteArray, level: Int, solid: Int, recovery: Int, threads: Int, password: ByteArray, comment: ByteArray): Int
    private external fun extract(j: Long, h: Long, which: IntArray?, folder: ByteArray, strip: ByteArray, existing: Int, threads: Int): Int
    private external fun repair(j: Long, damaged: ByteArray, target: ByteArray): Long

    private fun explain(code: String): Exception = if (code == "password") WrongPassword() else UserException(when (code) {
        "damaged" -> t("Το αρχείο είναι χαλασμένο.", "The archive is damaged.")
        "notours" -> t("Δεν είναι αρχείο .omni.", "This is not an .omni archive.")
        "newer" -> t("Φτιάχτηκε με νεότερη έκδοση του OmniArchiver. Κάνε πρώτα ενημέρωση.", "It was made with a newer OmniArchiver. Update the app first.")
        "old" -> t("Φτιάχτηκε με παλιά δοκιμαστική μορφή .omni, που δεν ανοίγει πια.", "It was made with an old experimental .omni format that can't be opened any more.")
        "open" -> t("Το αρχείο δεν διαβάζεται.", "The file can't be read.")
        "memory" -> t("Δεν έφτασε η μνήμη. Κλείσε άλλες εφαρμογές ή διάλεξε μικρότερη συμπίεση.", "Not enough memory. Close other apps or choose a lower compression.")
        "write" -> t("Το γράψιμο σταμάτησε. Μάλλον γέμισε ο χώρος.", "Writing stopped. The storage is probably full.")
        "create" -> t("Δεν γίνεται να γραφτεί αρχείο εκεί. Διάλεξε άλλον φάκελο.", "A file can't be written there. Choose another folder.")
        "norecord" -> t("Δεν έχει δεδομένα επισκευής, οπότε δεν επισκευάζεται.", "It has no recovery record, so it can't be repaired.")
        "toomuch" -> t("Η ζημιά είναι μεγαλύτερη από όσο διορθώνουν τα δεδομένα επισκευής.", "The damage is more than the recovery record can repair.")
        else -> t("Η μηχανή .omni σταμάτησε: ", "The .omni engine stopped: ") + code
    })

    /** One call of the engine with progress, pause and cancel. Returns the files with a problem. */
    private fun run(w: Work, body: (Long) -> Boolean): List<String> {
        load(); w.breathe()
        val j = job(); val lock = Any(); var over = false; val stage = w.stage
        fun safe(f: () -> Unit) = synchronized(lock) { if (!over) f() }
        val eyes = Thread {
            val n = LongArray(4)
            runCatching { while (!over) { Thread.sleep(150); safe {
                val name = progress(j, n).decodeToString(); if (name != "") w.fileName = name
                w.stage = if (phase(j) == 3) t("Γράφονται τα δεδομένα επισκευής", "Writing the recovery record") else stage
                w.left = remaining(j); w.report((n[0] / 10.0).coerceAtMost(99.9))
            } } }
        }.apply { isDaemon = true }
        try {
            teach(j, speeds.toByteArray()); eyes.start()
            val ok = w.during({ safe { stop(j) } }, { on -> safe { pause(j, on) } }) { body(j) }
            val (code, notes) = result(j).map { it.decodeToString() }
            if (w.cancelled) throw java.util.concurrent.CancellationException()
            if (!ok) throw explain(code)
            speeds = learned(j).decodeToString(); onSpeeds()
            return notes.split('\n').filter { it != "" }
        } finally { synchronized(lock) { over = true }; jobFree(j); w.stage = stage; w.left = -1.0 }
    }

    /** files: path on the disk, name inside with "/". */
    fun pack(w: Work, target: String, files: List<Pair<String, String>>, level: Int, recovery: Int, password: String, threads: Int = 0) = run(w) { j ->
        write(j, target.toByteArray(), 0, null, files.joinToString("") { it.first + "\n" + it.second + "\n" }.toByteArray(), level, 1, recovery, threads, password.toByteArray(), ByteArray(0)) == 0 }

    class Archive(path: String, password: String) : AutoCloseable {
        private var h = 0L
        val items: List<ArcItem>; val encrypted: Boolean; val level: Int; val recovery: Int; val comment: String
        init {
            load(); val e = arrayOfNulls<ByteArray>(1); h = open(path.toByteArray(), password.toByteArray(), e)
            if (h == 0L) throw explain(e[0]!!.decodeToString())
            val i = info(h); encrypted = i[0] != 0; level = i[1]; recovery = i[3]; comment = comment(h).decodeToString()
            val n = LongArray(4); items = (0 until count(h)).map { k -> val name = item(h, k, n)!!.decodeToString(); ArcItem(name, n[0] != 0L, n[1], n[2], if (n[3] > 0) n[3] / 10000 - 11644473600000L else 0, encrypted, ".omni", k) }
        }
        /** folder "" = only test. Returns the files with a problem. */
        fun extract(w: Work, folder: String, which: List<ArcItem>? = null, threads: Int = 0) = run(w) { j -> extract(j, h, which?.map { it.index }?.toIntArray(), folder.toByteArray(), ByteArray(0), 1, threads) != 1 }
        override fun close() { if (h != 0L) close(h); h = 0 }
    }
}
