// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.service

import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.widget.Toast
import com.leha.clipsheet.core.SheetSyncClient
import com.leha.clipsheet.core.TextTransformEngine
import com.leha.clipsheet.data.ClipDatabaseHelper
import com.leha.clipsheet.data.SettingsStore
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

object ClipboardIngestManager {
    const val ACTION_CLIPS_UPDATED = "com.leha.clipsheet.ACTION_CLIPS_UPDATED"
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private var autoSyncJob: Job? = null

    fun ingestFromSystemClipboard(context: Context, sourceLabel: String = "Clipboard", showToast: Boolean = true): Boolean {
        val settings = SettingsStore(context)
        if (settings.capturePaused) {
            if (showToast) showMainToast(context, "Capture is currently paused.")
            return false
        }
        val cm = context.getSystemService(Context.CLIPBOARD_SERVICE) as? ClipboardManager ?: return false
        val clip = cm.primaryClip
        if (clip == null || clip.itemCount == 0) {
            if (showToast) showMainToast(context, "Clipboard is empty.")
            return false
        }
        val text = clip.getItemAt(0).coerceToText(context)?.toString()?.trim().orEmpty()
        if (text.isBlank()) {
            if (showToast) showMainToast(context, "No text available in clipboard.")
            return false
        }
        if (text.hashCode().toString() == settings.lastSelfCopiedHash) {
            if (showToast) showMainToast(context, "Skipped clip copied from ClipSheet.")
            return false
        }
        return saveTextClip(context, text, sourceLabel, showToast)
    }

    fun saveTextClip(context: Context, text: String, sourceApp: String, showToast: Boolean = true): Boolean {
        val settings = SettingsStore(context)
        if (settings.capturePaused) return false
        if (settings.ignorePasswordsAndOtp && TextTransformEngine.looksLikePasswordOrOtp(text)) {
            if (showToast) showMainToast(context, "Skipped sensitive password or OTP string.")
            return false
        }

        val db = ClipDatabaseHelper(context)
        val latest = db.getLatestClip()
        if (latest != null && latest.content == text) {
            if (showToast) showMainToast(context, "Already saved as latest clip.")
            return false
        }

        val type = TextTransformEngine.detectContentType(text)
        db.insertClip(content = text, contentType = type, sourceApp = sourceApp, device = "Android")
        notifyUpdated(context)
        if (showToast) showMainToast(context, "Saved to LEHA ClipSheet.")

        if (settings.autoSendToSheet && settings.sheetWebAppUrl.isNotBlank()) {
            scheduleDebouncedSync(context.applicationContext)
        }
        return true
    }

    fun scheduleDebouncedSync(context: Context) {
        autoSyncJob?.cancel()
        autoSyncJob = scope.launch {
            delay(2000)
            syncUnsyncedNow(context, showToast = false)
        }
    }

    fun syncUnsyncedNow(context: Context, showToast: Boolean = true) {
        scope.launch {
            val db = ClipDatabaseHelper(context)
            val settings = SettingsStore(context)
            val pending = db.getUnsyncedClips()
            if (pending.isEmpty()) {
                if (showToast) showMainToast(context, "All items are already synced.")
                return@launch
            }
            val outcome = SheetSyncClient.sendItems(settings, pending)
            if (outcome.success) {
                db.updateSyncStatus(pending.map { it.id }, "synced")
            } else {
                db.updateSyncStatus(pending.map { it.id }, "failed", outcome.message)
            }
            notifyUpdated(context)
            if (showToast) showMainToast(context, outcome.message)
        }
    }

    private fun notifyUpdated(context: Context) {
        context.sendBroadcast(Intent(ACTION_CLIPS_UPDATED).setPackage(context.packageName))
    }

    private fun showMainToast(context: Context, message: String) {
        CoroutineScope(Dispatchers.Main).launch {
            Toast.makeText(context.applicationContext, message, Toast.LENGTH_SHORT).show()
        }
    }
}
