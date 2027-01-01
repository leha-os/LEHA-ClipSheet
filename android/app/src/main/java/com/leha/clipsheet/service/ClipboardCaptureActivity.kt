// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.service

import android.app.Activity
import android.os.Bundle

class ClipboardCaptureActivity : Activity() {
    private var captured = false

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus && !captured) {
            captured = true
            val src = intent.getStringExtra("source") ?: "Quick Capture"
            ClipboardIngestManager.ingestFromSystemClipboard(this, src, showToast = true)
            finish()
        }
    }
}
