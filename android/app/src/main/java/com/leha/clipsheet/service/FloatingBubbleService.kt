// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.service

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Intent
import android.graphics.Color
import android.graphics.PixelFormat
import android.graphics.drawable.GradientDrawable
import android.os.Build
import android.os.IBinder
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.view.WindowManager
import android.widget.TextView
import androidx.core.app.NotificationCompat
import com.leha.clipsheet.R
import com.leha.clipsheet.ui.screens.MainActivity
import kotlin.math.abs

class FloatingBubbleService : Service() {
    private lateinit var windowManager: WindowManager
    private var bubbleView: View? = null

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onCreate() {
        super.onCreate()
        startForeground(101, buildNotification())
        windowManager = getSystemService(WINDOW_SERVICE) as WindowManager
        attachBubble()
    }

    private fun buildNotification(): Notification {
        val channelId = "clipsheet_bubble"
        val nm = getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(NotificationChannel(channelId, "Floating Capture Bubble", NotificationManager.IMPORTANCE_LOW))
        val openPi = PendingIntent.getActivity(this, 0, Intent(this, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE)
        return NotificationCompat.Builder(this, channelId)
            .setSmallIcon(R.drawable.ic_tile_clipsheet)
            .setContentTitle("LEHA ClipSheet Bubble Active")
            .setContentText("Tap bubble to save clipboard. Long-press to sync to Sheet.")
            .setContentIntent(openPi)
            .setOngoing(true)
            .build()
    }

    private fun attachBubble() {
        val density = resources.displayMetrics.density
        val sizePx = (52 * density).toInt()

        val label = TextView(this).apply {
            text = "CS"
            textSize = 14f
            setTextColor(Color.parseColor("#FAFAFA"))
            gravity = Gravity.CENTER
            background = GradientDrawable().apply {
                shape = GradientDrawable.OVAL
                setColor(Color.parseColor("#09090B"))
                setStroke((2 * density).toInt(), Color.parseColor("#10B981"))
            }
            elevation = 8 * density
        }

        val params = WindowManager.LayoutParams(
            sizePx,
            sizePx,
            WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
            WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE,
            PixelFormat.TRANSLUCENT
        ).apply {
            gravity = Gravity.TOP or Gravity.START
            x = (16 * density).toInt()
            y = (220 * density).toInt()
        }

        var initialX = 0
        var initialY = 0
        var downX = 0f
        var downY = 0f
        var downTime = 0L
        var moved = false

        label.setOnTouchListener { _, event ->
            when (event.action) {
                MotionEvent.ACTION_DOWN -> {
                    initialX = params.x
                    initialY = params.y
                    downX = event.rawX
                    downY = event.rawY
                    downTime = System.currentTimeMillis()
                    moved = false
                    true
                }
                MotionEvent.ACTION_MOVE -> {
                    val dx = (event.rawX - downX).toInt()
                    val dy = (event.rawY - downY).toInt()
                    if (abs(dx) > 10 || abs(dy) > 10) moved = true
                    params.x = initialX + dx
                    params.y = initialY + dy
                    windowManager.updateViewLayout(label, params)
                    true
                }
                MotionEvent.ACTION_UP -> {
                    if (!moved) {
                        val held = System.currentTimeMillis() - downTime
                        if (held >= 550L) {
                            ClipboardIngestManager.syncUnsyncedNow(applicationContext, showToast = true)
                        } else {
                            val captureIntent = Intent(this, ClipboardCaptureActivity::class.java).apply {
                                addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                                putExtra("source", "Floating Bubble")
                            }
                            startActivity(captureIntent)
                        }
                    }
                    true
                }
                else -> false
            }
        }

        bubbleView = label
        windowManager.addView(label, params)
    }

    override fun onDestroy() {
        bubbleView?.let { windowManager.removeView(it) }
        bubbleView = null
        super.onDestroy()
    }
}
