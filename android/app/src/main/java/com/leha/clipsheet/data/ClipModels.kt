// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.data

import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

data class ClipItem(
    val id: Long = 0,
    val content: String,
    val contentType: String = "text",
    val sourceApp: String = "",
    val device: String = "Android",
    val createdAt: Long = System.currentTimeMillis(),
    val pinned: Boolean = false,
    val category: String = "",
    val syncStatus: String = "pending",
    val exported: Boolean = false,
    val sortOrder: Int = 0,
    val imagePath: String = "",
    val lastSyncError: String = ""
) {
    fun formattedTimestamp(): String {
        val sdf = SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.US)
        return sdf.format(Date(createdAt))
    }

    fun preview(): String {
        val clean = content.replace("\r\n", " ").replace("\n", " ").trim()
        return if (clean.length > 140) clean.take(140) + "..." else clean
    }
}

data class SnippetItem(
    val id: Long = 0,
    val title: String,
    val content: String,
    val category: String = "General",
    val createdAt: Long = System.currentTimeMillis()
)

data class CategoryItem(
    val name: String,
    val colorHex: String
)

data class ExportColumnConfig(
    val includeContent: Boolean = true,
    val includeTimestamp: Boolean = false,
    val includeSourceApp: Boolean = false,
    val includeDevice: Boolean = false,
    val includeCategory: Boolean = false
) {
    fun toKeys(): List<String> {
        val list = mutableListOf<String>()
        if (includeContent) list.add("content")
        if (includeTimestamp) list.add("timestamp")
        if (includeSourceApp) list.add("source")
        if (includeDevice) list.add("device")
        if (includeCategory) list.add("category")
        if (list.isEmpty()) list.add("content")
        return list
    }
}

data class StatisticsSnapshot(
    val total: Int,
    val today: Int,
    val synced: Int,
    val pending: Int,
    val failed: Int,
    val pcCount: Int,
    val androidCount: Int,
    val pinned: Int
)

data class UpdateManifest(
    val versionCode: Int,
    val versionName: String,
    val releaseDate: String,
    val highlights: List<String>,
    val apkUrl: String,
    val sha256: String,
    val forceUpdate: Boolean,
    val source: String
)
