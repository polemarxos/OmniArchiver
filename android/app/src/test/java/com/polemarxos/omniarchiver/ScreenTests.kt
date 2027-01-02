package com.polemarxos.omniarchiver

import android.graphics.Bitmap
import androidx.activity.ComponentActivity
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.createAndroidComposeRule
import androidx.test.core.app.ApplicationProvider
import com.polemarxos.omniarchiver.core.*
import com.polemarxos.omniarchiver.ui.*
import org.junit.Assume.assumeTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode
import java.io.File

/** Goes through the screens as a user does, and with SHOTS = folder takes pictures. */
@RunWith(RobolectricTestRunner::class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
@Config(sdk = [34], qualifiers = "w400dp-h860dp-xhdpi")
abstract class ScreenTests {
    @get:Rule val r = createAndroidComposeRule<ComponentActivity>()
    private val tools = System.getProperty("tools") ?: ""
    private val shots = System.getProperty("shots") ?: ""
    private lateinit var home: File

    @Before fun start() {
        assumeTrue(tools != "")
        val c = ApplicationProvider.getApplicationContext<android.content.Context>()
        Tools.dir = File(tools); Tools.temp = File(c.cacheDir, "work").apply { mkdirs() }; OmniEngine.path = File(tools, "libomni.so").path
        home = android.os.Environment.getExternalStorageDirectory(); Access.ok = true
        File(home, "Download").mkdirs(); File(home, "DCIM").mkdirs(); File(home, "Documents").mkdirs()
        Nav.home(); Jobs.end = null; Prefs.recent.clear()
    }
    protected fun shot(n: String) {
        r.waitForIdle(); if (shots == "") return
        val v = r.activity.window.decorView; val b = Bitmap.createBitmap(v.width, v.height, Bitmap.Config.ARGB_8888); val c = android.graphics.Canvas(b); r.runOnUiThread { v.draw(c)
            org.robolectric.shadows.ShadowDialog.getShownDialogs().filter { it.isShowing }.forEach { d -> val w = d.window!!.decorView; c.drawColor(0x66000000); c.save(); c.translate((v.width - w.width) / 2f, (v.height - w.height) / 2f); w.draw(c); c.restore() } }
        File(shots, "$n.png").outputStream().use { b.compress(Bitmap.CompressFormat.PNG, 100, it) }
    }
    private fun idle() { r.waitUntil(60000) { org.robolectric.shadows.ShadowLooper.idleMainLooper(300, java.util.concurrent.TimeUnit.MILLISECONDS); Thread.sleep(20); !Jobs.busy }; r.waitForIdle() }

    protected fun walk(el: Boolean, dark: Boolean, tag: String) {
        Prefs.speakSave(if (el) "el" else "en"); Prefs.look(if (dark) "dark" else "light")
        val d = File(home, "Download"); val trip = File(d, if (el) "Ταξίδι στη Νάξο" else "Trip to Naxos").apply { mkdirs() }; val photos = File(trip, if (el) "Φωτογραφίες" else "Photos").apply { mkdirs() }; val x = kotlin.random.Random(4)
        File(trip, if (el) "Πρόγραμμα.txt" else "Plan.txt").writeText((1..9000).joinToString("\n") { "Day $it: " + listOf("beach", "castle", "old town", "ferry", "museum").random(x) + " at " + x.nextInt(8, 20) }); File(trip, if (el) "Έξοδα.csv" else "Costs.csv").writeText((1..30000).joinToString("\n") { "$it;${x.nextInt(300)};EUR" })
        for (n in listOf(if (el) "Παραλία.jpg" else "Beach.jpg", if (el) "Κάστρο.jpg" else "Castle.jpg", if (el) "Λιμάνι.jpg" else "Harbour.jpg")) File(photos, n).writeBytes(x.nextBytes(x.nextInt(150000, 320000)))
        for (n in if (el) listOf("Βιβλία.7z", "Μουσική.rar", "Τιμολόγιο.pdf") else listOf("Books.7z", "Music.rar", "Invoice.pdf")) File(d, n).writeBytes(x.nextBytes(x.nextInt(90000, 2400000)))
        r.setContent { Main {} }
        shot("$tag-1-home")
        r.onNodeWithText(t("Συμπίεση", "Compress")).performClick(); r.onNodeWithText("Download").performClick(); r.waitUntil(5000) { r.onAllNodesWithText(trip.name).fetchSemanticsNodes().isNotEmpty() }
        r.onNode(hasText(trip.name) and hasClickAction()).performTouchInput { longClick() }; shot("$tag-2-choose")
        r.onNodeWithText(t("Συμπίεση: ", "Compress: ") + "1").performClick(); shot("$tag-3-pack")
        r.onAllNodesWithText(t("Συμπίεση", "Compress")).filterToOne(hasClickAction()).performClick(); idle(); shot("$tag-4-done")
        check(File(d, trip.name + ".omni").isFile) { "no archive: " + Jobs.end?.text }
        r.onNodeWithText(t("Κλείσιμο", "Close")).performClick(); shot("$tag-5-recent")
        r.onNode(hasText(trip.name + ".omni") and hasClickAction()).performClick(); idle(); r.onNode(hasText(trip.name) and hasClickAction()).performClick(); shot("$tag-6-archive")
        r.onNodeWithText(t("Αποσυμπίεση εδώ", "Extract here")).performClick(); idle(); shot("$tag-7-out"); check(File(d, trip.name + " (2)/" + photos.name + (if (el) "/Κάστρο.jpg" else "/Castle.jpg")).isFile) { Jobs.end?.text ?: "nothing" }
        r.onNodeWithText(t("Κλείσιμο", "Close")).performClick(); r.runOnUiThread { Nav.home(); Nav.go(Screen.Settings) }; shot("$tag-8-settings")
        // a text field in a window never comes to rest in Robolectric at other sizes (a known fault of the two together)
        if (tag == "small") r.runOnUiThread { Nav.home(); Nav.locked = Nav.Locked(File("secret.zip"), true) {} }; if (tag == "small") shot("$tag-9-password")
    }
}

// one class each: Compose keeps things between tests that Robolectric throws away
class GreekScreens : ScreenTests() { @Test fun greek() = walk(true, false, "el") }
class EnglishScreens : ScreenTests() { @Test fun english() = walk(false, false, "light") }
class DarkScreens : ScreenTests() { @Test fun englishDark() = walk(false, true, "en") }
class SmallScreens : ScreenTests() { @Test @Config(sdk = [34], qualifiers = "w320dp-h600dp-xhdpi", fontScale = 1.3f) fun small() = walk(true, false, "small") }
class WelcomeScreen : ScreenTests() { @Test fun welcome() { Prefs.speakSave("el"); Prefs.look("light"); r.setContent { Look { Welcome {} } }; shot("el-0-welcome") } }
class ProgressWindow : ScreenTests() { @Test fun progress() { Prefs.speakSave("el"); Prefs.look("light"); r.setContent { Look { Progress(JobView("", "Συμπίεση", "φωτογραφίες/IMG_2031.jpg", 42.0, 65.0, 88.0, false)) } }; shot("el-4a-progress") } }
