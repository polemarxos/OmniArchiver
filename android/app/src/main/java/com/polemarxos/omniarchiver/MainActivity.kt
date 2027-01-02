package com.polemarxos.omniarchiver

import android.Manifest
import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.Environment
import android.os.ParcelFileDescriptor
import android.os.storage.StorageManager
import android.provider.OpenableColumns
import android.provider.Settings
import android.webkit.MimeTypeMap
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.core.content.FileProvider
import com.polemarxos.omniarchiver.core.Names
import com.polemarxos.omniarchiver.core.Tools
import com.polemarxos.omniarchiver.core.t
import com.polemarxos.omniarchiver.ui.Main
import com.polemarxos.omniarchiver.ui.Nav
import java.io.File

class MainActivity : ComponentActivity() {
    private val askOld = registerForActivityResult(ActivityResultContracts.RequestPermission()) { Access.ok = Access.has(this) }
    private val askNotes = registerForActivityResult(ActivityResultContracts.RequestPermission()) {}

    override fun onCreate(b: Bundle?) {
        super.onCreate(b)
        enableEdgeToEdge(SystemBarStyle.auto(0, 0), SystemBarStyle.auto(0, 0))
        Access.ok = Access.has(this)
        if (b == null) take(intent)
        setContent { Main(::ask) }
    }
    override fun onNewIntent(i: Intent) { super.onNewIntent(i); setIntent(i); take(i) }
    override fun onResume() { super.onResume(); visible = true; Access.ok = Access.has(this); JobService.forgetEnd(this); Nav.refresh++ }
    override fun onPause() { visible = false; super.onPause() }

    private fun ask() {
        if (Build.VERSION.SDK_INT < 30) { askOld.launch(Manifest.permission.WRITE_EXTERNAL_STORAGE); return }
        try { startActivity(Intent(Settings.ACTION_MANAGE_APP_ALL_FILES_ACCESS_PERMISSION, Uri.parse("package:$packageName"))) } catch (e: ActivityNotFoundException) { startActivity(Intent(Settings.ACTION_MANAGE_ALL_FILES_ACCESS_PERMISSION)) }
    }
    fun askNotifications() { if (Build.VERSION.SDK_INT >= 33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED) askNotes.launch(Manifest.permission.POST_NOTIFICATIONS) }

    @Suppress("DEPRECATION")
    private fun take(i: Intent?) {
        when (i?.action) {
            Intent.ACTION_VIEW -> i.data?.let { u -> Nav.fromOutside(this, listOf(u), false) }
            Intent.ACTION_SEND -> i.getParcelableExtra<Uri>(Intent.EXTRA_STREAM)?.let { Nav.fromOutside(this, listOf(it), true) }
            Intent.ACTION_SEND_MULTIPLE -> i.getParcelableArrayListExtra<Uri>(Intent.EXTRA_STREAM)?.let { Nav.fromOutside(this, it, true) }
        }
    }
    companion object { @Volatile var visible = false }
}

/** The permission for the files of the phone, and where they are. */
object Access {
    var ok by mutableStateOf(true)
    fun has(c: Context) = if (Build.VERSION.SDK_INT >= 30) Environment.isExternalStorageManager() else c.checkSelfPermission(Manifest.permission.WRITE_EXTERNAL_STORAGE) == PackageManager.PERMISSION_GRANTED
    class Place(val name: String, val dir: File)
    fun places(c: Context): List<Place> {
        val inside = Environment.getExternalStorageDirectory()
        val all = (c.getSystemService(Context.STORAGE_SERVICE) as StorageManager).storageVolumes.mapNotNull { v -> val d = if (Build.VERSION.SDK_INT >= 30) v.directory else if (v.isPrimary) inside else v.uuid?.let { File("/storage/$it") }; if (d == null || v.isPrimary) null else Place(v.getDescription(c), d) }
        return listOf(Place(t("Χώρος κινητού", "Phone storage"), inside)) + all
    }
    val downloads: File get() = Environment.getExternalStoragePublicDirectory(Environment.DIRECTORY_DOWNLOADS)

    /** The real file behind a link of another app; if Android doesn't tell, a copy. */
    fun file(c: Context, u: Uri): File? {
        if (u.scheme == "file") return u.path?.let { File(it) }
        runCatching { c.contentResolver.openFileDescriptor(u, "r")?.use { d -> real(d) } }.getOrNull()?.let { return it }
        return runCatching {
            val name = c.contentResolver.query(u, arrayOf(OpenableColumns.DISPLAY_NAME), null, null, null)?.use { q -> if (q.moveToFirst()) q.getString(0) else null } ?: u.lastPathSegment ?: "file"
            val f = File(Tools.newTemp(), Names.safeBase(name)); c.contentResolver.openInputStream(u)!!.use { s -> f.outputStream().use { s.copyTo(it, 1 shl 17) } }; f
        }.getOrNull()
    }
    private fun real(d: ParcelFileDescriptor): File? = android.system.Os.readlink("/proc/self/fd/" + d.fd).replace(Regex("^/mnt/user/\\d+/"), "/storage/").let { File(it) }.takeIf { it.path.startsWith("/storage/") && it.isFile && it.canRead() }

    private fun uri(c: Context, f: File) = FileProvider.getUriForFile(c, c.packageName + ".files", f)
    private fun mime(f: File) = MimeTypeMap.getSingleton().getMimeTypeFromExtension(f.extension.lowercase()) ?: "application/octet-stream"
    fun share(c: Context, files: List<File>) {
        val l = ArrayList(files.filter { it.isFile }.map { uri(c, it) }); if (l.isEmpty()) return
        val i = if (l.size == 1) Intent(Intent.ACTION_SEND).putExtra(Intent.EXTRA_STREAM, l[0]) else Intent(Intent.ACTION_SEND_MULTIPLE).putParcelableArrayListExtra(Intent.EXTRA_STREAM, l)
        i.type = if (files.size == 1) mime(files[0]) else "*/*"; i.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION); i.clipData = android.content.ClipData.newRawUri("", l[0]).apply { l.drop(1).forEach { addItem(android.content.ClipData.Item(it)) } }
        c.startActivity(Intent.createChooser(i, null))
    }
    fun view(c: Context, f: File): Boolean = try { c.startActivity(Intent(Intent.ACTION_VIEW).setDataAndType(uri(c, f), mime(f)).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)); true } catch (e: ActivityNotFoundException) { false }
}
