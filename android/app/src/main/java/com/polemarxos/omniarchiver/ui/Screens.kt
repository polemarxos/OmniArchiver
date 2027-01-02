package com.polemarxos.omniarchiver.ui

import android.content.Context
import androidx.activity.compose.BackHandler
import androidx.activity.compose.LocalActivity
import androidx.compose.foundation.Image
import androidx.compose.foundation.clickable
import androidx.compose.foundation.combinedClickable
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.InsertDriveFile
import androidx.compose.material.icons.automirrored.outlined.KeyboardArrowRight
import androidx.compose.material.icons.filled.Folder
import androidx.compose.material.icons.outlined.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.polemarxos.omniarchiver.*
import com.polemarxos.omniarchiver.R
import com.polemarxos.omniarchiver.core.*
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.File
import java.text.DateFormat
import java.util.Date

@Composable fun Main(ask: () -> Unit) = key(Prefs.language) { Look {
    val c = LocalContext.current
    BackHandler(Nav.stack.size > 1) { Nav.back() }
    if (!Access.ok) Welcome(ask) else when (val s = Nav.stack.last()) {
        Screen.Home -> Home(c)
        is Screen.Browse -> key(s) { Browser(c, s) }
        is Screen.Open -> key(s) { ArchivePage(c, s.a) }
        is Screen.Pack -> key(s) { PackPage(c, s.files) }
        Screen.Settings -> SettingsPage(c)
    }
    Jobs.view?.let { Progress(it) }
    Jobs.end?.let { Ended(c, it) }
    Nav.locked?.let { l -> key(l) { Password(l.file.name, l.wrong, { Nav.locked = null }) { Nav.open(c, l.file, it, l.then) } } }
} }

// ------------------------------------------------------------------ first start
@Composable fun Welcome(ask: () -> Unit) = Column(Modifier.fillMaxSize().systemBarsPadding().verticalScroll(rememberScrollState()).padding(28.dp), Arrangement.Center, Alignment.CenterHorizontally) {
    Image(painterResource(R.drawable.logo), null, Modifier.size(112.dp)); Spacer(Modifier.height(20.dp))
    Text("OmniArchiver", fontSize = 28.sp, fontWeight = FontWeight.Bold); Spacer(Modifier.height(12.dp))
    Text(t("Για να ανοίγει και να φτιάχνει αρχεία στους φακέλους σου, χρειάζεται την άδεια του Android για όλα τα αρχεία. Τίποτα δεν φεύγει από το κινητό: η εφαρμογή δεν έχει καν πρόσβαση στο internet.", "To open and make archives in your folders, it needs Android's permission for all files. Nothing leaves the phone: the app doesn't even have access to the internet."), textAlign = TextAlign.Center, fontSize = 16.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
    Spacer(Modifier.height(28.dp)); Button(ask, Modifier.heightIn(min = 52.dp)) { Text(t("Άνοιξε την άδεια", "Open the permission"), fontSize = 16.sp) }
}

// ------------------------------------------------------------------ home
@Composable fun Home(c: Context) = Page("OmniArchiver", back = null, actions = { IconButton({ Nav.go(Screen.Settings) }) { Icon(Icons.Outlined.Settings, t("Ρυθμίσεις", "Settings")) } }) { pad ->
    LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(16.dp, pad.calculateTopPadding() + 8.dp, 16.dp, pad.calculateBottomPadding() + 16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        item { BigCard(Icons.Outlined.Unarchive, t("Αποσυμπίεση", "Extract"), t("Άνοιξε zip, rar, 7z, omni…", "Open a zip, rar, 7z, omni…"), MaterialTheme.colorScheme.primary, MaterialTheme.colorScheme.onPrimary, Modifier.fillMaxWidth()) { Nav.go(Screen.Browse(Why.OPEN, Access.downloads.takeIf { it.isDirectory } ?: Access.places(c)[0].dir)) } }
        item { BigCard(Icons.Outlined.Archive, t("Συμπίεση", "Compress"), t("Διάλεξε αρχεία και φακέλους", "Choose files and folders"), MaterialTheme.colorScheme.secondary, MaterialTheme.colorScheme.onSecondary, Modifier.fillMaxWidth()) { Nav.go(Screen.Browse(Why.PACK, Access.places(c)[0].dir)) } }
        val recent = Prefs.recent.toList()
        if (recent.isNotEmpty()) item { Head(t("Πρόσφατα", "Recent")) }
        items(recent, { it }) { p -> val f = File(p)
            Surface(Modifier.fillMaxWidth().clip(RoundedCornerShape(16.dp)).clickable { Nav.open(c, f) }, shape = RoundedCornerShape(16.dp), color = MaterialTheme.colorScheme.surfaceContainerLowest) {
                Line({ Kind(f.name) }, f.name, Nav.short(c, f.parentFile ?: f), end = { IconButton({ Prefs.forget(p) }) { Icon(Icons.Outlined.Close, t("Βγάλε το από τη λίστα", "Remove it from the list"), Modifier.size(20.dp), tint = MaterialTheme.colorScheme.onSurfaceVariant) } })
            }
        }
    }
}

@Composable fun Kind(name: String, dir: Boolean = false) { val s = MaterialTheme.colorScheme
    val arc = Names.isArchive(name); Icon(if (dir) Icons.Filled.Folder else if (arc) Icons.Outlined.FolderZip else Icons.AutoMirrored.Outlined.InsertDriveFile, null, Modifier.size(28.dp), tint = if (dir) Color(0xFFD69A2D) else if (arc) s.primary else s.onSurfaceVariant) }

// ------------------------------------------------------------------ the phone's folders
private fun list(d: File): List<File>? = d.listFiles()?.filter { !it.name.startsWith(".") }?.sortedWith(compareBy<File> { !it.isDirectory }.thenBy(String.CASE_INSENSITIVE_ORDER) { it.name })
private fun about(f: File): String = if (f.isDirectory) "" else Fmt.size(f.length()) + "  ·  " + DateFormat.getDateInstance(DateFormat.MEDIUM, java.util.Locale(if (Lang.greek) "el" else "en")).format(Date(f.lastModified()))

@OptIn(ExperimentalFoundationApi::class)
@Composable fun Browser(c: Context, s: Screen.Browse) {
    var dir by remember { mutableStateOf(s.start) }; val chosen = remember { mutableStateListOf<File>() }; var files by remember { mutableStateOf<List<File>?>(emptyList()) }; var making by remember { mutableStateOf(false) }
    val places = remember { Access.places(c) }; val root = places.firstOrNull { dir.path == it.dir.path || dir.path.startsWith(it.dir.path + "/") }?.dir ?: dir
    val spots = remember { mutableMapOf<String, Pair<Int, Int>>() }; val state = rememberLazyListState()
    LaunchedEffect(dir, Nav.refresh) { files = withContext(Dispatchers.IO) { list(dir) } }
    LaunchedEffect(files) { spots[dir.path]?.let { (i, o) -> state.scrollToItem(i, o) } }
    fun enter(d: File) { spots[dir.path] = state.firstVisibleItemIndex to state.firstVisibleItemScrollOffset; if (!spots.containsKey(d.path)) spots[d.path] = 0 to 0; dir = d }
    BackHandler(chosen.isNotEmpty() || dir != root) { if (s.why == Why.OPEN && chosen.isNotEmpty()) chosen.clear() else if (dir != root) enter(dir.parentFile!!) else chosen.clear() }
    val title = when (s.why) { Why.OPEN -> if (chosen.isEmpty()) t("Άνοιγμα αρχείου", "Open an archive") else t("Διάλεξες ", "Chosen: ") + chosen.size; Why.PACK -> if (chosen.isEmpty()) t("Τι να συμπιέσω;", "What to compress?") else t("Διάλεξες ", "Chosen: ") + chosen.size; Why.FOLDER -> t("Σε ποιον φάκελο;", "To which folder?") }
    Page(title, Nav.short(c, dir), back = { Nav.back() }, actions = {
        if (s.why == Why.PACK && !files.isNullOrEmpty()) IconButton({ val all = files!!; if (chosen.containsAll(all)) chosen.removeAll(all) else chosen.addAll(all.filter { it !in chosen }) }) { Icon(Icons.Outlined.SelectAll, t("Όλα", "All")) }
        if (s.why == Why.FOLDER) IconButton({ making = true }) { Icon(Icons.Outlined.CreateNewFolder, t("Νέος φάκελος", "New folder")) }
        if (s.why == Why.OPEN && chosen.isNotEmpty()) IconButton({ Access.share(c, chosen) }) { Icon(Icons.Outlined.Share, t("Κοινοποίηση", "Share")) }
    }, bottom = {
        if (s.why == Why.FOLDER) Bar { Button({ Nav.back(); s.pick!!(dir) }, Modifier.fillMaxWidth().heightIn(min = 52.dp)) { Text(t("Εδώ", "Here"), fontSize = 16.sp) } }
        else if (chosen.isNotEmpty()) Bar { Button({ val l = chosen.toList(); Nav.go(Screen.Pack(l)) }, Modifier.fillMaxWidth().heightIn(min = 52.dp), colors = ButtonDefaults.buttonColors(MaterialTheme.colorScheme.secondary, MaterialTheme.colorScheme.onSecondary)) { Text(t("Συμπίεση: ", "Compress: ") + chosen.size, fontSize = 16.sp) } }
    }) { pad ->
        LazyColumn(Modifier.fillMaxSize().padding(top = pad.calculateTopPadding()), state, contentPadding = PaddingValues(bottom = pad.calculateBottomPadding() + 12.dp)) {
            item(key = ":places") { Row(Modifier.horizontalScroll(rememberScrollState()).padding(horizontal = 16.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                places.forEach { p -> FilterChip(root == p.dir && dir != Access.downloads, { enter(p.dir) }, { Text(p.name) }) }
                if (Access.downloads.isDirectory) FilterChip(dir == Access.downloads, { enter(Access.downloads) }, { Text(t("Λήψεις", "Downloads")) })
            } }
            if (dir != root) item(key = ":up") { Line({ Icon(Icons.Outlined.ArrowUpward, null, Modifier.size(28.dp), tint = MaterialTheme.colorScheme.onSurfaceVariant) }, t("Πάνω φάκελος", "Folder above"), "", Modifier.clickable { enter(dir.parentFile!!) }) }
            val shown = files?.filter { s.why != Why.FOLDER || it.isDirectory }
            if (shown == null) item { Nothing1(t("Το Android δεν επιτρέπει να δω αυτόν τον φάκελο.", "Android doesn't allow looking into this folder.")) }
            else if (shown.isEmpty()) item { Nothing1(t("Άδειος φάκελος", "Empty folder")) }
            else items(shown, { it.name }) { f -> val on = f in chosen; val toggle = { if (on) chosen.remove(f) else chosen.add(f); Unit }
                Line({ Kind(f.name, f.isDirectory) }, f.name, about(f), Modifier.combinedClickable(onLongClick = { if (s.why != Why.FOLDER) toggle() }) {
                    if (f.isDirectory) enter(f) else if (s.why == Why.PACK || chosen.isNotEmpty()) toggle() else if (s.why == Why.OPEN) Nav.open(c, f)
                }) { if (s.why == Why.PACK || (chosen.isNotEmpty() && s.why == Why.OPEN)) Checkbox(on, { toggle() }) else if (f.isDirectory) Icon(Icons.AutoMirrored.Outlined.KeyboardArrowRight, null, tint = MaterialTheme.colorScheme.onSurfaceVariant) }
            }
        }
    }
    if (making) { var n by remember { mutableStateOf("") }; var bad by remember { mutableStateOf(false) }
        AlertDialog({ making = false }, confirmButton = { TextButton({ val d = File(dir, Names.safeBase(n)); if (d.mkdir()) { making = false; enter(d) } else bad = true }, enabled = n.isNotBlank()) { Text(t("Φτιάξ' τον", "Create")) } }, dismissButton = { TextButton({ making = false }) { Text(t("Άκυρο", "Cancel")) } }, title = { Text(t("Νέος φάκελος", "New folder")) },
            text = { OutlinedTextField(n, { n = it; bad = false }, singleLine = true, isError = bad, label = { Text(t("Όνομα", "Name")) }, supportingText = if (bad) ({ Text(t("Δεν γίνεται με αυτό το όνομα εδώ.", "Not possible with this name here.")) }) else null) })
    }
}
@Composable private fun Nothing1(s: String) = Text(s, Modifier.fillMaxWidth().padding(40.dp), textAlign = TextAlign.Center, color = MaterialTheme.colorScheme.onSurfaceVariant)
@Composable fun Bar(content: @Composable ColumnScope.() -> Unit) = Surface(color = MaterialTheme.colorScheme.background, shadowElevation = 6.dp) { Column(Modifier.fillMaxWidth().navigationBarsPadding().imePadding().padding(16.dp, 10.dp), content = content) }

// ------------------------------------------------------------------ inside an archive
private class Node(val path: String, val item: ArcItem?, val dir: Boolean) { val name get() = path.substringAfterLast('/') }

@OptIn(ExperimentalFoundationApi::class)
@Composable fun ArchivePage(c: Context, a: Archive) {
    var at by remember { mutableStateOf("") }; val chosen = remember { mutableStateListOf<String>() }
    // folders that the archive doesn't name itself are known by the files in them
    val inside = remember { HashMap<String, LinkedHashMap<String, Node>>().also { m -> a.items.forEach { i -> var p = i.path; var n = Node(p, i, i.isDir); while (true) { val up = p.substringBeforeLast('/', ""); val l = m.getOrPut(up) { LinkedHashMap() }; val had = l[p]; if (had == null || (had.item == null && n.item != null)) l[p] = n; if (up == "" || had != null) break; p = up; n = Node(p, null, true) } } } }
    val nodes = remember(at) { inside[at]?.values?.sortedWith(compareBy<Node> { !it.dir }.thenBy(String.CASE_INSENSITIVE_ORDER) { it.name }) ?: emptyList() }
    BackHandler(at != "" || chosen.isNotEmpty()) { if (chosen.isNotEmpty()) chosen.clear() else at = at.substringBeforeLast('/', "") }
    val own = a.file.parentFile?.takeIf { !a.file.path.startsWith(Tools.temp.path) && it.canWrite() } ?: Access.downloads
    fun out(dest: File) { if (chosen.isEmpty()) Nav.extract(c, a, dest) else Nav.extract(c, a, dest, chosen.map { p -> ArcItem(p, true, 0, 0, 0, false) }, at) }
    Page(if (chosen.isEmpty()) a.file.name else t("Διάλεξες ", "Chosen: ") + chosen.size, if (at == "") "${a.type}  ·  ${Fmt.files(a.count)}  ·  ${Fmt.size(a.size)}" else at, actions = {
        IconButton({ Nav.test(c, a) }) { Icon(Icons.Outlined.VerifiedUser, t("Έλεγχος", "Test")) }
        if (!a.file.path.startsWith(Tools.temp.path)) IconButton({ Access.share(c, listOf(a.file)) }) { Icon(Icons.Outlined.Share, t("Κοινοποίηση", "Share")) }
    }, bottom = { Bar { Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
        Button({ out(own) }, Modifier.weight(1f).heightIn(min = 52.dp)) { Text(if (chosen.isEmpty()) t("Αποσυμπίεση εδώ", "Extract here") else t("Βγάλ' τα εδώ", "Take them out here"), fontSize = 16.sp, textAlign = TextAlign.Center) }
        OutlinedButton({ Nav.go(Screen.Browse(Why.FOLDER, own) { out(it) }) }, Modifier.heightIn(min = 52.dp)) { Text(t("Αλλού…", "Elsewhere…"), fontSize = 16.sp) }
    } } }) { pad ->
        LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(0.dp, pad.calculateTopPadding(), 0.dp, pad.calculateBottomPadding() + 12.dp)) {
            if (at == "" && a.comment != "") item { Text(a.comment, Modifier.padding(16.dp, 4.dp, 16.dp, 12.dp), fontSize = 14.sp, color = MaterialTheme.colorScheme.onSurfaceVariant) }
            if (at != "") item { Line({ Icon(Icons.Outlined.ArrowUpward, null, Modifier.size(28.dp), tint = MaterialTheme.colorScheme.onSurfaceVariant) }, t("Πάνω φάκελος", "Folder above"), "", Modifier.clickable { chosen.clear(); at = at.substringBeforeLast('/', "") }) }
            if (nodes.isEmpty()) item { Nothing1(t("Άδειο", "Empty")) }
            items(nodes, { it.path }) { n -> val on = n.path in chosen; val toggle = { if (on) chosen.remove(n.path) else chosen.add(n.path); Unit }
                Line({ Kind(n.name, n.dir) }, n.name, n.item?.takeIf { !n.dir }?.let { Fmt.size(it.size) + if (it.encrypted) "  ·  " + t("με κωδικό", "locked") else "" } ?: "", Modifier.combinedClickable(onLongClick = toggle) {
                    if (n.dir) { chosen.clear(); at = n.path } else if (chosen.isNotEmpty()) toggle() else look(c, a, n.item!!)
                }) { Checkbox(on, { toggle() }) }
            }
        }
    }
}

/** A single file is taken to a temporary place and shown by the app that knows its kind; an archive opens here. */
private fun look(c: Context, a: Archive, i: ArcItem) {
    Jobs.start(c, t("Άνοιγμα", "Opening"), true, { w -> a.extract(w, Tools.newTemp(), listOf(i), i.path.substringBeforeLast('/', "")) }, { f, _ ->
        if (Names.isArchive(f.name) && f.extension.lowercase() !in listOf("apk", "jar")) { android.os.Handler(android.os.Looper.getMainLooper()).post { Nav.open(c, f) }; null }
        else if (Access.view(c, f)) null else JobEnd(f.name, t("Καμία εφαρμογή στο κινητό δεν ανοίγει αυτό το είδος.", "No app on the phone opens this kind of file."), null, true)
    })
}

// ------------------------------------------------------------------ compress
@Composable fun PackPage(c: Context, files: List<File>) {
    val first = files[0]; val own = first.parentFile?.takeIf { !first.path.startsWith(Tools.temp.path) && it.canWrite() } ?: Access.downloads
    var name by remember { mutableStateOf(if (files.size == 1) (if (first.isDirectory) first.name else first.name.substringBeforeLast('.', first.name)) else own.name.takeIf { it != "0" && it != "" } ?: t("Αρχεία", "Files")) }
    var format by remember { mutableStateOf(Prefs.format) }; var level by remember { mutableIntStateOf(Prefs.level(format)) }; var pw by remember { mutableStateOf("") }; var hide by remember { mutableStateOf(true) }; var repair by remember { mutableIntStateOf(0) }; var folder by remember { mutableStateOf(own) }
    var size by remember { mutableStateOf<Long?>(null) }; LaunchedEffect(Unit) { size = withContext(Dispatchers.IO) { files.sumOf { Packer.size(it) } } }
    val act = LocalActivity.current as? MainActivity
    Page(t("Συμπίεση", "Compress"), (if (files.size == 1) first.name else Fmt.things(files.size)) + (size?.let { "  ·  " + Fmt.size(it) } ?: ""), bottom = { Bar {
        Button({ act?.askNotifications(); Nav.pack(c, PackRequest(files, folder, name, format, level, pw, hide, if (format == Format.OMNI) repair else 0)) }, Modifier.fillMaxWidth().heightIn(min = 52.dp), enabled = name.isNotBlank(), colors = ButtonDefaults.buttonColors(MaterialTheme.colorScheme.secondary, MaterialTheme.colorScheme.onSecondary)) { Text(t("Συμπίεση", "Compress"), fontSize = 17.sp) }
    } }) { pad -> Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(pad).padding(horizontal = 16.dp)) {
        OutlinedTextField(name, { name = it }, Modifier.fillMaxWidth(), singleLine = true, label = { Text(t("Όνομα", "Name")) }, suffix = { Text(format.ending) })
        Head(t("Είδος", "Format"))
        Column(verticalArrangement = Arrangement.spacedBy(8.dp)) { for (f in Format.entries) Choice(f.title, when (f) {
            Format.OMNI -> t("Το πιο μικρό, ειδικά για φωτογραφίες και Office. Ανοίγει μόνο με OmniArchiver. Δοκιμαστικό ακόμη: κράτα και τα αρχικά", "The smallest, above all for photos and Office. Opens only with OmniArchiver. Still experimental: keep the originals too")
            Format.ZIP -> t("Ανοίγει παντού", "Opens everywhere"); Format.SEVEN -> t("Μικρότερο από ZIP, ανοίγει σχεδόν παντού", "Smaller than ZIP, opens nearly everywhere") }, format == f) { format = f; level = Prefs.level(f) } }
        Head(t("Συμπίεση", "Compression"))
        @OptIn(ExperimentalLayoutApi::class) FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) { Packer.levels(format).forEachIndexed { i, s -> FilterChip(level == i, { level = i }, { Text(s, fontSize = 15.sp) }) } }
        if (format == Format.OMNI && level >= 2) Text(if (level == 3) t("Πολύ αργή στο κινητό, και θέλει περίπου 1 GB μνήμη για κάθε πυρήνα που δουλεύει. Και η αποσυμπίεση αργεί το ίδιο.", "Very slow on a phone, and needs about 1 GB of memory for every core at work. Extracting takes as long.") else t("Αρκετά πιο αργή από τη Γρήγορη. Και η αποσυμπίεση αργεί το ίδιο.", "Quite a bit slower than Fast. Extracting takes as long."), fontSize = 14.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
        Head(t("Κωδικός, αν θέλεις", "Password, if you like"))
        PasswordField(pw, { pw = it }, t("Χωρίς κωδικό", "No password"))
        if (pw != "" && format == Format.SEVEN) Switch1(t("Κρύψε και τα ονόματα των αρχείων", "Hide the names of the files too"), hide) { hide = it }
        if (format == Format.OMNI) { Head(t("Δεδομένα για επισκευή, αν χαλάσει", "Data for repair, if it gets damaged")); Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) { for (n in listOf(0, 3, 5, 10)) FilterChip(repair == n, { repair = n }, { Text(if (n == 0) t("Όχι", "No") else "$n%", fontSize = 15.sp) }) } }
        Head(t("Πού", "Where"))
        Surface(Modifier.fillMaxWidth().clip(RoundedCornerShape(16.dp)).clickable { Nav.go(Screen.Browse(Why.FOLDER, folder) { folder = it }) }, shape = RoundedCornerShape(16.dp), color = MaterialTheme.colorScheme.surfaceContainerLowest) { Line({ Kind("", true) }, Nav.short(c, folder), "") { Text(t("Αλλαγή", "Change"), color = MaterialTheme.colorScheme.primary, fontWeight = FontWeight.SemiBold) } }
        Spacer(Modifier.height(20.dp))
    } }
}

@Composable fun Switch1(s: String, on: Boolean, set: (Boolean) -> Unit) = Row(Modifier.fillMaxWidth().clickable { set(!on) }.padding(vertical = 8.dp), verticalAlignment = Alignment.CenterVertically) { Text(s, Modifier.weight(1f), fontSize = 16.sp); Switch(on, set) }

@Composable fun PasswordField(v: String, set: (String) -> Unit, label: String, bad: Boolean = false, go: (() -> Unit)? = null) { var show by remember { mutableStateOf(false) }
    OutlinedTextField(v, set, Modifier.fillMaxWidth(), singleLine = true, isError = bad, label = { Text(label) }, visualTransformation = if (show) VisualTransformation.None else PasswordVisualTransformation(), keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password, autoCorrectEnabled = false, imeAction = ImeAction.Done), keyboardActions = KeyboardActions { go?.invoke(); defaultKeyboardAction(ImeAction.Done) },
        trailingIcon = { IconButton({ show = !show }) { Icon(if (show) Icons.Outlined.VisibilityOff else Icons.Outlined.Visibility, if (show) t("Κρύψε τον", "Hide it") else t("Δείξε τον", "Show it")) } }) }

// ------------------------------------------------------------------ windows
@Composable fun Password(name: String, wrong: Boolean, no: () -> Unit, yes: (String) -> Unit) { var v by remember { mutableStateOf("") }
    AlertDialog(no, confirmButton = { Button({ yes(v) }, enabled = v != "") { Text(t("Άνοιγμα", "Open")) } }, dismissButton = { TextButton(no) { Text(t("Άκυρο", "Cancel")) } }, title = { Text(if (wrong) t("Λάθος κωδικός", "Wrong password") else t("Θέλει κωδικό", "It needs a password")) },
        text = { Column { Text(name, maxLines = 2, overflow = TextOverflow.Ellipsis, color = MaterialTheme.colorScheme.onSurfaceVariant); Spacer(Modifier.height(12.dp)); PasswordField(v, { v = it }, t("Κωδικός", "Password"), wrong) { if (v != "") yes(v) } } }) }

@Composable fun Progress(v: JobView) { var sure by remember { mutableStateOf(false) }
    AlertDialog({ sure = true }, title = { Text(if (sure) t("Να σταματήσει;", "Stop it?") else v.stage) }, text = { Column {
        if (sure) Text(t("Δεν έχει τελειώσει ακόμη. Αν το σταματήσεις, την άλλη φορά θα ξεκινήσει από την αρχή.", "It has not finished yet. If you stop it, next time it starts from the beginning.")) else Text(v.file.substringAfterLast('/'), maxLines = 1, overflow = TextOverflow.Ellipsis, color = MaterialTheme.colorScheme.onSurfaceVariant)
        Spacer(Modifier.height(16.dp)); if (v.percent < 0.5) LinearProgressIndicator(Modifier.fillMaxWidth().height(8.dp).clip(RoundedCornerShape(4.dp)), trackColor = MaterialTheme.colorScheme.surfaceVariant) else LinearProgressIndicator({ (v.percent / 100).toFloat() }, Modifier.fillMaxWidth().height(8.dp).clip(RoundedCornerShape(4.dp)), trackColor = MaterialTheme.colorScheme.surfaceVariant, drawStopIndicator = {})
        Spacer(Modifier.height(12.dp)); Row { Text(if (v.percent >= 0) "${v.percent.toInt()}%" else "", Modifier.weight(1f), fontWeight = FontWeight.Bold, fontSize = 20.sp); Text(t("πέρασαν ", "elapsed ") + Fmt.clock(v.gone), Modifier.align(Alignment.CenterVertically), fontSize = 14.sp) }
        Text(if (v.paused) t("Σε παύση", "Paused") else if (v.left >= 0) t("μένουν περίπου ", "about ") + Fmt.time(v.left) + t("", " left") else if (v.percent >= 0) t("υπολογίζω πόσο μένει…", "working out the time left…") else " ", fontSize = 14.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
    } }, confirmButton = { if (sure) TextButton({ sure = false }) { Text(t("Όχι, συνέχισε", "No, go on")) } else TextButton({ Jobs.pause() }) { Text(if (v.paused) t("Συνέχεια", "Continue") else t("Παύση", "Pause")) } },
        dismissButton = { TextButton({ if (sure) Jobs.cancel() else sure = true }) { Text(if (sure) t("Ναι, σταμάτα", "Yes, stop") else t("Άκυρο", "Cancel"), color = if (sure) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.primary) } })
}

@Composable fun Ended(c: Context, e: JobEnd) { val close = { Jobs.end = null }
    AlertDialog(close, icon = { Icon(if (e.bad) Icons.Outlined.ErrorOutline else Icons.Outlined.CheckCircle, null, tint = if (e.bad) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.primary) }, title = { Text(e.title) }, text = { Text(e.text, Modifier.verticalScroll(rememberScrollState())) },
        confirmButton = { TextButton(close) { Text(t("Κλείσιμο", "Close")) } },
        dismissButton = { e.made?.let { f -> Row { if (f.isFile) TextButton({ close(); Access.share(c, listOf(f)) }) { Text(t("Κοινοποίηση", "Share")) }; TextButton({ close(); Nav.go(Screen.Browse(Why.OPEN, if (f.isDirectory) f else f.parentFile!!)) }) { Text(t("Φάκελος", "Folder")) } } } })
}

// ------------------------------------------------------------------ settings
@Composable fun SettingsPage(c: Context) = Page(t("Ρυθμίσεις", "Settings")) { pad -> Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(pad).padding(horizontal = 16.dp)) {
    Head(t("Γλώσσα", "Language")); Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) { for ((k, s) in listOf("" to t("Όπως το κινητό", "Like the phone"), "el" to "Ελληνικά", "en" to "English")) FilterChip(Prefs.language == k, { Prefs.speakSave(k) }, { Text(s, fontSize = 15.sp) }) }
    Head(t("Εμφάνιση", "Looks")); Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) { for ((k, s) in listOf("" to t("Όπως το κινητό", "Like the phone"), "light" to t("Ανοιχτή", "Light"), "dark" to t("Σκούρα", "Dark"))) FilterChip(Prefs.looks == k, { Prefs.look(k) }, { Text(s, fontSize = 15.sp) }) }
    Head(t("Τι κάνει", "What it does"))
    Text(t("Φτιάχνει .omni, ZIP και 7z.\n\nΑνοίγει αυτά και: RAR, ACE, ZPAQ, LPAQ8, PAQ8O, TAR, GZ, BZ2, XZ, ZST, Brotli, LZMA, ISO, CAB, ARJ, LZH, WIM, DEB, RPM, VHD, DMG και ό,τι άλλο διαβάζει το 7-Zip.", "Makes .omni, ZIP and 7z.\n\nOpens these and: RAR, ACE, ZPAQ, LPAQ8, PAQ8O, TAR, GZ, BZ2, XZ, ZST, Brotli, LZMA, ISO, CAB, ARJ, LZH, WIM, DEB, RPM, VHD, DMG and everything else 7-Zip reads."), fontSize = 15.sp)
    Head(t("Έκδοση", "Version")); Text("OmniArchiver ${BuildConfig.VERSION_NAME}  ·  .omni ${OmniEngine.VERSION}  ·  7-Zip 26.07", fontSize = 15.sp)
    var open by remember { mutableStateOf(false) }; TextButton({ open = true }, contentPadding = PaddingValues(0.dp)) { Text(t("Άδειες χρήσης των προγραμμάτων", "Licences of the programs"), fontSize = 15.sp) }
    if (open) { val text = remember { c.assets.open("licences.txt").bufferedReader().readText() }; AlertDialog({ open = false }, confirmButton = { TextButton({ open = false }) { Text(t("Κλείσιμο", "Close")) } }, text = { Text(text, Modifier.verticalScroll(rememberScrollState()), fontSize = 13.sp) }) }
    Spacer(Modifier.height(24.dp))
} }
