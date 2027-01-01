// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.data

import android.content.Context
import com.leha.clipsheet.BuildConfig

class SettingsStore(context: Context) {
    private val prefs = context.getSharedPreferences("leha_clipsheet_prefs", Context.MODE_PRIVATE)

    var darkMode: Boolean
        get() = prefs.getBoolean("dark_mode", true)
        set(v) = prefs.edit().putBoolean("dark_mode", v).apply()

    var onboardingCompleted: Boolean
        get() = prefs.getBoolean("onboarding_done", false)
        set(v) = prefs.edit().putBoolean("onboarding_done", v).apply()

    var capturePaused: Boolean
        get() = prefs.getBoolean("capture_paused", false)
        set(v) = prefs.edit().putBoolean("capture_paused", v).apply()

    var ignorePasswordsAndOtp: Boolean
        get() = prefs.getBoolean("ignore_otp", true)
        set(v) = prefs.edit().putBoolean("ignore_otp", v).apply()

    var autoExpireDays: Int
        get() = prefs.getInt("auto_expire_days", 30)
        set(v) = prefs.edit().putInt("auto_expire_days", v).apply()

    var floatingBubbleEnabled: Boolean
        get() = prefs.getBoolean("bubble_enabled", false)
        set(v) = prefs.edit().putBoolean("bubble_enabled", v).apply()

    var persistentNotificationEnabled: Boolean
        get() = prefs.getBoolean("persistent_notif", false)
        set(v) = prefs.edit().putBoolean("persistent_notif", v).apply()

    var sheetWebAppUrl: String
        get() = prefs.getString("sheet_url", "") ?: ""
        set(v) = prefs.edit().putString("sheet_url", v.trim()).apply()

    var sheetSecretToken: String
        get() = prefs.getString("sheet_token", "") ?: ""
        set(v) = prefs.edit().putString("sheet_token", v.trim()).apply()

    var sheetTabName: String
        get() = prefs.getString("sheet_tab", "ClipSheet") ?: "ClipSheet"
        set(v) = prefs.edit().putString("sheet_tab", v.trim().ifEmpty { "ClipSheet" }).apply()

    var sheetStartColumn: String
        get() = prefs.getString("sheet_start_col", "A") ?: "A"
        set(v) = prefs.edit().putString("sheet_start_col", v.trim().uppercase().ifEmpty { "A" }).apply()

    var autoSendToSheet: Boolean
        get() = prefs.getBoolean("auto_send_sheet", false)
        set(v) = prefs.edit().putBoolean("auto_send_sheet", v).apply()

    var exportColumns: ExportColumnConfig
        get() = ExportColumnConfig(
            includeContent = prefs.getBoolean("col_content", true),
            includeTimestamp = prefs.getBoolean("col_time", false),
            includeSourceApp = prefs.getBoolean("col_source", false),
            includeDevice = prefs.getBoolean("col_device", false),
            includeCategory = prefs.getBoolean("col_category", false)
        )
        set(v) {
            prefs.edit()
                .putBoolean("col_content", v.includeContent)
                .putBoolean("col_time", v.includeTimestamp)
                .putBoolean("col_source", v.includeSourceApp)
                .putBoolean("col_device", v.includeDevice)
                .putBoolean("col_category", v.includeCategory)
                .apply()
        }

    var gitHubRepo: String
        get() = prefs.getString("github_repo", BuildConfig.DEFAULT_GITHUB_REPO) ?: BuildConfig.DEFAULT_GITHUB_REPO
        set(v) = prefs.edit().putString("github_repo", v.trim()).apply()

    var customUpdateUrl: String
        get() = prefs.getString("custom_update_url", "") ?: ""
        set(v) = prefs.edit().putString("custom_update_url", v.trim()).apply()

    var autoCheckUpdates: Boolean
        get() = prefs.getBoolean("auto_check_updates", true)
        set(v) = prefs.edit().putBoolean("auto_check_updates", v).apply()

    var skippedVersion: String
        get() = prefs.getString("skipped_version", "") ?: ""
        set(v) = prefs.edit().putString("skipped_version", v).apply()

    var lastUpdateCheckMs: Long
        get() = prefs.getLong("last_update_check_ms", 0L)
        set(v) = prefs.edit().putLong("last_update_check_ms", v).apply()

    var lastSelfCopiedHash: String
        get() = prefs.getString("last_self_copy_hash", "") ?: ""
        set(v) = prefs.edit().putString("last_self_copy_hash", v).apply()
}
