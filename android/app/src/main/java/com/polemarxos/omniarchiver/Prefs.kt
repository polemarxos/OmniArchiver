package com.polemarxos.omniarchiver

import android.content.Context
import android.content.SharedPreferences
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.polemarxos.omniarchiver.core.Format
import com.polemarxos.omniarchiver.core.Lang
import com.polemarxos.omniarchiver.core.Packer
import java.io.File
import java.util.Locale

/** What the app remembers. language and looks: "" = like the phone. */
object Prefs {
    private var p: SharedPreferences? = null
    var language by mutableStateOf(""); private set
    var looks by mutableStateOf(""); private set
    var format by mutableStateOf(Format.OMNI); private set
    val recent = mutableStateListOf<String>()

    fun load(c: Context) {
        val s = c.getSharedPreferences("app", Context.MODE_PRIVATE); p = s
        speak(s.getString("language", "")!!); looks = s.getString("looks", "")!!
        format = Format.entries.firstOrNull { it.id == s.getString("format", "") } ?: Format.OMNI
        recent.clear(); recent.addAll(s.getString("recent", "")!!.split('\n').filter { it != "" })
    }
    private fun speak(l: String) { language = l; Lang.greek = if (l == "") Locale.getDefault().language == "el" else l == "el" }
    fun speakSave(l: String) { speak(l); p?.edit()?.putString("language", l)?.apply() }
    fun look(l: String) { looks = l; p?.edit()?.putString("looks", l)?.apply() }
    fun level(f: Format) = (p?.getInt("level-" + f.id, Packer.start(f)) ?: Packer.start(f)).coerceIn(0, Packer.levels(f).size - 1)
    fun made(f: Format, level: Int) { format = f; p?.edit()?.putString("format", f.id)?.putInt("level-" + f.id, level)?.apply() }
    fun remember(f: File) { recent.remove(f.path); recent.add(0, f.path); while (recent.size > 15) recent.removeAt(recent.size - 1); save() }
    fun forget(path: String) { recent.remove(path); save() }
    private fun save() { p?.edit()?.putString("recent", recent.joinToString("\n"))?.apply() }
}
