package com.polemarxos.omniarchiver.core

import java.io.File

/** What can be made. level: .omni 0-3, the others 0-4. */
enum class Format(val id: String, val ending: String, val title: String) { OMNI("omni", ".omni", ".omni"), ZIP("zip", ".zip", "ZIP"), SEVEN("7z", ".7z", "7z") }

class PackRequest(val sources: List<File>, val folder: File, val name: String, val format: Format, val level: Int, val password: String = "", val hideNames: Boolean = true, val recovery: Int = 0)

object Packer {
    fun levels(f: Format) = if (f == Format.OMNI) listOf(t("Χωρίς συμπίεση", "No compression"), t("Γρήγορη", "Fast"), t("Κανονική", "Normal"), t("Μέγιστη", "Highest"))
        else listOf(t("Χωρίς συμπίεση", "No compression"), t("Γρήγορη", "Fast"), t("Κανονική", "Normal"), t("Μεγάλη", "High"), t("Μέγιστη", "Highest"))
    fun start(f: Format) = if (f == Format.OMNI) 1 else 2

    fun size(f: File): Long = if (f.isFile) f.length() else f.walk().onFail { _, _ -> }.sumOf { if (it.isFile) it.length() else 0 }

    fun create(w: Work, q: PackRequest): File {
        if (q.sources.isEmpty()) throw UserException(t("Δεν διάλεξες αρχεία.", "You have not chosen any files."))
        q.sources.firstOrNull { !it.exists() }?.let { throw UserException(t("Δεν υπάρχει πια: ", "It no longer exists: ") + it.name) }
        q.sources.groupBy { it.name.lowercase() }.values.firstOrNull { it.size > 1 }?.let { throw UserException(t("Υπάρχουν δύο με το ίδιο όνομα: «", "Two of them have the same name: \"") + it[0].name + t("». Μετονόμασε το ένα.", "\". Rename one of them.")) }
        if (q.format == Format.ZIP && q.password.any { it.code > 126 }) throw UserException(t("Για ZIP βάλε κωδικό με λατινικά γράμματα, αριθμούς και σύμβολα.", "For ZIP use a password with Latin letters, digits and symbols."))
        w.stage = t("Συμπίεση", "Compressing"); w.fileName = q.sources[0].name
        // made aside first: a stopped job leaves nothing behind, and nothing of the user is ever replaced
        val stage = File(q.folder, ".omniarchiver-" + java.util.UUID.randomUUID().toString().take(8))
        try {
            if (!stage.mkdirs()) throw UserException(t("Το Android δεν επιτρέπει γράψιμο εκεί. Διάλεξε άλλον φάκελο.", "Android doesn't allow writing there. Choose another folder."))
            val made = File(stage, "archive" + q.format.ending)
            if (q.format == Format.OMNI) {
                val files = mutableListOf<Pair<String, String>>(); var missed = 0
                for (s in q.sources) {
                    val base = s.parentFile!!
                    s.walk().onEnter { w.breathe(); !it.name.startsWith(".omniarchiver-") }.onFail { _, _ -> missed++ }.forEach { files += it.path to it.relativeTo(base).path }
                }
                val bad = OmniEngine.pack(w, made.path, files, q.level, q.recovery, q.password)
                if (bad.size + missed > 0) w.warnings += t("Κάποια αρχεία δεν διαβάστηκαν και δεν μπήκαν: ", "Some files could not be read and are not in the archive: ") + (bad.size + missed)
            } else {
                val list = File.createTempFile("list", ".txt", Tools.temp)
                try {
                    list.writeText(q.sources.joinToString("\n") { it.path } + "\n")
                    val a = mutableListOf("a", if (q.format == Format.ZIP) "-tzip" else "-t7z", "-mx=" + listOf(0, 1, 5, 7, 9)[q.level], "-mmemuse=p35", "-xr!.omniarchiver-*")
                    if (q.format == Format.ZIP) a += "-mcu=on"
                    if (q.password != "") { if (q.format == Format.ZIP) a += "-mem=AES256" else if (q.hideNames) a += "-mhe=on" }
                    val r = Tools.seven(w, a + listOf("-i@${list.path}", "--", made.path), q.password)
                    if (r.code > 1) throw UserException(Tools.explain(r))
                    if (r.code == 1) w.warnings += t("Κάποια αρχεία δεν διαβάστηκαν και δεν μπήκαν.", "Some files could not be read and are not in the archive.")
                } finally { list.delete() }
            }
            if (!made.exists()) throw UserException(t("Δεν δημιουργήθηκε αρχείο.", "No archive was made."))
            val target = Names.free(q.folder, Names.safeBase(q.name), q.format.ending)
            if (!made.renameTo(target)) throw UserException(t("Δεν γίνεται γράψιμο στον φάκελο ", "Can't write to the folder ") + q.folder.path)
            return target
        } finally { stage.deleteRecursively() }
    }
}
