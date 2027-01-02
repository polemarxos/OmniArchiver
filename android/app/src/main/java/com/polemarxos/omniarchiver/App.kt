package com.polemarxos.omniarchiver

import android.app.Application
import com.polemarxos.omniarchiver.core.OmniEngine
import com.polemarxos.omniarchiver.core.Tools
import java.io.File

class App : Application() {
    override fun onCreate() {
        super.onCreate()
        Prefs.load(this)
        Tools.dir = File(applicationInfo.nativeLibraryDir ?: ".")
        Tools.temp = File(cacheDir, "work").apply { deleteRecursively(); mkdirs() }
        val f = File(filesDir, "speeds-omni.txt")
        OmniEngine.speeds = runCatching { f.readText() }.getOrDefault("")
        OmniEngine.onSpeeds = { runCatching { f.writeText(OmniEngine.speeds) } }
    }
}
