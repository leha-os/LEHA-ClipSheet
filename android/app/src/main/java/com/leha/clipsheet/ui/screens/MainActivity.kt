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
import android.graphics.BitmapFactory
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
import androidx.compose.foundation.horizontalScroll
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
import androidx.compose.ui.layout.ContentScale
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
    var currentTab by remember { mutableIntStateOf(0) } // 0=Lịch sử, 1=Snippets, 2=Cài đặt
    var capturePaused by remember { mutableStateOf(settings.capturePaused) }

    var searchQuery by remember { mutableStateOf("") }
    var activeFilter by remember { mutableStateOf("Tất cả") }
    var activeDevice by remember { mutableStateOf("Tất cả") }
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
        val mappedFilter = when (activeFilter) {
            "Đã ghim" -> "Pinned"
            "Hôm nay" -> "Today"
            "Chưa đồng bộ" -> "Unsynced"
            else -> activeFilter
        }
        val mappedDevice = if (activeDevice == "Tất cả") "All" else activeDevice
        clips = db.queryClips(search = searchQuery, filter = mappedFilter, device = mappedDevice)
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
                Toast.makeText(context, "Đã đồng bộ cấu hình Google Sheet qua QR.", Toast.LENGTH_SHORT).show()
            } else {
                Toast.makeText(context, "Mã QR không hợp lệ.", Toast.LENGTH_SHORT).show()
            }
        }
    }

    val importJsonLauncher = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri: Uri? ->
        if (uri != null) {
            try {
                val text = context.contentResolver.openInputStream(uri)?.bufferedReader()?.readText().orEmpty()
                val count = db.importBackupJson(text)
                reloadClips()
                Toast.makeText(context, "Đã nhập $count mục.", Toast.LENGTH_SHORT).show()
            } catch (e: Exception) {
                Toast.makeText(context, "Lỗi nhập JSON: ${e.message}", Toast.LENGTH_SHORT).show()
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
                                    text = if (capturePaused) "TẠM DỪNG" else "SẴN SÀNG",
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
                            Icon(if (capturePaused) Icons.Outlined.PlayArrow else Icons.Outlined.Pause, contentDescription = "Tạm dừng hoặc tiếp tục")
                        }
                        IconButton(onClick = {
                            darkMode = !darkMode
                            settings.darkMode = darkMode
                        }) {
                            Icon(if (darkMode) Icons.Outlined.LightMode else Icons.Outlined.DarkMode, contentDescription = "Đổi giao diện")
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
                        icon = { Icon(Icons.Outlined.History, contentDescription = "Lịch sử") },
                        label = { Text("Lịch sử") }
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
                        icon = { Icon(Icons.Outlined.Settings, contentDescription = "Cài đặt") },
                        label = { Text("Cài đặt") }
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
                            ClipboardIngestManager.ingestFromSystemClipboard(context, "Nút trong app", showToast = true)
                            reloadClips()
                        },
                        onCopyAsRows = {
                            val chosen = clips.filter { it.id in selectedIds }.ifEmpty { clips }
                            if (chosen.isEmpty()) return@HistoryTab
                            val tsv = SheetFormatter.formatAsTsvRows(chosen, colConfig)
                            copyToClipboardSelf(tsv)
                            db.markExported(chosen.map { it.id })
                            reloadClips()
                            scope.launch { snackbarHostState.showSnackbar("Đã copy ${chosen.size} dòng, dán vào Sheet bằng Ctrl+V") }
                        },
                        onCopySingleCell = {
                            val chosen = clips.filter { it.id in selectedIds }.ifEmpty { clips }
                            if (chosen.isEmpty()) return@HistoryTab
                            copyToClipboardSelf(SheetFormatter.formatAsSingleCell(chosen))
                            scope.launch { snackbarHostState.showSnackbar("Đã copy ${chosen.size} mục vào 1 ô") }
                        },
                        onCopyNumbered = {
                            val chosen = clips.filter { it.id in selectedIds }.ifEmpty { clips }
                            if (chosen.isEmpty()) return@HistoryTab
                            copyToClipboardSelf(SheetFormatter.formatAsNumberedList(chosen))
                            scope.launch { snackbarHostState.showSnackbar("Đã copy ${chosen.size} mục dạng đánh số") }
                        },
                        onSendToSheet = {
                            val chosen = clips.filter { it.id in selectedIds }.ifEmpty { db.getUnsyncedClips() }
                            if (chosen.isEmpty()) {
                                scope.launch { snackbarHostState.showSnackbar("Không có mục cần đồng bộ.") }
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
                            db.insertClip(merged, "text", "Gộp ClipSheet", "Android")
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
                            scope.launch { snackbarHostState.showSnackbar("Đã copy snippet kèm ngày/giờ hiện tại.") }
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
                                Toast.makeText(context, "Hãy bật quyền Hiển thị trên ứng dụng khác rồi gạt lại.", Toast.LENGTH_LONG).show()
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
                                setPrompt("Quét mã QR cấu hình LEHA ClipSheet từ PC")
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
                                    res.error != null -> snackbarHostState.showSnackbar("Kiểm tra cập nhật thất bại: ${res.error}")
                                    res.hasUpdate && res.manifest != null -> updateManifest = res.manifest
                                    else -> snackbarHostState.showSnackbar("Bạn đang dùng bản mới nhất v${BuildConfig.VERSION_NAME}")
                                }
                            }
                        }
                    )
                }
            }
        }

        // Obsidian-style Collapsible Code/Clip Inspector Modal with Line Numbers, Wrap, Zoom & Image Preview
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
                onCopyText = { txt ->
                    copyToClipboardSelf(txt)
                    Toast.makeText(context, "Đã copy nội dung.", Toast.LENGTH_SHORT).show()
                },
                onSplitLines = { text ->
                    val lines = text.lines().map { it.trim() }.filter { it.isNotEmpty() }
                    lines.forEach { line ->
                        db.insertClip(line, TextTransformEngine.detectContentType(line), "Tách dòng", "Android", clip.category)
                    }
                    reloadClips()
                    editingClip = null
                }
            )
        }

        if (showQrDialog) {
            val payload = remember { SheetSyncClient.serializeQrConfig(settings) }
            val qrBmp = remember(payload) { QrTransferHelper.generateQrBitmap(payload, 512) }
            AlertDialog(
                onDismissRequest = { showQrDialog = false },
                title = { Text("Mã QR cấu hình Google Sheet") },
                text = {
                    Column(horizontalAlignment = Alignment.CenterHorizontally, modifier = Modifier.fillMaxWidth()) {
                        qrBmp?.let {
                            Surface(color = Color.White, shape = RoundedCornerShape(10.dp), modifier = Modifier.padding(8.dp)) {
                                Image(bitmap = it.asImageBitmap(), contentDescription = "Mã QR", modifier = Modifier.size(220.dp).padding(8.dp))
                            }
                        }
                        Spacer(Modifier.height(8.dp))
                        Text("Quét mã QR để ghép cấu hình hoặc copy JSON sang Windows.", fontSize = 12.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                },
                confirmButton = {
                    TextButton(onClick = {
                        copyToClipboardSelf(payload)
                        showQrDialog = false
                        Toast.makeText(context, "Đã copy JSON cấu hình.", Toast.LENGTH_SHORT).show()
                    }) { Text("Copy JSON") }
                },
                dismissButton = {
                    TextButton(onClick = { showQrDialog = false }) { Text("Đóng") }
                }
            )
        }

        if (showOnboarding) {
            AlertDialog(
                onDismissRequest = { },
                title = { Text("Chào mừng đến với LEHA ClipSheet", fontWeight = FontWeight.Bold) },
                text = {
                    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text("Từ Android 10+, hệ thống chặn đọc clipboard ngầm để bảo vệ riêng tư. Dùng các cách sau:", fontSize = 13.sp)
                        Text("1. Share Sheet: Nhấn Chia sẻ -> Chia sẻ tới LEHA ClipSheet từ mọi app.", fontSize = 12.5.sp)
                        Text("2. Bong bóng nổi: Chạm sau khi copy để lưu; nhấn giữ để gửi các mục chưa đồng bộ lên Sheet.", fontSize = 12.5.sp)
                        Text("3. Ô Cài đặt nhanh: Kéo thanh trạng thái và chạm Lưu ClipSheet.", fontSize = 12.5.sp)
                        Text("4. Nút trong app & Thông báo: Dán từ clipboard hoặc thao tác trực tiếp trên thông báo.", fontSize = 12.5.sp)
                        Text("5. Trợ năng (tùy chọn): Mặc định tắt, chỉ bật nếu bạn cần.", fontSize = 12.5.sp)
                    }
                },
                confirmButton = {
                    Button(onClick = {
                        settings.onboardingCompleted = true
                        showOnboarding = false
                    }) { Text("Bắt đầu") }
                }
            )
        }

        updateManifest?.let { manifest ->
            AlertDialog(
                onDismissRequest = { if (!manifest.forceUpdate && downloadProgress == null) updateManifest = null },
                title = { Text("Có bản cập nhật v${manifest.versionName}", fontWeight = FontWeight.Bold) },
                text = {
                    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text("Ngày phát hành: ${manifest.releaseDate}", fontSize = 12.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        manifest.highlights.forEach { h -> Text("- $h", fontSize = 13.sp) }
                        downloadProgress?.let { p ->
                            Spacer(Modifier.height(6.dp))
                            LinearProgressIndicator(progress = { p }, modifier = Modifier.fillMaxWidth())
                            Text("Đang tải & kiểm tra SHA-256... ${(p * 100).toInt()}%", fontSize = 12.sp)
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
                                    Toast.makeText(context, err.message ?: "Cập nhật thất bại.", Toast.LENGTH_LONG).show()
                                }
                            }
                        }
                    ) { Text("Cập nhật ngay") }
                },
                dismissButton = {
                    if (!manifest.forceUpdate && downloadProgress == null) {
                        Row {
                            TextButton(onClick = {
                                settings.skippedVersion = manifest.versionName
                                updateManifest = null
                            }) { Text("Bỏ qua bản này") }
                            TextButton(onClick = { updateManifest = null }) { Text("Để sau") }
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
        Button(
            onClick = onPasteFromClipboard,
            modifier = Modifier.fillMaxWidth().height(50.dp),
            shape = RoundedCornerShape(10.dp)
        ) {
            Icon(Icons.Outlined.ContentPaste, contentDescription = null)
            Spacer(Modifier.width(8.dp))
            Text("Dán từ clipboard", fontWeight = FontWeight.Bold, fontSize = 15.sp)
        }

        Spacer(Modifier.height(10.dp))

        OutlinedTextField(
            value = searchQuery,
            onValueChange = onSearchChange,
            placeholder = { Text("Tìm nội dung, ứng dụng, danh mục...") },
            leadingIcon = { Icon(Icons.Outlined.Search, contentDescription = null) },
            singleLine = true,
            modifier = Modifier.fillMaxWidth(),
            shape = RoundedCornerShape(10.dp)
        )

        Spacer(Modifier.height(8.dp))

        val filters = listOf("Tất cả", "Text", "Link", "Image", "Đã ghim", "Hôm nay", "Chưa đồng bộ")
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
                    selected = activeDevice != "Tất cả",
                    onClick = {
                        onDeviceChange(when (activeDevice) { "Tất cả" -> "PC"; "PC" -> "Android"; else -> "Tất cả" })
                    },
                    label = { Text("Thiết bị: $activeDevice", fontSize = 12.sp) }
                )
            }
        }

        Row(
            modifier = Modifier.fillMaxWidth().padding(vertical = 6.dp),
            horizontalArrangement = Arrangement.spacedBy(6.dp)
        ) {
            Button(
                onClick = onCopyAsRows,
                modifier = Modifier.weight(1f),
                contentPadding = PaddingValues(horizontal = 10.dp, vertical = 8.dp)
            ) {
                Text("Copy thành hàng (${selectedIds.size.takeIf { it > 0 } ?: clips.size})", fontSize = 12.5.sp, fontWeight = FontWeight.SemiBold)
            }
            OutlinedButton(
                onClick = onSendToSheet,
                modifier = Modifier.weight(1f),
                contentPadding = PaddingValues(horizontal = 10.dp, vertical = 8.dp)
            ) {
                Text("Gửi lên Sheet", fontSize = 12.5.sp, fontWeight = FontWeight.SemiBold)
            }
        }

        LazyRow(horizontalArrangement = Arrangement.spacedBy(6.dp), modifier = Modifier.padding(bottom = 6.dp)) {
            item {
                AssistChip(onClick = {
                    onSelectionChange(if (selectedIds.size == clips.size) emptySet() else clips.map { it.id }.toSet())
                }, label = { Text(if (selectedIds.size == clips.size && clips.isNotEmpty()) "Bỏ chọn" else "Chọn tất cả", fontSize = 11.sp) })
            }
            item { AssistChip(onClick = onCopySingleCell, label = { Text("Gộp 1 ô", fontSize = 11.sp) }) }
            item { AssistChip(onClick = onCopyNumbered, label = { Text("1. 2. 3.", fontSize = 11.sp) }) }
            if (selectedIds.size >= 2) {
                item { AssistChip(onClick = onMergeSelected, label = { Text("Gộp mục", fontSize = 11.sp) }) }
            }
            item { AssistChip(onClick = onClearUnpinned, label = { Text("Xóa chưa ghim", fontSize = 11.sp) }) }
        }

        PullToRefreshBox(
            isRefreshing = isRefreshing,
            onRefresh = onRefresh,
            modifier = Modifier.weight(1f)
        ) {
            if (clips.isEmpty()) {
                Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                    Text("Chưa có mục nào. Bấm Dán từ clipboard hoặc chia sẻ từ ứng dụng khác.", color = MaterialTheme.colorScheme.onSurfaceVariant, fontSize = 13.sp)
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
                                    Text(if (isPin) "GHIM" else "XÓA", color = Color.White, fontWeight = FontWeight.Bold, fontSize = 12.sp)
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
                    Text("${item.content.length} ký tự", fontSize = 11.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    val syncLabel = when (item.syncStatus) {
                        "synced" -> "ĐÃ LÊN SHEET"
                        "failed" -> "LỖI"
                        else -> "CHỜ ĐỒNG BỘ"
                    }
                    Text(syncLabel, fontSize = 10.sp, fontWeight = FontWeight.Bold, color = when (item.syncStatus) {
                        "synced" -> EmeraldAccent
                        "failed" -> Color(0xFFEF4444)
                        else -> Color(0xFFF59E0B)
                    })
                    if (item.pinned) Text("GHIM", fontSize = 10.sp, fontWeight = FontWeight.Bold, color = Color(0xFFF59E0B))
                    if (item.exported) Text("ĐÃ XUẤT", fontSize = 10.sp, fontWeight = FontWeight.Bold, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
            }
            Column {
                onMoveUp?.let {
                    IconButton(onClick = it, modifier = Modifier.size(28.dp)) {
                        Icon(Icons.Outlined.KeyboardArrowUp, contentDescription = "Lên", modifier = Modifier.size(18.dp))
                    }
                }
                onMoveDown?.let {
                    IconButton(onClick = it, modifier = Modifier.size(28.dp)) {
                        Icon(Icons.Outlined.KeyboardArrowDown, contentDescription = "Xuống", modifier = Modifier.size(18.dp))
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
    onCopyText: (String) -> Unit,
    onSplitLines: (String) -> Unit
) {
    var content by remember { mutableStateOf(clip.content) }
    var category by remember { mutableStateOf(clip.category) }
    var collapsed by remember { mutableStateOf(false) }
    var wrapText by remember { mutableStateOf(true) }
    var fontSizeSp by remember { mutableFloatStateOf(13f) }

    val lineList = remember(content) { content.split("\n") }
    val imageBitmap = remember(clip.imagePath) {
        if (clip.contentType == "image" && clip.imagePath.isNotBlank()) {
            try {
                val f = File(clip.imagePath)
                if (f.exists()) BitmapFactory.decodeFile(f.absolutePath) else null
            } catch (_: Exception) { null }
        } else null
    }

    AlertDialog(
        onDismissRequest = onDismiss,
        title = {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                Text("Xem trước & chỉnh sửa", fontWeight = FontWeight.Bold, fontSize = 16.sp)
                Text("${content.length} ký tự", fontSize = 12.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                // Obsidian-style collapsible code/clip card
                Surface(
                    shape = RoundedCornerShape(8.dp),
                    color = MaterialTheme.colorScheme.background,
                    border = BorderStroke(1.dp, MaterialTheme.colorScheme.outline)
                ) {
                    Column {
                        Row(
                            Modifier.fillMaxWidth().background(MaterialTheme.colorScheme.surfaceVariant).padding(horizontal = 8.dp, vertical = 4.dp),
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            IconButton(onClick = { collapsed = !collapsed }, modifier = Modifier.size(28.dp)) {
                                Icon(
                                    if (collapsed) Icons.Outlined.ChevronRight else Icons.Outlined.ExpandMore,
                                    contentDescription = "Thu gọn hoặc mở rộng",
                                    modifier = Modifier.size(18.dp)
                                )
                            }
                            Text(clip.contentType.uppercase(), fontFamily = FontFamily.Monospace, fontSize = 11.sp, fontWeight = FontWeight.Bold, color = EmeraldAccent)
                            Spacer(Modifier.width(6.dp))
                            Text("${lineList.size} lines", fontFamily = FontFamily.Monospace, fontSize = 11.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            Spacer(Modifier.weight(1f))
                            TextButton(onClick = { wrapText = !wrapText }, contentPadding = PaddingValues(horizontal = 6.dp, vertical = 0.dp)) {
                                Text(if (wrapText) "Wrap" else "NoWrap", fontSize = 10.5.sp)
                            }
                            TextButton(onClick = { fontSizeSp = (fontSizeSp - 1.5f).coerceAtLeast(10f) }, contentPadding = PaddingValues(horizontal = 4.dp, vertical = 0.dp)) {
                                Text("A-", fontSize = 10.5.sp)
                            }
                            TextButton(onClick = { fontSizeSp = (fontSizeSp + 1.5f).coerceAtMost(22f) }, contentPadding = PaddingValues(horizontal = 4.dp, vertical = 0.dp)) {
                                Text("A+", fontSize = 10.5.sp)
                            }
                            IconButton(onClick = { onCopyText(content) }, modifier = Modifier.size(28.dp)) {
                                Icon(Icons.Outlined.ContentCopy, contentDescription = "Copy", modifier = Modifier.size(16.dp))
                            }
                        }

                        if (!collapsed) {
                            if (imageBitmap != null) {
                                Image(
                                    bitmap = imageBitmap.asImageBitmap(),
                                    contentDescription = "Ảnh xem trước",
                                    contentScale = ContentScale.Fit,
                                    modifier = Modifier.fillMaxWidth().heightIn(max = 220.dp).padding(8.dp)
                                )
                            }
                            Row(Modifier.fillMaxWidth().heightIn(min = 120.dp, max = 230.dp)) {
                                Column(
                                    Modifier.background(MaterialTheme.colorScheme.surface).padding(horizontal = 6.dp, vertical = 10.dp),
                                    horizontalAlignment = Alignment.End
                                ) {
                                    lineList.forEachIndexed { idx, _ ->
                                        Text("${idx + 1}", fontFamily = FontFamily.Monospace, fontSize = fontSizeSp.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
                                    }
                                }
                                VerticalDivider(color = MaterialTheme.colorScheme.outline)
                                val editorModifier = if (wrapText) {
                                    Modifier.weight(1f).fillMaxHeight()
                                } else {
                                    Modifier.weight(1f).fillMaxHeight().horizontalScroll(rememberScrollState())
                                }
                                OutlinedTextField(
                                    value = content,
                                    onValueChange = { content = it },
                                    modifier = editorModifier,
                                    textStyle = LocalTextStyle.current.copy(fontFamily = FontFamily.Monospace, fontSize = fontSizeSp.sp)
                                )
                            }
                        }
                    }
                }

                Text("Biến đổi văn bản", fontSize = 11.sp, fontWeight = FontWeight.Bold, color = MaterialTheme.colorScheme.onSurfaceVariant)
                LazyRow(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    items(TextTransformType.entries) { t ->
                        AssistChip(onClick = { content = TextTransformEngine.apply(content, t) }, label = { Text(t.label, fontSize = 11.sp) })
                    }
                }
                Text("Danh mục", fontSize = 11.sp, fontWeight = FontWeight.Bold, color = MaterialTheme.colorScheme.onSurfaceVariant)
                LazyRow(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    items(categories) { cat ->
                        FilterChip(selected = category == cat, onClick = { category = if (category == cat) "" else cat }, label = { Text(cat, fontSize = 11.sp) })
                    }
                }
            }
        },
        confirmButton = {
            Button(onClick = { onSave(clip.copy(content = content, category = category)) }) { Text("Lưu") }
        },
        dismissButton = {
            Row {
                TextButton(onClick = { onSplitLines(content) }) { Text("Tách dòng") }
                TextButton(onClick = onDismiss) { Text("Hủy") }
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
        Text("SNIPPETS MẪU ({{date}} {{time}})", fontSize = 11.sp, fontWeight = FontWeight.Bold, color = EmeraldAccent)
        Spacer(Modifier.height(8.dp))
        OutlinedTextField(value = title, onValueChange = { title = it }, label = { Text("Tiêu đề") }, singleLine = true, modifier = Modifier.fillMaxWidth())
        Spacer(Modifier.height(6.dp))
        OutlinedTextField(value = body, onValueChange = { body = it }, label = { Text("Nội dung mẫu") }, modifier = Modifier.fillMaxWidth().height(92.dp))
        Spacer(Modifier.height(8.dp))
        Button(onClick = {
            if (title.isNotBlank() && body.isNotBlank()) {
                db.saveSnippet(SnippetItem(title = title.trim(), content = body))
                title = ""; body = ""
                snippets = db.getSnippets()
            }
        }, modifier = Modifier.fillMaxWidth()) { Text("Lưu Snippet") }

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
                            Icon(Icons.Outlined.ContentCopy, contentDescription = "Copy")
                        }
                        IconButton(onClick = { db.deleteSnippet(sn.id); snippets = db.getSnippets() }) {
                            Icon(Icons.Outlined.Delete, contentDescription = "Xóa")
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
    var customUpdateUrl by remember { mutableStateOf(settings.customUpdateUrl) }
    var autoCheck by remember { mutableStateOf(settings.autoCheckUpdates) }
    val stats = remember { db.getStatistics() }

    Column(
        Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(14.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        SectionCard("THỐNG KÊ") {
            Text("Hôm nay: ${stats.today}  |  Tổng: ${stats.total}  |  Đã lên Sheet: ${stats.synced}", fontWeight = FontWeight.SemiBold, fontSize = 13.sp)
            Text("PC: ${stats.pcCount}  |  Android: ${stats.androidCount}  |  Đã ghim: ${stats.pinned}", fontSize = 12.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }

        SectionCard("CÁCH LƯU CLIPBOARD TRÊN ANDROID 10+") {
            SwitchRow("Bong bóng nổi (chạm lưu, giữ lâu gửi Sheet)", bubbleOn) { v -> if (onToggleBubble(v)) bubbleOn = v }
            SwitchRow("Thông báo cố định (Lưu & Gửi Sheet)", notifOn) { v -> notifOn = v; onTogglePersistentNotif(v) }
            SwitchRow("Bỏ qua chuỗi mật khẩu & mã OTP", ignoreOtp) { v -> ignoreOtp = v; settings.ignorePasswordsAndOtp = v }
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedButton(onClick = onOpenAccessibilitySettings, modifier = Modifier.weight(1f)) { Text("Trợ năng (Tùy chọn)", fontSize = 12.sp) }
                OutlinedButton(onClick = onShowOnboarding, modifier = Modifier.weight(1f)) { Text("Hướng dẫn", fontSize = 12.sp) }
            }
        }

        SectionCard("CỘT XUẤT & ĐỒNG BỘ") {
            SwitchRow("Nội dung", colConfig.includeContent) { onColConfigChange(colConfig.copy(includeContent = it)) }
            SwitchRow("Thời gian", colConfig.includeTimestamp) { onColConfigChange(colConfig.copy(includeTimestamp = it)) }
            SwitchRow("Ứng dụng nguồn", colConfig.includeSourceApp) { onColConfigChange(colConfig.copy(includeSourceApp = it)) }
            SwitchRow("Thiết bị (PC / Android)", colConfig.includeDevice) { onColConfigChange(colConfig.copy(includeDevice = it)) }
            SwitchRow("Danh mục", colConfig.includeCategory) { onColConfigChange(colConfig.copy(includeCategory = it)) }
        }

        SectionCard("ĐỒNG BỘ GOOGLE SHEET") {
            OutlinedTextField(value = sheetUrl, onValueChange = { sheetUrl = it; settings.sheetWebAppUrl = it }, label = { Text("Apps Script Web App URL") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            OutlinedTextField(value = sheetToken, onValueChange = { sheetToken = it; settings.sheetSecretToken = it }, label = { Text("Secret Token") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedTextField(value = sheetTab, onValueChange = { sheetTab = it; settings.sheetTabName = it }, label = { Text("Tên tab") }, singleLine = true, modifier = Modifier.weight(1.4f))
                OutlinedTextField(value = sheetCol, onValueChange = { sheetCol = it; settings.sheetStartColumn = it }, label = { Text("Cột đầu") }, singleLine = true, modifier = Modifier.weight(0.6f))
            }
            SwitchRow("Tự gửi mỗi mục mới (gom nhóm 2s)", autoSend) { autoSend = it; settings.autoSendToSheet = it }
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Button(onClick = onTestConnection, modifier = Modifier.weight(1f)) { Text("Kiểm tra", fontSize = 12.sp) }
                OutlinedButton(onClick = onScanQr, modifier = Modifier.weight(1f)) { Text("Quét QR", fontSize = 12.sp) }
                OutlinedButton(onClick = onShowQr, modifier = Modifier.weight(1f)) { Text("Hiện QR", fontSize = 12.sp) }
            }
        }

        SectionCard("SAO LƯU & XUẤT DỮ LIỆU") {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedButton(onClick = onExportJson, modifier = Modifier.weight(1f)) { Text("Xuất JSON", fontSize = 12.sp) }
                OutlinedButton(onClick = onImportJson, modifier = Modifier.weight(1f)) { Text("Nhập JSON", fontSize = 12.sp) }
                OutlinedButton(onClick = onExportCsv, modifier = Modifier.weight(1f)) { Text("CSV", fontSize = 12.sp) }
            }
        }

        SectionCard("CẬP NHẬT & GIỚI THIỆU") {
            SwitchRow("Tự động kiểm tra cập nhật khi mở", autoCheck) { autoCheck = it; settings.autoCheckUpdates = it }
            OutlinedTextField(value = customUpdateUrl, onValueChange = { customUpdateUrl = it; settings.customUpdateUrl = it }, label = { Text("URL update.json riêng (tùy chọn)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            Button(onClick = onManualUpdateCheck, modifier = Modifier.fillMaxWidth()) { Text("Kiểm tra bản cập nhật") }
            Text(
                "LEHA ClipSheet v${BuildConfig.VERSION_NAME} (versionCode ${BuildConfig.VERSION_CODE})  |  MIT License  |  LEHA",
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
    context.startActivity(Intent.createChooser(intent, "Xuất $fileName"))
}

private fun launchApkInstaller(context: Context, apkFile: File) {
    val uri = FileProvider.getUriForFile(context, "${context.packageName}.fileprovider", apkFile)
    val intent = Intent(Intent.ACTION_VIEW).apply {
        setDataAndType(uri, "application/vnd.android.package-archive")
        addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
    }
    context.startActivity(intent)
}
