package com.polemarxos.omniarchiver.ui

import android.annotation.SuppressLint
import android.content.Context
import android.net.Uri
import android.os.Handler
import android.os.Looper
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.polemarxos.omniarchiver.Access
import com.polemarxos.omniarchiver.JobEnd
import com.polemarxos.omniarchiver.Jobs
import com.polemarxos.omniarchiver.Prefs
import com.polemarxos.omniarchiver.core.*
import java.io.File

sealed class Screen {
    data object Home : Screen()
    /** What the browser is for: finding an archive, choosing files to pack, or choosing a folder. */
    class Browse(val why: Why, val start: File, val pick: ((File) -> Unit)? = null) : Screen()
    class Open(val a: Archive) : Screen()
    class Pack(val files: List<File>) : Screen()
    data object Settings : Screen()
}
enum class Why { OPEN, PACK, FOLDER }

/** Where the user is, and what the buttons do. */
@SuppressLint("StaticFieldLeak")
object Nav {
    val stack = mutableStateListOf<Screen>(Screen.Home)
    var refresh by mutableIntStateOf(0)
    /** An archive that waits for its password; wrong = the last one was. */
    var locked by mutableStateOf<Locked?>(null)
    class Locked(val file: File, val wrong: Boolean, val then: (Archive) -> Unit)

    fun go(s: Screen) { stack.add(s) }
    fun back(): Boolean { if (stack.size <= 1) return false; (stack.removeAt(stack.size - 1) as? Screen.Open)?.a?.close(); return true }
    fun home() { while (back()) Unit }

    /** From "Open with" and "Share" of other apps. */
    fun fromOutside(c: Context, links: List<Uri>, pack: Boolean) {
        val app = c.applicationContext
        if (Jobs.busy) { android.widget.Toast.makeText(app, t("Περίμενε να τελειώσει πρώτα η δουλειά που τρέχει.", "Please wait until the running job is done."), android.widget.Toast.LENGTH_LONG).show(); return }
        Jobs.start(app, t("Άνοιγμα", "Opening"), true, { links.mapNotNull { Access.file(app, it) } }, { files, _ ->
            when {
                files.isEmpty() -> JobEnd(t("Δεν ανοίγει", "It can't be opened"), t("Η άλλη εφαρμογή δεν έδωσε το αρχείο.", "The other app did not hand over the file."), null, true)
                pack -> { home(); go(Screen.Pack(files)); null }
                else -> { home(); after { open(app, files[0]) }; null }
            }
        })
    }

    private fun after(f: () -> Unit) { Handler(Looper.getMainLooper()).post(f) }

    fun open(c: Context, f: File, password: String = "", then: (Archive) -> Unit = { go(Screen.Open(it)) }) {
        locked = null
        Jobs.start(c, t("Άνοιγμα", "Opening"), true, { w -> Archive.open(w, f, password) }, { a, w -> if (!a.file.path.startsWith(Tools.temp.path)) Prefs.remember(a.file); then(a); w.warnings.firstOrNull()?.let { JobEnd(a.file.name, it, null, true) } }) { locked = Locked(f, password != "", then) }
    }

    fun extract(c: Context, a: Archive, dest: File, chosen: List<ArcItem>? = null, inside: String = "", close: Boolean = false) {
        Jobs.start(c, t("Αποσυμπίεση", "Extracting"), false, { w -> try { a.extract(w, dest, chosen, inside) } finally { if (close) a.close() } }, { made, w ->
            refresh++
            JobEnd(t("Έτοιμο", "Done"), t("Βγήκαν στον φάκελο ", "Extracted to ") + short(c, if (made.isDirectory) made else made.parentFile!!) + "." + w.warnings.joinToString("") { "\n" + it }, made, false)
        })
    }

    fun test(c: Context, a: Archive) { Jobs.start(c, t("Έλεγχος", "Testing"), false, { w -> a.test(w) }, { _, _ -> JobEnd(t("Είναι εντάξει", "It is fine"), t("Όλα τα αρχεία μέσα στο ", "All the files in ") + a.file.name + t(" διαβάζονται σωστά.", " can be read."), null, false) }) }

    fun pack(c: Context, q: PackRequest) {
        Prefs.made(q.format, q.level)
        Jobs.start(c, t("Συμπίεση", "Compressing"), false, { w -> val before = q.sources.sumOf { Packer.size(it) }; Packer.create(w, q) to before }, { (f, before), w ->
            Prefs.remember(f); home(); refresh++
            val n = f.length(); val less = if (before > 0 && n < before) " (−${100 - (n * 100 + before - 1) / before}%)" else ""
            JobEnd(t("Έτοιμο", "Done"), f.name + "\n" + t("Από ", "From ") + Fmt.size(before) + t(" σε ", " to ") + Fmt.size(n) + less + w.warnings.joinToString("") { "\n" + it }, f, false)
        })
    }

    /** A folder in the user's words: "Χώρος κινητού / Download". */
    fun short(c: Context, f: File): String { val p = Access.places(c).firstOrNull { f.path == it.dir.path || f.path.startsWith(it.dir.path + "/") } ?: return f.path; return (listOf(p.name) + f.path.removePrefix(p.dir.path).split('/').filter { it != "" }).joinToString(" / ") }
}
