package com.polemarxos.omniarchiver

import android.annotation.SuppressLint
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.Handler
import android.os.IBinder
import android.os.Looper
import android.os.PowerManager
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.polemarxos.omniarchiver.core.Fmt
import com.polemarxos.omniarchiver.core.TimeLeft
import com.polemarxos.omniarchiver.core.UserException
import com.polemarxos.omniarchiver.core.Work
import com.polemarxos.omniarchiver.core.WrongPassword
import com.polemarxos.omniarchiver.core.t
import java.io.File
import java.util.concurrent.CancellationException

/** What the progress window shows. */
data class JobView(val title: String, val stage: String, val file: String, val percent: Double, val gone: Double, val left: Double, val paused: Boolean)
/** How a job ended. made = the file or folder that came out. */
class JobEnd(val title: String, val text: String, val made: File?, val bad: Boolean)

/** One job at a time. It goes on when the app is left, with a notification. */
@SuppressLint("StaticFieldLeak")
object Jobs {
    var view by mutableStateOf<JobView?>(null); private set
    var end by mutableStateOf<JobEnd?>(null)
    private val main by lazy { Handler(Looper.getMainLooper()) }
    private var work: Work? = null
    @Volatile var notes: ((JobView) -> Unit)? = null

    val busy get() = work != null
    fun cancel() { work?.cancel() }
    fun pause() { work?.let { it.pause(!it.paused); tickNow?.invoke() } }
    private var tickNow: (() -> Unit)? = null

    /** quiet: short steps such as opening an archive; they show a window only, no notification and no end. */
    fun <R> start(c: Context, title: String, quiet: Boolean = false, body: (Work) -> R, done: (R, Work) -> JobEnd?, password: (() -> Unit)? = null): Boolean {
        if (work != null) return false
        val w = Work(); work = w; end = null; val app = c.applicationContext
        val left = TimeLeft(); var gone = 0.0; var before = System.nanoTime()
        fun look() {
            val now = System.nanoTime(); if (!w.paused) gone += (now - before) / 1e9; before = now
            val v = JobView(title, w.stage.ifEmpty { title }, w.fileName, w.percent, gone, if (w.paused) -1.0 else left.ask(gone, w.percent, w.left), w.paused)
            // quick things end before a window would only flash
            if (gone > 0.35 || view != null) { view = v; notes?.invoke(v) }
        }
        val tick = object : Runnable { override fun run() { if (work !== w) return; look(); main.postDelayed(this, 200) } }
        tickNow = { look() }; main.post(tick)
        if (!quiet) runCatching { app.startForegroundService(Intent(app, JobService::class.java)) }
        Thread({
            val lock = if (quiet) null else (app.getSystemService(Context.POWER_SERVICE) as PowerManager).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "OmniArchiver:job").apply { acquire(12 * 3600_000L) }
            val r = runCatching { body(w) }
            lock?.let { if (it.isHeld) it.release() }
            main.post {
                work = null; view = null; tickNow = null; app.stopService(Intent(app, JobService::class.java))
                val e = r.exceptionOrNull()
                when {
                    e == null -> end = done(r.getOrThrow(), w)
                    e is CancellationException -> {}
                    e is WrongPassword && password != null -> password()
                    else -> end = JobEnd(t("Δεν έγινε", "It didn't work"), words(e), null, true)
                }
                if (!quiet && e !is CancellationException) end?.let { JobService.tell(app, it) }
            }
        }, "job").start()
        return true
    }
    private fun words(e: Throwable): String = when (e) {
        is UserException -> e.message ?: ""
        is OutOfMemoryError -> t("Δεν έφτασε η μνήμη.", "Not enough memory.")
        else -> if (e.message?.contains("ENOSPC") == true || e.message?.contains("No space") == true) t("Γέμισε ο χώρος του κινητού.", "The phone's storage is full.") else t("Κάτι πήγε στραβά: ", "Something went wrong: ") + (e.message ?: e.javaClass.simpleName)
    }
}

class JobService : Service() {
    override fun onBind(i: Intent?): IBinder? = null
    override fun onStartCommand(i: Intent?, flags: Int, id: Int): Int {
        when (i?.action) { "stop" -> Jobs.cancel(); "pause" -> Jobs.pause() }
        channels(this)
        val n = note(this, Jobs.view)
        if (Build.VERSION.SDK_INT >= 34) startForeground(1, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE) else startForeground(1, n)
        if (!Jobs.busy) { stopForeground(STOP_FOREGROUND_REMOVE); stopSelf(); return START_NOT_STICKY }
        var last = 0L
        Jobs.notes = { v -> val now = System.currentTimeMillis(); if (now - last > 900) { last = now; manager(this).notify(1, note(this, v)) } }
        return START_NOT_STICKY
    }
    override fun onDestroy() { Jobs.notes = null; super.onDestroy() }

    companion object {
        private fun manager(c: Context) = c.getSystemService(NOTIFICATION_SERVICE) as NotificationManager
        private fun channels(c: Context) = manager(c).createNotificationChannels(listOf(NotificationChannel("job", t("Πρόοδος", "Progress"), NotificationManager.IMPORTANCE_LOW), NotificationChannel("end", t("Όταν τελειώνει", "When it is done"), NotificationManager.IMPORTANCE_DEFAULT)))
        private fun open(c: Context) = PendingIntent.getActivity(c, 0, Intent(c, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP), PendingIntent.FLAG_IMMUTABLE)
        private fun ask(c: Context, what: String) = PendingIntent.getService(c, what.hashCode(), Intent(c, JobService::class.java).setAction(what), PendingIntent.FLAG_IMMUTABLE)
        fun note(c: Context, v: JobView?): Notification {
            val b = Notification.Builder(c, "job").setSmallIcon(R.drawable.ic_stat).setContentTitle(v?.stage ?: "OmniArchiver").setContentIntent(open(c)).setOngoing(true).setOnlyAlertOnce(true).setCategory(Notification.CATEGORY_PROGRESS)
            if (v != null) {
                b.setProgress(1000, (v.percent * 10).toInt().coerceAtLeast(0), v.percent < 0.5)
                b.setContentText(if (v.paused) t("Σε παύση", "Paused") else listOfNotNull(if (v.percent >= 0) "${v.percent.toInt()}%" else null, if (v.left >= 0) t("μένουν περίπου ", "about ") + Fmt.time(v.left) + t("", " left") else null).joinToString("  ·  "))
            }
            return b.addAction(Notification.Action.Builder(null, if (v?.paused == true) t("Συνέχεια", "Continue") else t("Παύση", "Pause"), ask(c, "pause")).build()).addAction(Notification.Action.Builder(null, t("Άκυρο", "Cancel"), ask(c, "stop")).build()).build()
        }
        /** Only when the app is not on the screen. */
        fun tell(c: Context, e: JobEnd) { if (MainActivity.visible) return; channels(c); runCatching { manager(c).notify(2, Notification.Builder(c, "end").setSmallIcon(R.drawable.ic_stat).setContentTitle(e.title).setContentText(e.text.lineSequence().first()).setAutoCancel(true).setContentIntent(open(c)).build()) } }
        fun forgetEnd(c: Context) = runCatching { manager(c).cancel(2) }
    }
}
