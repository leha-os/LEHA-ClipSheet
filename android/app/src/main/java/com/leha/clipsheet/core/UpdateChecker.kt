// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.core

import android.content.Context
import com.leha.clipsheet.BuildConfig
import com.leha.clipsheet.data.SettingsStore
import com.leha.clipsheet.data.UpdateManifest
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.io.File
import java.io.FileInputStream
import java.io.FileOutputStream
import java.net.HttpURLConnection
import java.net.URL
import java.security.MessageDigest

data class UpdateCheckResult(val hasUpdate: Boolean, val manifest: UpdateManifest?, val error: String? = null)

object UpdateChecker {

    fun isNewerVersion(remoteCode: Int, remoteName: String, localCode: Int = BuildConfig.VERSION_CODE, localName: String = BuildConfig.VERSION_NAME): Boolean {
        if (remoteCode > localCode) return true
        val rParts = normalize(remoteName).split(".").mapNotNull { it.toIntOrNull() }
        val lParts = normalize(localName).split(".").mapNotNull { it.toIntOrNull() }
        for (i in 0 until maxOf(rParts.size, lParts.size)) {
            val rv = rParts.getOrElse(i) { 0 }
            val lv = lParts.getOrElse(i) { 0 }
            if (rv != lv) return rv > lv
        }
        return false
    }

    private fun normalize(v: String) = v.trim().removePrefix("v").removePrefix("V").substringBefore("-")

    suspend fun checkForUpdates(settings: SettingsStore, manual: Boolean): UpdateCheckResult = withContext(Dispatchers.IO) {
        var manifest: UpdateManifest? = null
        var lastErr: String? = null

        if (settings.gitHubRepo.isNotBlank()) {
            try {
                manifest = fetchGitHubRelease(settings.gitHubRepo)
            } catch (e: Exception) {
                lastErr = e.message
            }
        }

        if (manifest == null && settings.customUpdateUrl.isNotBlank()) {
            try {
                manifest = fetchUpdateJson(settings.customUpdateUrl, "Self-Hosted Feed")
            } catch (e: Exception) {
                lastErr = e.message
            }
        }

        if (manifest == null) {
            return@withContext UpdateCheckResult(false, null, if (manual) (lastErr ?: "Unable to reach update server.") else null)
        }

        val newer = isNewerVersion(manifest.versionCode, manifest.versionName)
        if (!newer) return@withContext UpdateCheckResult(false, manifest)
        if (!manual && !manifest.forceUpdate && settings.skippedVersion.equals(manifest.versionName, ignoreCase = true)) {
            return@withContext UpdateCheckResult(false, manifest)
        }
        UpdateCheckResult(true, manifest)
    }

    private fun fetchGitHubRelease(repo: String): UpdateManifest? {
        val text = httpGet("https://api.github.com/repos/$repo/releases/latest")
        val root = JSONObject(text)
        val tag = root.optString("tag_name", "")
        val date = root.optString("published_at", "").take(10)
        val body = root.optString("body", "")
        val assets = root.optJSONArray("assets")

        var updateJsonUrl = ""
        var apkUrl = ""
        if (assets != null) {
            for (i in 0 until assets.length()) {
                val a = assets.getJSONObject(i)
                val name = a.optString("name", "")
                val dl = a.optString("browser_download_url", "")
                if (name.equals("update.json", ignoreCase = true)) updateJsonUrl = dl
                if (name.equals("ClipSheet.apk", ignoreCase = true)) apkUrl = dl
            }
        }

        if (updateJsonUrl.isNotBlank()) {
            return fetchUpdateJson(updateJsonUrl, "GitHub Releases")
        }

        val highlights = body.lines().map { it.trim().trimStart('-', '*', ' ') }
            .filter { it.isNotBlank() && !it.startsWith("#") }.take(5)

        return UpdateManifest(
            versionCode = parseFallbackCode(tag),
            versionName = normalize(tag),
            releaseDate = date,
            highlights = highlights,
            apkUrl = apkUrl,
            sha256 = "",
            forceUpdate = false,
            source = "GitHub Releases"
        )
    }

    private fun fetchUpdateJson(url: String, source: String): UpdateManifest {
        val obj = JSONObject(httpGet(url))
        val hArr = obj.optJSONArray("highlights")
        val highlights = mutableListOf<String>()
        if (hArr != null) {
            for (i in 0 until hArr.length()) highlights.add(hArr.getString(i))
        }
        val sha = obj.optString("apkSha256", "").ifBlank { obj.optString("sha256", "") }
        return UpdateManifest(
            versionCode = obj.optInt("versionCode", 0),
            versionName = obj.optString("versionName", ""),
            releaseDate = obj.optString("releaseDate", ""),
            highlights = highlights,
            apkUrl = obj.optString("apkUrl", ""),
            sha256 = sha,
            forceUpdate = obj.optBoolean("forceUpdate", false),
            source = source
        )
    }

    private fun parseFallbackCode(tag: String): Int {
        val parts = normalize(tag).split(".").mapNotNull { it.toIntOrNull() }
        return if (parts.size >= 3) parts[0] * 100 + parts[1] * 10 + parts[2] else 0
    }

    private fun httpGet(url: String): String {
        val conn = (URL(url).openConnection() as HttpURLConnection).apply {
            requestMethod = "GET"
            connectTimeout = 15_000
            readTimeout = 20_000
            setRequestProperty("User-Agent", "LEHA-ClipSheet/${BuildConfig.VERSION_NAME}")
        }
        if (conn.responseCode !in 200..299) throw RuntimeException("HTTP ${conn.responseCode}")
        return conn.inputStream.bufferedReader().readText()
    }

    suspend fun downloadAndVerifyApk(
        context: Context,
        manifest: UpdateManifest,
        onProgress: (Float) -> Unit
    ): Result<File> = withContext(Dispatchers.IO) {
        try {
            if (manifest.apkUrl.isBlank()) return@withContext Result.failure(IllegalStateException("APK URL missing."))
            val dir = File(context.cacheDir, "updates").apply { mkdirs() }
            val outFile = File(dir, "ClipSheet-${manifest.versionName}.apk")

            val conn = (URL(manifest.apkUrl).openConnection() as HttpURLConnection).apply {
                instanceFollowRedirects = true
                connectTimeout = 15_000
                readTimeout = 60_000
            }
            val total = conn.contentLengthLong
            conn.inputStream.use { input ->
                FileOutputStream(outFile).use { output ->
                    val buf = ByteArray(16384)
                    var readTotal = 0L
                    while (true) {
                        val n = input.read(buf)
                        if (n <= 0) break
                        output.write(buf, 0, n)
                        readTotal += n
                        if (total > 0) onProgress((readTotal.toFloat() / total.toFloat()).coerceIn(0f, 1f))
                    }
                }
            }

            if (manifest.sha256.isNotBlank() && !manifest.sha256.startsWith("REPLACE_", true)) {
                val actual = computeSha256(outFile)
                if (!actual.equals(manifest.sha256.trim(), ignoreCase = true)) {
                    outFile.delete()
                    return@withContext Result.failure(SecurityException("SHA-256 verification failed. Update rejected."))
                }
            }
            Result.success(outFile)
        } catch (e: Exception) {
            Result.failure(e)
        }
    }

    fun computeSha256(file: File): String {
        val digest = MessageDigest.getInstance("SHA-256")
        FileInputStream(file).use { fis ->
            val buf = ByteArray(16384)
            while (true) {
                val n = fis.read(buf)
                if (n <= 0) break
                digest.update(buf, 0, n)
            }
        }
        return digest.digest().joinToString("") { "%02x".format(it) }
    }
}
