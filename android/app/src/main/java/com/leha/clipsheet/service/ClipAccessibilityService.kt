// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.service

import android.accessibilityservice.AccessibilityService
import android.content.Intent
import android.view.accessibility.AccessibilityEvent
import com.leha.clipsheet.data.SettingsStore

class ClipAccessibilityService : AccessibilityService() {
    private var lastTriggerMs = 0L

    override fun onAccessibilityEvent(event: AccessibilityEvent?) {
        if (event == null) return
        val pkg = event.packageName?.toString().orEmpty()
        if (pkg == packageName) return
        if (SettingsStore(this).capturePaused) return

        val text = event.text?.joinToString(" ").orEmpty().lowercase()
        val looksLikeCopyToast = event.eventType == AccessibilityEvent.TYPE_NOTIFICATION_STATE_CHANGED &&
            (text.contains("copied") || text.contains("clipboard"))

        val now = System.currentTimeMillis()
        if (looksLikeCopyToast && now - lastTriggerMs > 1500L) {
            lastTriggerMs = now
            val captureIntent = Intent(this, ClipboardCaptureActivity::class.java).apply {
                addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                putExtra("source", pkg.substringAfterLast('.'))
            }
            startActivity(captureIntent)
        }
    }

    override fun onInterrupt() = Unit
}
