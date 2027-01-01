// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.service

import android.app.Activity
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.widget.Toast
import com.leha.clipsheet.data.ClipDatabaseHelper

class ShareReceiverActivity : Activity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        handleShareIntent(intent)
        finish()
    }

    private fun handleShareIntent(intent: Intent?) {
        if (intent?.action != Intent.ACTION_SEND) return
        val mime = intent.type.orEmpty()
        if (mime.startsWith("text/")) {
            val sharedText = intent.getStringExtra(Intent.EXTRA_TEXT)?.trim().orEmpty()
            if (sharedText.isNotBlank()) {
                ClipboardIngestManager.saveTextClip(this, sharedText, "Share Sheet", showToast = true)
            }
        } else if (mime.startsWith("image/")) {
            val uri: Uri? = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                intent.getParcelableExtra(Intent.EXTRA_STREAM, Uri::class.java)
            } else {
                @Suppress("DEPRECATION")
                intent.getParcelableExtra(Intent.EXTRA_STREAM)
            }
            if (uri != null) {
                ClipDatabaseHelper(this).insertClip(
                    content = "[Image] ${uri.lastPathSegment ?: "shared_image"}",
                    contentType = "image",
                    sourceApp = "Share Sheet",
                    device = "Android",
                    imagePath = uri.toString()
                )
                Toast.makeText(this, "Image reference saved to LEHA ClipSheet.", Toast.LENGTH_SHORT).show()
            }
        }
    }
}
