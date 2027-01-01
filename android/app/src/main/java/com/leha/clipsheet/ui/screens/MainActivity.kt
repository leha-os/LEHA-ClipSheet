// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.ui.screens

import android.Manifest
import android.content.BroadcastReceiver
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.widget.Toast
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.*
import androidx.compose.material3.*
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.content.ContextCompat
import androidx.core.content.FileProvider
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions
import com.leha.clipsheet.BuildConfig
import com.leha.clipsheet.core.*
import com.leha.clipsheet.data.*
import com.leha.clipsheet.service.ClipboardIngestManager
import com.leha.clipsheet.service.FloatingBubbleService
import com.leha.clipsheet.service.PersistentCaptureService
import com.leha.clipsheet.ui.theme.EmeraldAccent
import com.leha.clipsheet.ui.theme.LehaClipSheetTheme
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import java.io.File

class MainActivity : ComponentActivity() {
    private var refreshCallback: (() -> Unit)? = null

    private val updateReceiver = object : BroadcastReceiver() {
        override fun onReceive(context: Context?, intent: Intent?) {
            refreshCallback?.invoke()
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val settings = SettingsStore(this)
        ClipDatabaseHelper(this).purgeExpiredUnpinned(settings.autoExpireDays)

        setContent {
            ClipSheetRoot(
                registerRefresh = { cb -> refreshCallback = cb }
            )
        }
    }

    override fun onStart() {
        super.onStart()
        val filter = IntentFilter(ClipboardIngestManager.ACTION_CLIPS_UPDATED)
        ContextCompat.registerReceiver(this, updateReceiver, filter, ContextCompat.RECEIVER_NOT_EXPORTED)
    }

    override fun onStop() {
        super.onStop()
        try { unregisterReceiver(updateReceiver) } catch (_: Exception) {}
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun ClipSheetRoot(registerRefresh: (() -> Unit) -> Unit) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    val db = remember { ClipDatabaseHelper(context) }
    val settings = remember { SettingsStore(context) }

    var darkMode by remember { mutableStateOf(settings.darkMode) }
    var showOnboarding by remember { mutableStateOf(!settings.onboardingCompleted) }
    var currentTab by remember { mutableIntStateOf(0) } // 0=History, 1=Snippets, 2=Settings
    var capturePaused by remember { mutableStateOf(settings.capturePaused) }

    var searchQuery by remember { mutableStateOf("") }
    var activeFilter by remember { mutableStateOf("All") }
    var activeDevice by remember { mutableStateOf("All") }
    var clips by remember { mutableStateOf(db.queryClips()) }
    var selectedIds by remember { mutableStateOf(setOf<Long>()) }
    var isRefreshing by remember { mutableStateOf(false) }

    var editingClip by remember { mutableStateOf<ClipItem?>(null) }
    var updateManifest by remember { mutableStateOf<UpdateManifest?>(null) }
    var downloadProgress by remember { mutableStateOf<Float?>(null) }
    var showQrDialog by remember { mutableStateOf(false) }
    var colConfig by remember { mutableStateOf(settings.exportColumns) }
    val snackbarHostState = remember { SnackbarHostState() }

    fun reloadClips() {
        clips = db.queryClips(search = searchQuery, filter = activeFilter, device = activeDevice)
    }

    LaunchedEffect(Unit) {
        registerRefresh { reloadClips() }
        if (settings.autoCheckUpdates) {
            val elapsed = System.currentTimeMillis() - settings.lastUpdateCheckMs
            if (elapsed > 86_400_000L) {
                delay(4000)
                val res = UpdateChecker.checkForUpdates(settings, manual = false)
                settings.lastUpdateCheckMs = System.currentTimeMillis()
                if (res.hasUpdate && res.manifest != null) updateManifest = res.manifest
            }
        }
    }

    LaunchedEffect(searchQuery, activeFilter, activeDevice) {
        reloadClips()
    }

    fun copyToClipboardSelf(text: String) {
        settings.lastSelfCopiedHash = text.hashCode().toString()
        val cm = context.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
        cm.setPrimaryClip(ClipData.newPlainText("LEHA ClipSheet", text))
    }

    val qrScannerLauncher = rememberLauncherForActivityResult(ScanContract()) { result ->
        val raw = result.contents
        if (!raw.isNullOrBlank()) {
            if (SheetSyncClient.applyQrConfig(raw, settings)) {
                colConfig = settings.exportColumns
                Toast.makeText(context, "Google Sheets config synced via QR.", Toast.LENGTH_SHORT).show()
            } else {
                Toast.makeText(context, "Unrecognized QR configuration payload.", Toast.LENGTH_SHORT).show()
            }
        }
    }

    val importJsonLauncher = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri: Uri? ->
        if (uri != null) {
            try {
                val text = context.contentResolver.openInputStream(uri)?.bufferedReader()?.readText().orEmpty()
                val count = db.importBackupJson(text)
                reloadClips()
                Toast.makeText(context, "Imported $count clip(s).", Toast.LENGTH_SHORT).show()
            } catch (e: Exception) {
                Toast.makeText(context, "Import failed: ${e.message}", Toast.LENGTH_SHORT).show()
            }
        }
    }

    val notifPermLauncher = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { _ -> }

    LehaClipSheetTheme(darkTheme = darkMode) {
        Scaffold(
            snackbarHost = { SnackbarHost(snackbarHostState) },
            topBar = {
                TopAppBar(
                    title = {
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Text("LEHA ClipSheet", fontWeight = FontWeight.Bold, fontSize = 18.sp)
                            Spacer(Modifier.width(8.dp))
                            Surface(
                                color = if (capturePaused) Color(0xFF451A03) else MaterialTheme.colorScheme.primaryContainer,
                                shape = RoundedCornerShape(6.dp)
                            ) {
                                Text(
                                    text = if (capturePaused) "PAUSED" else "READY",
                                    fontSize = 10.sp,
                                    fontWeight = FontWeight.Bold,
                                    color = if (capturePaused) Color(0xFFFBBF24) else EmeraldAccent,
                                    modifier = Modifier.padding(horizontal = 7.dp, vertical = 2.dp)
                                )
                            }
                        }
                    },
                    actions = {
                        IconButton(onClick = {
                            capturePaused = !capturePaused
                            settings.capturePaused = capturePaused
                        }) {
                            Icon(if (capturePaused) Icons.Outlined.PlayArrow else Icons.Outlined.Pause, contentDescription = "Toggle capture")
                        }
                        IconButton(onClick = {
                            darkMode = !darkMode
                            settings.darkMode = darkMode
                        }) {
                            Icon(if (darkMode) Icons.Outlined.LightMode else Icons.Outlined.DarkMode, contentDescription = "Toggle theme")
                        }
                    },
                    colors = TopAppBarDefaults.topAppBarColors(containerColor = MaterialTheme.colorScheme.surface)
                )
            },
            bottomBar = {
                NavigationBar(containerColor = MaterialTheme.colorScheme.surface) {
                    NavigationBarItem(
                        selected = currentTab == 0,
                        onClick = { currentTab = 0 },
                        icon = { Icon(Icons.Outlined.History, contentDescription = "History") },
                        label = { Text("History") }
                    )
                    NavigationBarItem(
                        selected = currentTab == 1,
                        onClick = { currentTab = 1 },
                        icon = { Icon(Icons.Outlined.Code, contentDescription = "Snippets") },
                        label = { Text("Snippets") }
                    )
                    NavigationBarItem(
                        selected = currentTab == 2,
                        onClick = { currentTab = 2 },
                        icon = { Icon(Icons.Outlined.Settings, contentDescription = "Settings") },
                        label = { Text("Settings") }
                    )
                }
            }
        ) { innerPadding ->
            Box(Modifier.padding(innerPadding).fillMaxSize()) {
                when (currentTab) {
                    0 -> HistoryTab(
                        clips = clips,
                        searchQuery = searchQuery,
                        onSearchChange = { searchQuery = it },
                        activeFilter = activeFilter,
                        onFilterChange = { activeFilter = it },
                        activeDevice = activeDevice,
                        onDeviceChange = { activeDevice = it },
                        selectedIds = selectedIds,
                        onSelectionChange = { selectedIds = it },
                        isRefreshing = isRefreshing,
                        onRefresh = {
                            isRefreshing = true
                            reloadClips()
                            isRefreshing = false
                        },
                        onPasteFromClipboard = {
                            ClipboardIngestManager.ingestFromSystemClipboard(context, "In-App Button", showToast = true)
                            reloadClips()
                        },
                        onCopyAsRows = {
                            val chosen = clips.filter { it.id in selectedIds }.ifEmpty { clips }
                            if (chosen.isEmpty()) return@HistoryTab
                            val tsv = SheetFormatter.formatAsTsvRows(chosen, colConfig)
                            copyToClipboardSelf(tsv)
                            db.markExported(chosen.map { it.id })
                            reloadClips()
                            scope.launch { snackbarHostState.showSnackbar("Copied ${chosen.size} row(s) — paste into Sheet with Ctrl+V") }
                        },
                        onCopySingleCell = {
                            val chosen = clips.filter { it.id in selectedIds }.ifEmpty { clips }
                            if (chosen.isEmpty()) return@HistoryTab
                            copyToClipboardSelf(SheetFormatter.formatAsSingleCell(chosen))
                            scope.launch { snackbarHostState.showSnackbar("Copied ${chosen.size} item(s) into a single cell") }
                        },
                        onCopyNumbered = {
                            val chosen = clips.filter { it.id in selectedIds }.ifEmpty { clips }
                            if (chosen.isEmpty()) return@HistoryTab
                            copyToClipboardSelf(SheetFormatter.formatAsNumberedList(chosen))
                            scope.launch { snackbarHostState.showSnackbar("Copied ${chosen.size} item(s) as a numbered list") }
                        },
                        onSendToSheet = {
                            val chosen = clips.filter { it.id in selectedIds }.ifEmpty { db.getUnsyncedClips() }
                            if (chosen.isEmpty()) {
                                scope.launch { snackbarHostState.showSnackbar("No items to sync.") }
                                return@HistoryTab
                            }
                            scope.launch {
                                val res = SheetSyncClient.sendItems(settings, chosen)
                                if (res.success) db.updateSyncStatus(chosen.map { it.id }, "synced")
                                else db.updateSyncStatus(chosen.map { it.id }, "failed", res.message)
                                reloadClips()
                                snackbarHostState.showSnackbar(res.message)
                            }
                        },
                        onMergeSelected = {
                            val chosen = clips.filter { it.id in selectedIds }
                            if (chosen.size < 2) return@HistoryTab
                            val merged = chosen.joinToString("\n") { it.content }
                            db.insertClip(merged, "text", "ClipSheet Merge", "Android")
                            selectedIds = emptySet()
                            reloadClips()
                        },
                        onPinToggle = { item ->
                            db.updateClip(item.copy(pinned = !item.pinned))
                            reloadClips()
                        },
                        onDeleteItem = { item ->
                            db.deleteClips(listOf(item.id))
                            selectedIds = selectedIds - item.id
                            reloadClips()
                        },
                        onClearUnpinned = {
                            db.clearUnpinned()
                            selectedIds = emptySet()
                            reloadClips()
                        },
                        onEditClip = { editingClip = it },
                        onSwapOrder = { a, b ->
                            db.swapOrder(a, b)
                            reloadClips()
                        }
                    )
                    1 -> SnippetsTab(
                        db = db,
                        onCopyExpanded = { expanded ->
                            copyToClipboardSelf(expanded)
                            scope.launch { snackbarHostState.showSnackbar("Expanded snippet copied to clipboard.") }
                        }
                    )
                    2 -> SettingsTab(
                        db = db,
                        settings = settings,
                        colConfig = colConfig,
                        onColConfigChange = {
                            colConfig = it
                            settings.exportColumns = it
                        },
                        onShowOnboarding = { showOnboarding = true },
                        onToggleBubble = { enabled ->
                            if (enabled && !Settings.canDrawOverlays(context)) {
                                context.startActivity(Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION, Uri.parse("package:${context.packageName}")))
                                Toast.makeText(context, "Grant Display Over Other Apps permission, then toggle again.", Toast.LENGTH_LONG).show()
                                false
                            } else {
                                settings.floatingBubbleEnabled = enabled
                                val svc = Intent(context, FloatingBubbleService::class.java)
                                if (enabled) ContextCompat.startForegroundService(context, svc) else context.stopService(svc)
                                true
                            }
                        },
                        onTogglePersistentNotif = { enabled ->
                            if (enabled && Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                                notifPermLauncher.launch(Manifest.permission.POST_NOTIFICATIONS)
                            }
                            settings.persistentNotificationEnabled = enabled
                            val svc = Intent(context, PersistentCaptureService::class.java)
                            if (enabled) ContextCompat.startForegroundService(context, svc) else context.stopService(svc)
                        },
                        onOpenAccessibilitySettings = {
                            context.startActivity(Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS))
                        },
                        onShowQr = { showQrDialog = true },
                        onScanQr = {
                            val opts = ScanOptions().apply {
                                setPrompt("Scan LEHA ClipSheet Config QR from PC")
                                setBeepEnabled(false)
                                setOrientationLocked(false)
                            }
                            qrScannerLauncher.launch(opts)
                        },
                        onTestConnection = {
                            scope.launch {
                                val res = SheetSyncClient.testConnection(settings)
                                snackbarHostState.showSnackbar(res.message)
                            }
                        },
                        onExportJson = {
                            shareTextFile(context, "ClipSheet-Backup.json", db.exportBackupJson(), "application/json")
                        },
                        onImportJson = {
                            importJsonLauncher.launch(arrayOf("application/json", "text/plain"))
                        },
                        onExportCsv = {
                            val csv = SheetFormatter.formatAsCsv(db.queryClips(), colConfig)
                            shareTextFile(context, "ClipSheet-Export.csv", csv, "text/csv")
                        },
                        onManualUpdateCheck = {
                            scope.launch {
                                val res = UpdateChecker.checkForUpdates(settings, manual = true)
                                settings.lastUpdateCheckMs = System.currentTimeMillis()
                                when {
                                    res.error != null -> snackbarHostState.showSnackbar("Update check failed: ${res.error}")
                                    res.hasUpdate && res.manifest != null -> updateManifest = res.manifest
                                    else -> snackbarHostState.showSnackbar("Up to date: v${BuildConfig.VERSION_NAME}")
                                }
                            }
                        }
                    )
                }
            }
        }

        // Clip Editor + Text Transform Modal
        editingClip?.let { clip ->
            ClipEditorDialog(
                clip = clip,
                categories = db.getCategories().map { it.name },
                onDismiss = { editingClip = null },
                onSave = { updated ->
                    db.updateClip(updated)
                    reloadClips()
                    editingClip = null
                },
                onSplitLines = { text ->
                    val lines = text.lines().map { it.trim() }.filter { it.isNotEmpty() }
                    lines.forEach { line ->
                        db.insertClip(line, TextTransformEngine.detectContentType(line), "ClipSheet Split", "Android", clip.category)
                    }
                    reloadClips()
                    editingClip = null
                }
            )
        }

        // QR Config Share Dialog (Android -> PC or another phone)
        if (showQrDialog) {
            val payload = remember { SheetSyncClient.serializeQrConfig(settings) }
            val qrBmp = remember(payload) { QrTransferHelper.generateQrBitmap(payload, 512) }
            AlertDialog(
                onDismissRequest = { showQrDialog = false },
                title = { Text("Google Sheets Config QR") },
                text = {
                    Column(horizontalAlignment = Alignment.CenterHorizontally, modifier = Modifier.fillMaxWidth()) {
                        qrBmp?.let {
                            Surface(color = Color.White, shape = RoundedCornerShape(10.dp), modifier = Modifier.padding(8.dp)) {
                                Image(bitmap = it.asImageBitmap(), contentDescription = "Config QR", modifier = Modifier.size(220.dp).padding(8.dp))
                            }
                        }
                        Spacer(Modifier.height(8.dp))
                        Text("Scan from another device or copy JSON to import on Windows.", fontSize = 12.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                },
                confirmButton = {
                    TextButton(onClick = {
                        copyToClipboardSelf(payload)
                        showQrDialog = false
                        Toast.makeText(context, "Config JSON copied to clipboard.", Toast.LENGTH_SHORT).show()
                    }) { Text("Copy JSON") }
                },
                dismissButton = {
                    TextButton(onClick = { showQrDialog = false }) { Text("Close") }
                }
            )
        }

        // First-Run Onboarding Dialog explaining Android 10+ clipboard architecture honestly
        if (showOnboarding) {
            AlertDialog(
                onDismissRequest = { },
                title = { Text("Welcome to LEHA ClipSheet", fontWeight = FontWeight.Bold) },
                text = {
                    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text(
                            "Android 10+ restricts silent background clipboard reading for privacy. LEHA ClipSheet provides five reliable capture workflows:",
                            fontSize = 13.sp
                        )
                        Text("1. Share Sheet: Tap Share -> Share to LEHA ClipSheet from any app.", fontSize = 12.5.sp)
                        Text("2. Floating Bubble: Tap after copying to save; long-press to sync unsynced items to Google Sheets.", fontSize = 12.5.sp)
                        Text("3. Quick Settings Tile: Pull down status bar and tap Save ClipSheet.", fontSize = 12.5.sp)
                        Text("4. In-App Button & Notification: One-tap Paste from Clipboard or persistent notification actions.", fontSize = 12.5.sp)
                        Text("5. Optional Accessibility Helper: Disabled by default; enable in Settings if desired.", fontSize = 12.5.sp)
                    }
                },
                confirmButton = {
                    Button(onClick = {
                        settings.onboardingCompleted = true
                        showOnboarding = false
                    }) { Text("Get Started") }
                }
            )
        }

        // Mandatory Auto-Update Popup with SHA-256 verification + APK installer intent
        updateManifest?.let { manifest ->
            AlertDialog(
                onDismissRequest = { if (!manifest.forceUpdate && downloadProgress == null) updateManifest = null },
                title = { Text("Update Available: v${manifest.versionName}", fontWeight = FontWeight.Bold) },
                text = {
                    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text("Released ${manifest.releaseDate}  |  ${manifest.source}", fontSize = 12.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        manifest.highlights.forEach { h -> Text("• $h", fontSize = 13.sp) }
                        downloadProgress?.let { p ->
                            Spacer(Modifier.height(6.dp))
                            LinearProgressIndicator(progress = { p }, modifier = Modifier.fillMaxWidth())
                            Text("Downloading & verifying SHA-256... ${(p * 100).toInt()}%", fontSize = 12.sp)
                        }
                    }
                },
                confirmButton = {
                    Button(
                        enabled = downloadProgress == null,
                        onClick = {
                            scope.launch {
                                downloadProgress = 0.01f
                                val res = UpdateChecker.downloadAndVerifyApk(context, manifest) { pct -> downloadProgress = pct }
                                downloadProgress = null
                                res.onSuccess { apkFile ->
                                    updateManifest = null
                                    launchApkInstaller(context, apkFile)
                                }.onFailure { err ->
                                    Toast.makeText(context, err.message ?: "Update failed.", Toast.LENGTH_LONG).show()
                                }
                            }
                        }
                    ) { Text("Update Now") }
                },
                dismissButton = {
                    if (!manifest.forceUpdate && downloadProgress == null) {
                        Row {
                            TextButton(onClick = {
                                settings.skippedVersion = manifest.versionName
                                updateManifest = null
                            }) { Text("Skip This Version") }
                            TextButton(onClick = { updateManifest = null }) { Text("Later") }
                        }
                    }
                }
            )
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun HistoryTab(
    clips: List<ClipItem>,
    searchQuery: String,
    onSearchChange: (String) -> Unit,
    activeFilter: String,
    onFilterChange: (String) -> Unit,
    activeDevice: String,
    onDeviceChange: (String) -> Unit,
    selectedIds: Set<Long>,
    onSelectionChange: (Set<Long>) -> Unit,
    isRefreshing: Boolean,
    onRefresh: () -> Unit,
    onPasteFromClipboard: () -> Unit,
    onCopyAsRows: () -> Unit,
    onCopySingleCell: () -> Unit,
    onCopyNumbered: () -> Unit,
    onSendToSheet: () -> Unit,
    onMergeSelected: () -> Unit,
    onPinToggle: (ClipItem) -> Unit,
    onDeleteItem: (ClipItem) -> Unit,
    onClearUnpinned: () -> Unit,
    onEditClip: (ClipItem) -> Unit,
    onSwapOrder: (ClipItem, ClipItem) -> Unit
) {
    Column(Modifier.fillMaxSize().padding(horizontal = 14.dp, vertical = 10.dp)) {
        // Prominent Big Capture CTA for Android 10+
        Button(
            onClick = onPasteFromClipboard,
            modifier = Modifier.fillMaxWidth().height(50.dp),
            shape = RoundedCornerShape(10.dp)
        ) {
            Icon(Icons.Outlined.ContentPaste, contentDescription = null)
            Spacer(Modifier.width(8.dp))
            Text("Paste from Clipboard", fontWeight = FontWeight.Bold, fontSize = 15.sp)
        }

        Spacer(Modifier.height(10.dp))

        // Instant Search
        OutlinedTextField(
            value = searchQuery,
            onValueChange = onSearchChange,
            placeholder = { Text("Search clips, source app, or category...") },
            leadingIcon = { Icon(Icons.Outlined.Search, contentDescription = null) },
            singleLine = true,
            modifier = Modifier.fillMaxWidth(),
            shape = RoundedCornerShape(10.dp)
        )

        Spacer(Modifier.height(8.dp))

        // Filters
        val filters = listOf("All", "Text", "Link", "Image", "Pinned", "Today", "Unsynced")
        LazyRow(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
            items(filters) { f ->
                FilterChip(
                    selected = activeFilter == f,
                    onClick = { onFilterChange(f) },
                    label = { Text(f, fontSize = 12.sp) }
                )
            }
            item {
                FilterChip(
                    selected = activeDevice != "All",
                    onClick = {
                        onDeviceChange(when (activeDevice) { "All" -> "PC"; "PC" -> "Android"; else -> "All" })
                    },
                    label = { Text("Device: $activeDevice", fontSize = 12.sp) }
                )
            }
        }

        // Primary Sheet Actions Row
        Row(
            modifier = Modifier.fillMaxWidth().padding(vertical = 6.dp),
            horizontalArrangement = Arrangement.spacedBy(6.dp)
        ) {
            Button(
                onClick = onCopyAsRows,
                modifier = Modifier.weight(1f),
                contentPadding = PaddingValues(horizontal = 10.dp, vertical = 8.dp)
            ) {
                Text("Copy as Rows (${selectedIds.size.takeIf { it > 0 } ?: clips.size})", fontSize = 12.5.sp, fontWeight = FontWeight.SemiBold)
            }
            OutlinedButton(
                onClick = onSendToSheet,
                modifier = Modifier.weight(1f),
                contentPadding = PaddingValues(horizontal = 10.dp, vertical = 8.dp)
            ) {
                Text("Send to Sheet", fontSize = 12.5.sp, fontWeight = FontWeight.SemiBold)
            }
        }

        // Secondary Multi-Select Utility Row
        LazyRow(horizontalArrangement = Arrangement.spacedBy(6.dp), modifier = Modifier.padding(bottom = 6.dp)) {
            item {
                AssistChip(onClick = {
                    onSelectionChange(if (selectedIds.size == clips.size) emptySet() else clips.map { it.id }.toSet())
                }, label = { Text(if (selectedIds.size == clips.size && clips.isNotEmpty()) "Deselect" else "Select All", fontSize = 11.sp) })
            }
            item { AssistChip(onClick = onCopySingleCell, label = { Text("1 Cell", fontSize = 11.sp) }) }
            item { AssistChip(onClick = onCopyNumbered, label = { Text("1. 2. 3.", fontSize = 11.sp) }) }
            if (selectedIds.size >= 2) {
                item { AssistChip(onClick = onMergeSelected, label = { Text("Merge", fontSize = 11.sp) }) }
            }
            item { AssistChip(onClick = onClearUnpinned, label = { Text("Clear Unpinned", fontSize = 11.sp) }) }
        }

        // Smooth 60fps Pull-to-Refresh List with Swipe-to-Pin & Swipe-to-Delete
        PullToRefreshBox(
            isRefreshing = isRefreshing,
            onRefresh = onRefresh,
            modifier = Modifier.weight(1f)
        ) {
            if (clips.isEmpty()) {
                Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                    Text("No clips yet. Tap Paste from Clipboard or share text from any app.", color = MaterialTheme.colorScheme.onSurfaceVariant, fontSize = 13.sp)
                }
            } else {
                LazyColumn(verticalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxSize()) {
                    itemsIndexed(clips, key = { _, item -> item.id }) { idx, item ->
                        val dismissState = rememberSwipeToDismissBoxState(
                            confirmValueChange = { value ->
                                when (value) {
                                    SwipeToDismissBoxValue.StartToEnd -> { onPinToggle(item); false }
                                    SwipeToDismissBoxValue.EndToStart -> { onDeleteItem(item); true }
                                    else -> false
                                }
                            }
                        )
                        SwipeToDismissBox(
                            state = dismissState,
                            backgroundContent = {
                                val isPin = dismissState.dismissDirection == SwipeToDismissBoxValue.StartToEnd
                                Box(
                                    Modifier.fillMaxSize()
                                        .background(if (isPin) Color(0xFF064E3B) else Color(0xFF7F1D1D), RoundedCornerShape(10.dp))
                                        .padding(horizontal = 16.dp),
                                    contentAlignment = if (isPin) Alignment.CenterStart else Alignment.CenterEnd
                                ) {
                                    Text(if (isPin) "PIN" else "DELETE", color = Color.White, fontWeight = FontWeight.Bold, fontSize = 12.sp)
                                }
                            }
                        ) {
                            ClipCard(
                                item = item,
                                selected = item.id in selectedIds,
                                onToggleSelect = {
                                    onSelectionChange(if (item.id in selectedIds) selectedIds - item.id else selectedIds + item.id)
                                },
                                onEdit = { onEditClip(item) },
                                onMoveUp = if (idx > 0) ({ onSwapOrder(item, clips[idx - 1]) }) else null,
                                onMoveDown = if (idx < clips.lastIndex) ({ onSwapOrder(item, clips[idx + 1]) }) else null
                            )
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun ClipCard(
    item: ClipItem,
    selected: Boolean,
    onToggleSelect: () -> Unit,
    onEdit: () -> Unit,
    onMoveUp: (() -> Unit)?,
    onMoveDown: (() -> Unit)?
) {
    Surface(
        shape = RoundedCornerShape(10.dp),
        color = MaterialTheme.colorScheme.surface,
        border = BorderStroke(1.dp, if (selected) EmeraldAccent else MaterialTheme.colorScheme.outline),
        modifier = Modifier.fillMaxWidth().clickable { onEdit() }
    ) {
        Row(Modifier.padding(10.dp), verticalAlignment = Alignment.CenterVertically) {
            Checkbox(checked = selected, onCheckedChange = { onToggleSelect() })
            Column(Modifier.weight(1f).padding(horizontal = 6.dp)) {
                Text(
                    text = item.preview(),
                    maxLines = 2,
                    overflow = TextOverflow.Ellipsis,
                    fontSize = 14.sp,
                    fontWeight = FontWeight.Medium
                )
                Spacer(Modifier.height(4.dp))
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                    Text(item.device, fontSize = 11.sp, fontWeight = FontWeight.Bold, color = EmeraldAccent)
                    Text("${item.content.length} chars", fontSize = 11.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    Text(item.syncStatus.uppercase(), fontSize = 10.sp, fontWeight = FontWeight.Bold, color = when (item.syncStatus) {
                        "synced" -> EmeraldAccent
                        "failed" -> Color(0xFFEF4444)
                        else -> Color(0xFFF59E0B)
                    })
                    if (item.pinned) Text("PIN", fontSize = 10.sp, fontWeight = FontWeight.Bold, color = Color(0xFFF59E0B))
                    if (item.exported) Text("EXP", fontSize = 10.sp, fontWeight = FontWeight.Bold, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
            }
            Column {
                onMoveUp?.let {
                    IconButton(onClick = it, modifier = Modifier.size(28.dp)) {
                        Icon(Icons.Outlined.KeyboardArrowUp, contentDescription = "Move Up", modifier = Modifier.size(18.dp))
                    }
                }
                onMoveDown?.let {
                    IconButton(onClick = it, modifier = Modifier.size(28.dp)) {
                        Icon(Icons.Outlined.KeyboardArrowDown, contentDescription = "Move Down", modifier = Modifier.size(18.dp))
                    }
                }
            }
        }
    }
}

@Composable
private fun ClipEditorDialog(
    clip: ClipItem,
    categories: List<String>,
    onDismiss: () -> Unit,
    onSave: (ClipItem) -> Unit,
    onSplitLines: (String) -> Unit
) {
    var content by remember { mutableStateOf(clip.content) }
    var category by remember { mutableStateOf(clip.category) }

    AlertDialog(
        onDismissRequest = onDismiss,
        title = {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                Text("Edit & Transform", fontWeight = FontWeight.Bold)
                Text("${content.length} chars", fontSize = 12.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedTextField(
                    value = content,
                    onValueChange = { content = it },
                    modifier = Modifier.fillMaxWidth().heightIn(min = 120.dp, max = 220.dp),
                    textStyle = LocalTextStyle.current.copy(fontFamily = FontFamily.Monospace, fontSize = 13.sp)
                )
                Text("Text Transforms", fontSize = 11.sp, fontWeight = FontWeight.Bold, color = MaterialTheme.colorScheme.onSurfaceVariant)
                LazyRow(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    items(TextTransformType.entries) { t ->
                        AssistChip(onClick = { content = TextTransformEngine.apply(content, t) }, label = { Text(t.label, fontSize = 11.sp) })
                    }
                }
                Text("Category", fontSize = 11.sp, fontWeight = FontWeight.Bold, color = MaterialTheme.colorScheme.onSurfaceVariant)
                LazyRow(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    items(categories) { cat ->
                        FilterChip(selected = category == cat, onClick = { category = if (category == cat) "" else cat }, label = { Text(cat, fontSize = 11.sp) })
                    }
                }
            }
        },
        confirmButton = {
            Button(onClick = { onSave(clip.copy(content = content, category = category)) }) { Text("Save") }
        },
        dismissButton = {
            Row {
                TextButton(onClick = { onSplitLines(content) }) { Text("Split Lines") }
                TextButton(onClick = onDismiss) { Text("Cancel") }
            }
        }
    )
}

@Composable
private fun SnippetsTab(db: ClipDatabaseHelper, onCopyExpanded: (String) -> Unit) {
    var snippets by remember { mutableStateOf(db.getSnippets()) }
    var title by remember { mutableStateOf("") }
    var body by remember { mutableStateOf("") }

    Column(Modifier.fillMaxSize().padding(14.dp)) {
        Text("REUSABLE SNIPPETS ({{date}} {{time}})", fontSize = 11.sp, fontWeight = FontWeight.Bold, color = EmeraldAccent)
        Spacer(Modifier.height(8.dp))
        OutlinedTextField(value = title, onValueChange = { title = it }, label = { Text("Title") }, singleLine = true, modifier = Modifier.fillMaxWidth())
        Spacer(Modifier.height(6.dp))
        OutlinedTextField(value = body, onValueChange = { body = it }, label = { Text("Template body") }, modifier = Modifier.fillMaxWidth().height(92.dp))
        Spacer(Modifier.height(8.dp))
        Button(onClick = {
            if (title.isNotBlank() && body.isNotBlank()) {
                db.saveSnippet(SnippetItem(title = title.trim(), content = body))
                title = ""; body = ""
                snippets = db.getSnippets()
            }
        }, modifier = Modifier.fillMaxWidth()) { Text("Save Snippet") }

        Spacer(Modifier.height(12.dp))
        LazyColumn(verticalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.weight(1f)) {
            items(snippets, key = { it.id }) { sn ->
                Surface(shape = RoundedCornerShape(10.dp), color = MaterialTheme.colorScheme.surface, border = BorderStroke(1.dp, MaterialTheme.colorScheme.outline)) {
                    Row(Modifier.fillMaxWidth().padding(12.dp), verticalAlignment = Alignment.CenterVertically) {
                        Column(Modifier.weight(1f)) {
                            Text(sn.title, fontWeight = FontWeight.Bold, fontSize = 14.sp)
                            Text(sn.content, maxLines = 2, overflow = TextOverflow.Ellipsis, fontSize = 12.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                        IconButton(onClick = { onCopyExpanded(TextTransformEngine.expandSnippetVariables(sn.content)) }) {
                            Icon(Icons.Outlined.ContentCopy, contentDescription = "Copy expanded")
                        }
                        IconButton(onClick = { db.deleteSnippet(sn.id); snippets = db.getSnippets() }) {
                            Icon(Icons.Outlined.Delete, contentDescription = "Delete")
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun SettingsTab(
    db: ClipDatabaseHelper,
    settings: SettingsStore,
    colConfig: ExportColumnConfig,
    onColConfigChange: (ExportColumnConfig) -> Unit,
    onShowOnboarding: () -> Unit,
    onToggleBubble: (Boolean) -> Boolean,
    onTogglePersistentNotif: (Boolean) -> Unit,
    onOpenAccessibilitySettings: () -> Unit,
    onShowQr: () -> Unit,
    onScanQr: () -> Unit,
    onTestConnection: () -> Unit,
    onExportJson: () -> Unit,
    onImportJson: () -> Unit,
    onExportCsv: () -> Unit,
    onManualUpdateCheck: () -> Unit
) {
    var sheetUrl by remember { mutableStateOf(settings.sheetWebAppUrl) }
    var sheetToken by remember { mutableStateOf(settings.sheetSecretToken) }
    var sheetTab by remember { mutableStateOf(settings.sheetTabName) }
    var sheetCol by remember { mutableStateOf(settings.sheetStartColumn) }
    var autoSend by remember { mutableStateOf(settings.autoSendToSheet) }
    var bubbleOn by remember { mutableStateOf(settings.floatingBubbleEnabled) }
    var notifOn by remember { mutableStateOf(settings.persistentNotificationEnabled) }
    var ignoreOtp by remember { mutableStateOf(settings.ignorePasswordsAndOtp) }
    var githubRepo by remember { mutableStateOf(settings.gitHubRepo) }
    var customUpdateUrl by remember { mutableStateOf(settings.customUpdateUrl) }
    var autoCheck by remember { mutableStateOf(settings.autoCheckUpdates) }
    val stats = remember { db.getStatistics() }

    Column(
        Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(14.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        // Statistics Summary Card
        SectionCard("STATISTICS") {
            Text("Today: ${stats.today}  |  Total: ${stats.total}  |  Synced: ${stats.synced}", fontWeight = FontWeight.SemiBold, fontSize = 13.sp)
            Text("PC: ${stats.pcCount}  |  Android: ${stats.androidCount}  |  Pinned: ${stats.pinned}", fontSize = 12.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }

        // Android 10+ Capture Methods
        SectionCard("ANDROID 10+ CAPTURE METHODS") {
            SwitchRow("Floating Capture Bubble", bubbleOn) { v -> if (onToggleBubble(v)) bubbleOn = v }
            SwitchRow("Persistent Notification Actions", notifOn) { v -> notifOn = v; onTogglePersistentNotif(v) }
            SwitchRow("Ignore Password & OTP Strings", ignoreOtp) { v -> ignoreOtp = v; settings.ignorePasswordsAndOtp = v }
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedButton(onClick = onOpenAccessibilitySettings, modifier = Modifier.weight(1f)) { Text("Accessibility (Opt)", fontSize = 12.sp) }
                OutlinedButton(onClick = onShowOnboarding, modifier = Modifier.weight(1f)) { Text("Capture Guide", fontSize = 12.sp) }
            }
        }

        // Export Columns
        SectionCard("EXPORT & SYNC COLUMNS") {
            SwitchRow("Content", colConfig.includeContent) { onColConfigChange(colConfig.copy(includeContent = it)) }
            SwitchRow("Timestamp", colConfig.includeTimestamp) { onColConfigChange(colConfig.copy(includeTimestamp = it)) }
            SwitchRow("Source App", colConfig.includeSourceApp) { onColConfigChange(colConfig.copy(includeSourceApp = it)) }
            SwitchRow("Device (PC or Android)", colConfig.includeDevice) { onColConfigChange(colConfig.copy(includeDevice = it)) }
            SwitchRow("Category", colConfig.includeCategory) { onColConfigChange(colConfig.copy(includeCategory = it)) }
        }

        // Google Sheets Direct Sync
        SectionCard("GOOGLE SHEETS SYNC") {
            OutlinedTextField(value = sheetUrl, onValueChange = { sheetUrl = it; settings.sheetWebAppUrl = it }, label = { Text("Apps Script Web App URL") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            OutlinedTextField(value = sheetToken, onValueChange = { sheetToken = it; settings.sheetSecretToken = it }, label = { Text("Secret Token") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedTextField(value = sheetTab, onValueChange = { sheetTab = it; settings.sheetTabName = it }, label = { Text("Tab Name") }, singleLine = true, modifier = Modifier.weight(1.4f))
                OutlinedTextField(value = sheetCol, onValueChange = { sheetCol = it; settings.sheetStartColumn = it }, label = { Text("Start Col") }, singleLine = true, modifier = Modifier.weight(0.6f))
            }
            SwitchRow("Auto-send every new clip (2s debounce)", autoSend) { autoSend = it; settings.autoSendToSheet = it }
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Button(onClick = onTestConnection, modifier = Modifier.weight(1f)) { Text("Test", fontSize = 12.sp) }
                OutlinedButton(onClick = onScanQr, modifier = Modifier.weight(1f)) { Text("Scan QR", fontSize = 12.sp) }
                OutlinedButton(onClick = onShowQr, modifier = Modifier.weight(1f)) { Text("Show QR", fontSize = 12.sp) }
            }
        }

        // Backup & Export
        SectionCard("BACKUP & EXPORT") {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedButton(onClick = onExportJson, modifier = Modifier.weight(1f)) { Text("Export JSON", fontSize = 12.sp) }
                OutlinedButton(onClick = onImportJson, modifier = Modifier.weight(1f)) { Text("Import JSON", fontSize = 12.sp) }
                OutlinedButton(onClick = onExportCsv, modifier = Modifier.weight(1f)) { Text("CSV", fontSize = 12.sp) }
            }
        }

        // Auto-Update & About
        SectionCard("UPDATES & ABOUT") {
            SwitchRow("Auto-check updates on startup (24h)", autoCheck) { autoCheck = it; settings.autoCheckUpdates = it }
            OutlinedTextField(value = githubRepo, onValueChange = { githubRepo = it; settings.gitHubRepo = it }, label = { Text("GitHub Repository (Primary)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            OutlinedTextField(value = customUpdateUrl, onValueChange = { customUpdateUrl = it; settings.customUpdateUrl = it }, label = { Text("Custom update.json URL (Fallback)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            Button(onClick = onManualUpdateCheck, modifier = Modifier.fillMaxWidth()) { Text("Check for Updates") }
            Text(
                "LEHA ClipSheet v${BuildConfig.VERSION_NAME} (versionCode ${BuildConfig.VERSION_CODE})  |  MIT License  |  Copyright (c) 2026 LEHA",
                fontSize = 11.5.sp,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        }
    }
}

@Composable
private fun SectionCard(title: String, content: @Composable ColumnScope.() -> Unit) {
    Surface(shape = RoundedCornerShape(12.dp), color = MaterialTheme.colorScheme.surface, border = BorderStroke(1.dp, MaterialTheme.colorScheme.outline)) {
        Column(Modifier.fillMaxWidth().padding(14.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(title, fontSize = 11.sp, fontWeight = FontWeight.Bold, color = EmeraldAccent)
            content()
        }
    }
}

@Composable
private fun SwitchRow(label: String, checked: Boolean, onChange: (Boolean) -> Unit) {
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.SpaceBetween) {
        Text(label, fontSize = 13.5.sp, modifier = Modifier.weight(1f))
        Switch(checked = checked, onCheckedChange = onChange)
    }
}

private fun shareTextFile(context: Context, fileName: String, content: String, mime: String) {
    val dir = File(context.filesDir, "exports").apply { mkdirs() }
    val out = File(dir, fileName).apply { writeText(content) }
    val uri = FileProvider.getUriForFile(context, "${context.packageName}.fileprovider", out)
    val intent = Intent(Intent.ACTION_SEND).apply {
        type = mime
        putExtra(Intent.EXTRA_STREAM, uri)
        addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
    }
    context.startActivity(Intent.createChooser(intent, "Export $fileName"))
}

private fun launchApkInstaller(context: Context, apkFile: File) {
    val uri = FileProvider.getUriForFile(context, "${context.packageName}.fileprovider", apkFile)
    val intent = Intent(Intent.ACTION_VIEW).apply {
        setDataAndType(uri, "application/vnd.android.package-archive")
        addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
    }
    context.startActivity(intent)
}
