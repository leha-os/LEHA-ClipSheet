// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.core

import com.leha.clipsheet.data.ClipItem
import com.leha.clipsheet.data.ExportColumnConfig
import com.leha.clipsheet.data.SettingsStore
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import org.json.JSONArray
import org.json.JSONObject
import java.io.OutputStreamWriter
import java.net.HttpURLConnection
import java.net.URL

data class SyncOutcome(val success: Boolean, val message: String, val appendedCount: Int = 0)

object SheetSyncClient {

    suspend fun testConnection(settings: SettingsStore): SyncOutcome = withContext(Dispatchers.IO) {
        if (settings.sheetWebAppUrl.isBlank()) {
            return@withContext SyncOutcome(false, "Apps Script Web App URL is not configured.")
        }
        val payload = JSONObject().apply {
            put("token", settings.sheetSecretToken)
            put("action", "ping")
            put("tabName", settings.sheetTabName)
            put("startColumn", settings.sheetStartColumn)
            put("columns", JSONArray(settings.exportColumns.toKeys()))
        }
        postJson(settings.sheetWebAppUrl, payload)
    }

    suspend fun sendItems(settings: SettingsStore, items: List<ClipItem>): SyncOutcome = withContext(Dispatchers.IO) {
        if (settings.sheetWebAppUrl.isBlank()) {
            return@withContext SyncOutcome(false, "Apps Script Web App URL is not configured.")
        }
        if (items.isEmpty()) return@withContext SyncOutcome(true, "No items queued.", 0)

        val arr = JSONArray()
        for (item in items) {
            arr.put(JSONObject().apply {
                put("content", item.content)
                put("timestamp", item.formattedTimestamp())
                put("sourceApp", item.sourceApp)
                put("device", item.device)
                put("category", item.category)
                put("type", item.contentType)
            })
        }

        val payload = JSONObject().apply {
            put("token", settings.sheetSecretToken)
            put("action", "append")
            put("tabName", settings.sheetTabName)
            put("startColumn", settings.sheetStartColumn)
            put("columns", JSONArray(settings.exportColumns.toKeys()))
            put("items", arr)
        }
        postJson(settings.sheetWebAppUrl, payload)
    }

    private fun postJson(targetUrl: String, payload: JSONObject): SyncOutcome {
        return try {
            val conn = (URL(targetUrl).openConnection() as HttpURLConnection).apply {
                requestMethod = "POST"
                instanceFollowRedirects = true
                connectTimeout = 15_000
                readTimeout = 25_000
                doOutput = true
                setRequestProperty("Content-Type", "application/json; charset=utf-8")
            }
            OutputStreamWriter(conn.outputStream, Charsets.UTF_8).use { it.write(payload.toString()) }
            val code = conn.responseCode
            val stream = if (code in 200..299) conn.inputStream else conn.errorStream
            val body = stream?.bufferedReader()?.readText() ?: ""
            if (code !in 200..299) {
                return SyncOutcome(false, "HTTP $code from Apps Script.")
            }
            val json = JSONObject(body)
            if (!json.optBoolean("ok", false)) {
                return SyncOutcome(false, json.optString("message", "Rejected by Apps Script."))
            }
            if (json.has("spreadsheetName")) {
                return SyncOutcome(true, "Connected to: ${json.optString("spreadsheetName")}")
            }
            val appended = json.optInt("appended", 0)
            SyncOutcome(true, "Synced $appended row(s) to Google Sheets.", appended)
        } catch (e: Exception) {
            SyncOutcome(false, e.message ?: "Network error while syncing.")
        }
    }

    fun serializeQrConfig(settings: SettingsStore): String {
        return JSONObject().apply {
            put("url", settings.sheetWebAppUrl)
            put("token", settings.sheetSecretToken)
            put("tab", settings.sheetTabName)
            put("col", settings.sheetStartColumn)
            put("columns", JSONArray(settings.exportColumns.toKeys()))
        }.toString()
    }

    fun applyQrConfig(rawJson: String, settings: SettingsStore): Boolean {
        return try {
            val obj = JSONObject(rawJson)
            val url = obj.optString("url", "").trim()
            if (url.isBlank()) return false
            settings.sheetWebAppUrl = url
            settings.sheetSecretToken = obj.optString("token", "").trim()
            settings.sheetTabName = obj.optString("tab", "ClipSheet").trim()
            settings.sheetStartColumn = obj.optString("col", "A").trim().uppercase()
            val cols = obj.optJSONArray("columns")
            if (cols != null && cols.length() > 0) {
                val keys = (0 until cols.length()).map { cols.getString(it) }.toSet()
                settings.exportColumns = ExportColumnConfig(
                    includeContent = "content" in keys,
                    includeTimestamp = "timestamp" in keys,
                    includeSourceApp = "source" in keys,
                    includeDevice = "device" in keys,
                    includeCategory = "category" in keys
                )
            }
            true
        } catch (_: Exception) {
            false
        }
    }
}
