package com.polemarxos.omniarchiver.ui

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.polemarxos.omniarchiver.Prefs
import com.polemarxos.omniarchiver.core.t

/** The colours of the Windows program: green takes out, orange packs. */
private val Light = lightColorScheme(primary = Color(0xFF1D7B52), onPrimary = Color.White, primaryContainer = Color(0xFFD4EBDF), onPrimaryContainer = Color(0xFF0B3A26), secondary = Color(0xFFB9560F), onSecondary = Color.White, secondaryContainer = Color(0xFFFBE3D2), onSecondaryContainer = Color(0xFF4A2205),
    background = Color(0xFFF5F5F3), onBackground = Color(0xFF1E211F), surface = Color(0xFFF5F5F3), onSurface = Color(0xFF1E211F), surfaceVariant = Color(0xFFE8EBE8), onSurfaceVariant = Color(0xFF5B625E), surfaceContainerLowest = Color.White, surfaceContainerLow = Color.White, surfaceContainer = Color(0xFFEDEFEC), surfaceContainerHigh = Color.White, surfaceContainerHighest = Color(0xFFE6E9E6), outline = Color(0xFF7D8580), outlineVariant = Color(0xFFD3D8D4), error = Color(0xFFB3261E))
private val Dark = darkColorScheme(primary = Color(0xFF6FCB9F), onPrimary = Color(0xFF05281A), primaryContainer = Color(0xFF1C4634), onPrimaryContainer = Color(0xFFD4EBDF), secondary = Color(0xFFF0A068), onSecondary = Color(0xFF3B1A02), secondaryContainer = Color(0xFF5A300F), onSecondaryContainer = Color(0xFFFBE3D2),
    background = Color(0xFF161918), onBackground = Color(0xFFE6E9E6), surface = Color(0xFF161918), onSurface = Color(0xFFE6E9E6), surfaceVariant = Color(0xFF2A2F2C), onSurfaceVariant = Color(0xFFA9B1AC), surfaceContainerLowest = Color(0xFF1F2321), surfaceContainerLow = Color(0xFF1F2321), surfaceContainer = Color(0xFF232826), surfaceContainerHigh = Color(0xFF272C2A), surfaceContainerHighest = Color(0xFF303633), outline = Color(0xFF8B938E), outlineVariant = Color(0xFF3A413D), error = Color(0xFFF2B8B5))

@Composable fun Look(content: @Composable () -> Unit) { val dark = Prefs.looks == "dark" || (Prefs.looks == "" && isSystemInDarkTheme()); MaterialTheme(if (dark) Dark else Light, content = { Surface(color = MaterialTheme.colorScheme.background, contentColor = MaterialTheme.colorScheme.onBackground, modifier = Modifier.fillMaxSize(), content = content) }) }

@OptIn(ExperimentalMaterial3Api::class)
@Composable fun Page(title: String, below: String = "", back: (() -> Unit)? = { Nav.back() }, actions: @Composable RowScope.() -> Unit = {}, bottom: @Composable () -> Unit = {}, body: @Composable (PaddingValues) -> Unit) = Scaffold(
    topBar = { TopAppBar(title = { Column { Text(title, maxLines = 1, overflow = TextOverflow.Ellipsis, fontSize = 19.sp, lineHeight = 24.sp, fontWeight = FontWeight.SemiBold); if (below != "") Text(below, maxLines = 1, overflow = TextOverflow.StartEllipsis, fontSize = 13.sp, lineHeight = 17.sp, color = MaterialTheme.colorScheme.onSurfaceVariant) } },
        navigationIcon = { if (back != null) IconButton(back) { Icon(Icons.AutoMirrored.Outlined.ArrowBack, t("Πίσω", "Back")) } }, actions = actions, colors = TopAppBarDefaults.topAppBarColors(containerColor = MaterialTheme.colorScheme.background, scrolledContainerColor = MaterialTheme.colorScheme.background)) },
    bottomBar = bottom, containerColor = MaterialTheme.colorScheme.background, content = body)

@Composable fun BigCard(icon: ImageVector, title: String, text: String, color: Color, on: Color, modifier: Modifier = Modifier, click: () -> Unit) = Surface(click, modifier, shape = RoundedCornerShape(24.dp), color = MaterialTheme.colorScheme.surfaceContainerLowest, border = BorderStroke(1.dp, MaterialTheme.colorScheme.outlineVariant)) {
    Row(Modifier.padding(horizontal = 20.dp, vertical = 22.dp), verticalAlignment = Alignment.CenterVertically) {
        Box(Modifier.size(60.dp).clip(CircleShape).background(color), Alignment.Center) { Icon(icon, null, Modifier.size(30.dp), tint = on) }
        Spacer(Modifier.width(18.dp)); Column(Modifier.weight(1f)) { Text(title, fontSize = 20.sp, fontWeight = FontWeight.SemiBold); Text(text, color = MaterialTheme.colorScheme.onSurfaceVariant, fontSize = 15.sp) }
    }
}

@Composable fun Line(icon: @Composable () -> Unit, title: String, text: String, modifier: Modifier = Modifier, end: @Composable () -> Unit = {}) = Row(modifier.fillMaxWidth().heightIn(min = 60.dp).padding(horizontal = 16.dp, vertical = 8.dp), verticalAlignment = Alignment.CenterVertically) {
    icon(); Spacer(Modifier.width(14.dp))
    Column(Modifier.weight(1f)) { Text(title, maxLines = 2, overflow = TextOverflow.Ellipsis, fontSize = 16.sp); if (text != "") Text(text, maxLines = 1, overflow = TextOverflow.Ellipsis, fontSize = 13.sp, color = MaterialTheme.colorScheme.onSurfaceVariant) }
    end()
}

@Composable fun Head(s: String) = Text(s, Modifier.padding(top = 20.dp, bottom = 8.dp), fontWeight = FontWeight.SemiBold, fontSize = 15.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)

/** One of a few choices. */
@Composable fun Choice(title: String, text: String, on: Boolean, modifier: Modifier = Modifier, click: () -> Unit) = Surface(modifier.fillMaxWidth().clip(RoundedCornerShape(16.dp)).clickable(role = Role.RadioButton, onClick = click), shape = RoundedCornerShape(16.dp), color = if (on) MaterialTheme.colorScheme.secondaryContainer else MaterialTheme.colorScheme.surfaceContainerLowest, contentColor = if (on) MaterialTheme.colorScheme.onSecondaryContainer else MaterialTheme.colorScheme.onSurface, border = BorderStroke(if (on) 2.dp else 1.dp, if (on) MaterialTheme.colorScheme.secondary else MaterialTheme.colorScheme.outlineVariant)) {
    Row(Modifier.padding(horizontal = 14.dp, vertical = 12.dp), verticalAlignment = Alignment.CenterVertically) { Column(Modifier.weight(1f)) { Text(title, fontWeight = FontWeight.SemiBold, fontSize = 16.sp); if (text != "") Text(text, fontSize = 14.sp, color = if (on) MaterialTheme.colorScheme.onSecondaryContainer else MaterialTheme.colorScheme.onSurfaceVariant) } }
}
