// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.data

import android.content.ContentValues
import android.content.Context
import android.database.Cursor
import android.database.sqlite.SQLiteDatabase
import android.database.sqlite.SQLiteOpenHelper
import org.json.JSONArray
import org.json.JSONObject
import java.util.Calendar

class ClipDatabaseHelper(context: Context) : SQLiteOpenHelper(context, "clipsheet.db", null, 1) {

    override fun onCreate(db: SQLiteDatabase) {
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS clips (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                content TEXT NOT NULL,
                content_type TEXT NOT NULL DEFAULT 'text',
                source_app TEXT NOT NULL DEFAULT '',
                device TEXT NOT NULL DEFAULT 'Android',
                created_at INTEGER NOT NULL,
                pinned INTEGER NOT NULL DEFAULT 0,
                category TEXT NOT NULL DEFAULT '',
                sync_status TEXT NOT NULL DEFAULT 'pending',
                exported INTEGER NOT NULL DEFAULT 0,
                sort_order INTEGER NOT NULL DEFAULT 0,
                image_path TEXT NOT NULL DEFAULT '',
                last_sync_error TEXT NOT NULL DEFAULT ''
            )
        """.trimIndent())
        db.execSQL("CREATE INDEX IF NOT EXISTS idx_clips_created_at ON clips(created_at DESC)")
        db.execSQL("CREATE INDEX IF NOT EXISTS idx_clips_sync_status ON clips(sync_status)")
        db.execSQL("CREATE INDEX IF NOT EXISTS idx_clips_pinned ON clips(pinned DESC, sort_order DESC, created_at DESC)")

        db.execSQL("""
            CREATE TABLE IF NOT EXISTS snippets (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                title TEXT NOT NULL,
                content TEXT NOT NULL,
                category TEXT NOT NULL DEFAULT 'General',
                created_at INTEGER NOT NULL
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE IF NOT EXISTS categories (
                name TEXT PRIMARY KEY,
                color_hex TEXT NOT NULL DEFAULT '#10B981'
            )
        """.trimIndent())

        val defaults = listOf(
            "Work" to "#10B981",
            "Contacts" to "#3B82F6",
            "Links" to "#8B5CF6",
            "Codes" to "#F59E0B",
            "Notes" to "#71717A"
        )
        for ((name, color) in defaults) {
            db.execSQL("INSERT OR IGNORE INTO categories (name, color_hex) VALUES (?, ?)", arrayOf(name, color))
        }
    }

    override fun onUpgrade(db: SQLiteDatabase, oldVersion: Int, newVersion: Int) = Unit

    fun getLatestClip(): ClipItem? {
        readableDatabase.rawQuery("SELECT * FROM clips ORDER BY id DESC LIMIT 1", null).use { c ->
            return if (c.moveToFirst()) readClip(c) else null
        }
    }

    fun insertClip(
        content: String,
        contentType: String = "text",
        sourceApp: String = "Android",
        device: String = "Android",
        category: String = "",
        imagePath: String = ""
    ): ClipItem {
        val db = writableDatabase
        val now = System.currentTimeMillis()
        val nextSort = db.rawQuery("SELECT COALESCE(MAX(sort_order), 0) + 1 FROM clips", null).use {
            if (it.moveToFirst()) it.getInt(0) else 1
        }
        val cv = ContentValues().apply {
            put("content", content)
            put("content_type", contentType)
            put("source_app", sourceApp)
            put("device", device)
            put("created_at", now)
            put("pinned", 0)
            put("category", category)
            put("sync_status", "pending")
            put("exported", 0)
            put("sort_order", nextSort)
            put("image_path", imagePath)
            put("last_sync_error", "")
        }
        val id = db.insert("clips", null, cv)
        return ClipItem(id, content, contentType, sourceApp, device, now, false, category, "pending", false, nextSort, imagePath)
    }

    fun queryClips(
        search: String = "",
        filter: String = "All",
        category: String = "All",
        device: String = "All"
    ): List<ClipItem> {
        val clauses = mutableListOf("1 = 1")
        val args = mutableListOf<String>()

        if (search.isNotBlank()) {
            clauses.add("(content LIKE ? OR source_app LIKE ? OR category LIKE ?)")
            val q = "%${search.trim()}%"
            args.addAll(listOf(q, q, q))
        }

        when (filter) {
            "Text" -> clauses.add("content_type = 'text'")
            "Link" -> clauses.add("content_type = 'url'")
            "Image" -> clauses.add("content_type = 'image'")
            "Pinned" -> clauses.add("pinned = 1")
            "Unsynced" -> clauses.add("sync_status != 'synced'")
            "Today" -> {
                clauses.add("created_at >= ?")
                args.add(startOfTodayMs().toString())
            }
        }

        if (category.isNotBlank() && category != "All") {
            clauses.add("category = ?")
            args.add(category)
        }
        if (device.isNotBlank() && device != "All") {
            clauses.add("device = ?")
            args.add(device)
        }

        val sql = "SELECT * FROM clips WHERE ${clauses.joinToString(" AND ")} ORDER BY pinned DESC, sort_order DESC, created_at DESC LIMIT 1000"
        val result = mutableListOf<ClipItem>()
        readableDatabase.rawQuery(sql, args.toTypedArray()).use { c ->
            while (c.moveToNext()) result.add(readClip(c))
        }
        return result
    }

    fun getUnsyncedClips(): List<ClipItem> {
        val result = mutableListOf<ClipItem>()
        readableDatabase.rawQuery("SELECT * FROM clips WHERE sync_status != 'synced' ORDER BY created_at ASC", null).use { c ->
            while (c.moveToNext()) result.add(readClip(c))
        }
        return result
    }

    fun updateClip(item: ClipItem) {
        val cv = ContentValues().apply {
            put("content", item.content)
            put("pinned", if (item.pinned) 1 else 0)
            put("category", item.category)
            put("sync_status", item.syncStatus)
            put("exported", if (item.exported) 1 else 0)
            put("sort_order", item.sortOrder)
            put("last_sync_error", item.lastSyncError)
        }
        writableDatabase.update("clips", cv, "id = ?", arrayOf(item.id.toString()))
    }

    fun swapOrder(a: ClipItem, b: ClipItem) {
        updateClip(a.copy(sortOrder = b.sortOrder))
        updateClip(b.copy(sortOrder = a.sortOrder))
    }

    fun markExported(ids: Collection<Long>) {
        val db = writableDatabase
        db.beginTransaction()
        try {
            ids.forEach { id ->
                db.execSQL("UPDATE clips SET exported = 1 WHERE id = ?", arrayOf(id))
            }
            db.setTransactionSuccessful()
        } finally {
            db.endTransaction()
        }
    }

    fun updateSyncStatus(ids: Collection<Long>, status: String, error: String = "") {
        val db = writableDatabase
        db.beginTransaction()
        try {
            ids.forEach { id ->
                db.execSQL("UPDATE clips SET sync_status = ?, last_sync_error = ? WHERE id = ?", arrayOf(status, error, id))
            }
            db.setTransactionSuccessful()
        } finally {
            db.endTransaction()
        }
    }

    fun deleteClips(ids: Collection<Long>) {
        val db = writableDatabase
        db.beginTransaction()
        try {
            ids.forEach { id -> db.delete("clips", "id = ?", arrayOf(id.toString())) }
            db.setTransactionSuccessful()
        } finally {
            db.endTransaction()
        }
    }

    fun clearUnpinned(): Int = writableDatabase.delete("clips", "pinned = 0", null)

    fun purgeExpiredUnpinned(days: Int): Int {
        if (days <= 0) return 0
        val cutoff = System.currentTimeMillis() - days * 86_400_000L
        return writableDatabase.delete("clips", "pinned = 0 AND created_at < ?", arrayOf(cutoff.toString()))
    }

    fun getSnippets(): List<SnippetItem> {
        val list = mutableListOf<SnippetItem>()
        readableDatabase.rawQuery("SELECT id, title, content, category, created_at FROM snippets ORDER BY id DESC", null).use { c ->
            while (c.moveToNext()) {
                list.add(SnippetItem(c.getLong(0), c.getString(1), c.getString(2), c.getString(3), c.getLong(4)))
            }
        }
        return list
    }

    fun saveSnippet(snippet: SnippetItem): Long {
        val cv = ContentValues().apply {
            put("title", snippet.title)
            put("content", snippet.content)
            put("category", snippet.category)
            put("created_at", snippet.createdAt)
        }
        return if (snippet.id <= 0L) {
            writableDatabase.insert("snippets", null, cv)
        } else {
            writableDatabase.update("snippets", cv, "id = ?", arrayOf(snippet.id.toString()))
            snippet.id
        }
    }

    fun deleteSnippet(id: Long) {
        writableDatabase.delete("snippets", "id = ?", arrayOf(id.toString()))
    }

    fun getCategories(): List<CategoryItem> {
        val list = mutableListOf<CategoryItem>()
        readableDatabase.rawQuery("SELECT name, color_hex FROM categories ORDER BY name ASC", null).use { c ->
            while (c.moveToNext()) list.add(CategoryItem(c.getString(0), c.getString(1)))
        }
        return list
    }

    fun getStatistics(): StatisticsSnapshot {
        val today = startOfTodayMs()
        fun count(sql: String, args: Array<String>? = null): Int =
            readableDatabase.rawQuery(sql, args).use { if (it.moveToFirst()) it.getInt(0) else 0 }

        return StatisticsSnapshot(
            total = count("SELECT COUNT(*) FROM clips"),
            today = count("SELECT COUNT(*) FROM clips WHERE created_at >= ?", arrayOf(today.toString())),
            synced = count("SELECT COUNT(*) FROM clips WHERE sync_status = 'synced'"),
            pending = count("SELECT COUNT(*) FROM clips WHERE sync_status = 'pending'"),
            failed = count("SELECT COUNT(*) FROM clips WHERE sync_status = 'failed'"),
            pcCount = count("SELECT COUNT(*) FROM clips WHERE device = 'PC'"),
            androidCount = count("SELECT COUNT(*) FROM clips WHERE device = 'Android'"),
            pinned = count("SELECT COUNT(*) FROM clips WHERE pinned = 1")
        )
    }

    fun exportBackupJson(): String {
        val root = JSONObject()
        root.put("App", "LEHA ClipSheet")
        root.put("Version", "1.0.0")
        val clipsArr = JSONArray()
        for (item in queryClips()) {
            clipsArr.put(JSONObject().apply {
                put("Content", item.content)
                put("ContentType", item.contentType)
                put("SourceApp", item.sourceApp)
                put("Device", item.device)
                put("CreatedAt", item.createdAt)
                put("Pinned", item.pinned)
                put("Category", item.category)
                put("SyncStatus", item.syncStatus)
                put("Exported", item.exported)
            })
        }
        root.put("Clips", clipsArr)
        val snippetsArr = JSONArray()
        for (sn in getSnippets()) {
            snippetsArr.put(JSONObject().apply {
                put("Title", sn.title)
                put("Content", sn.content)
                put("Category", sn.category)
                put("CreatedAt", sn.createdAt)
            })
        }
        root.put("Snippets", snippetsArr)
        return root.toString(2)
    }

    fun importBackupJson(json: String): Int {
        val root = JSONObject(json)
        val clipsArr = root.optJSONArray("Clips") ?: JSONArray()
        var count = 0
        for (i in 0 until clipsArr.length()) {
            val obj = clipsArr.getJSONObject(i)
            val content = obj.optString("Content", "")
            if (content.isNotBlank()) {
                val inserted = insertClip(
                    content = content,
                    contentType = obj.optString("ContentType", "text"),
                    sourceApp = obj.optString("SourceApp", "Import"),
                    device = obj.optString("Device", "Android"),
                    category = obj.optString("Category", "")
                )
                updateClip(inserted.copy(
                    pinned = obj.optBoolean("Pinned", false),
                    syncStatus = obj.optString("SyncStatus", "pending"),
                    exported = obj.optBoolean("Exported", false)
                ))
                count++
            }
        }
        val snippetsArr = root.optJSONArray("Snippets") ?: JSONArray()
        for (i in 0 until snippetsArr.length()) {
            val obj = snippetsArr.getJSONObject(i)
            val title = obj.optString("Title", "")
            val body = obj.optString("Content", "")
            if (title.isNotBlank() && body.isNotBlank()) {
                saveSnippet(SnippetItem(title = title, content = body, category = obj.optString("Category", "General")))
            }
        }
        return count
    }

    private fun startOfTodayMs(): Long = Calendar.getInstance().apply {
        set(Calendar.HOUR_OF_DAY, 0)
        set(Calendar.MINUTE, 0)
        set(Calendar.SECOND, 0)
        set(Calendar.MILLISECOND, 0)
    }.timeInMillis

    private fun readClip(c: Cursor) = ClipItem(
        id = c.getLong(c.getColumnIndexOrThrow("id")),
        content = c.getString(c.getColumnIndexOrThrow("content")),
        contentType = c.getString(c.getColumnIndexOrThrow("content_type")),
        sourceApp = c.getString(c.getColumnIndexOrThrow("source_app")),
        device = c.getString(c.getColumnIndexOrThrow("device")),
        createdAt = c.getLong(c.getColumnIndexOrThrow("created_at")),
        pinned = c.getInt(c.getColumnIndexOrThrow("pinned")) == 1,
        category = c.getString(c.getColumnIndexOrThrow("category")),
        syncStatus = c.getString(c.getColumnIndexOrThrow("sync_status")),
        exported = c.getInt(c.getColumnIndexOrThrow("exported")) == 1,
        sortOrder = c.getInt(c.getColumnIndexOrThrow("sort_order")),
        imagePath = c.getString(c.getColumnIndexOrThrow("image_path")),
        lastSyncError = c.getString(c.getColumnIndexOrThrow("last_sync_error"))
    )
}
