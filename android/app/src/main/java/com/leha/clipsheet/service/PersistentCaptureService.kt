// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.service

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Intent
import android.os.IBinder
import androidx.core.app.NotificationCompat
import com.leha.clipsheet.R
import com.leha.clipsheet.ui.screens.MainActivity

class PersistentCaptureService : Service() {
    companion object {
        const val ACTION_SYNC_NOW = "com.leha.clipsheet.ACTION_SYNC_NOW"
    }

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent?.action == ACTION_SYNC_NOW) {
            ClipboardIngestManager.syncUnsyncedNow(applicationContext, showToast = true)
            return START_STICKY
        }
        startForeground(102, buildNotification())
        return START_STICKY
    }

    private fun buildNotification(): Notification {
        val channelId = "clipsheet_actions"
        val nm = getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(NotificationChannel(channelId, "ClipSheet Quick Actions", NotificationManager.IMPORTANCE_LOW))

        val openPi = PendingIntent.getActivity(this, 1, Intent(this, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE)
        val savePi = PendingIntent.getActivity(
            this, 2,
            Intent(this, ClipboardCaptureActivity::class.java).apply {
                addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                putExtra("source", "Notification")
            },
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        )
        val syncPi = PendingIntent.getService(
            this, 3,
            Intent(this, PersistentCaptureService::class.java).setAction(ACTION_SYNC_NOW),
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        )

        return NotificationCompat.Builder(this, channelId)
            .setSmallIcon(R.drawable.ic_tile_clipsheet)
            .setContentTitle("LEHA ClipSheet Ready")
            .setContentText("Quickly capture clipboard or push queued rows to Google Sheets.")
            .setContentIntent(openPi)
            .addAction(0, "Save Clipboard", savePi)
            .addAction(0, "Send to Sheet", syncPi)
            .setOngoing(true)
            .build()
    }
}
