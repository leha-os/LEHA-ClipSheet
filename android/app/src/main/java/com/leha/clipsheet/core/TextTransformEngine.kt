// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.core

import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

enum class TextTransformType(val label: String) {
    TRIM("Trim"),
    REMOVE_LINE_BREAKS("No Breaks"),
    UPPER("UPPER"),
    LOWER("lower"),
    CAPITALIZE("Capitalize"),
    DEDUPE_LINES("Dedupe"),
    EXTRACT_URLS("URLs"),
    EXTRACT_PHONES("Phones"),
    EXTRACT_EMAILS("Emails")
}

object TextTransformEngine {
    private val urlRegex = Regex("""https?://[^\s<>()"']+""", RegexOption.IGNORE_CASE)
    private val phoneRegex = Regex("""(?<!\d)(?:\+?\d{1,3}[\s.-]?)?(?:\(?\d{2,4}\)?[\s.-]?)?\d{3,4}[\s.-]?\d{3,4}(?!\d)""")
    private val emailRegex = Regex("""[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}""")
    private val otpRegex = Regex("""^\d{4,8}$""")

    fun apply(input: String, type: TextTransformType): String = when (type) {
        TextTransformType.TRIM -> input.lines().joinToString("\n") { it.trim() }.trim()
        TextTransformType.REMOVE_LINE_BREAKS -> input.replace(Regex("""[\r\n]+"""), " ").trim()
        TextTransformType.UPPER -> input.uppercase(Locale.getDefault())
        TextTransformType.LOWER -> input.lowercase(Locale.getDefault())
        TextTransformType.CAPITALIZE -> input.lowercase(Locale.getDefault()).split(" ")
            .joinToString(" ") { w -> w.replaceFirstChar { it.titlecase(Locale.getDefault()) } }
        TextTransformType.DEDUPE_LINES -> input.lines().distinct().joinToString("\n")
        TextTransformType.EXTRACT_URLS -> urlRegex.findAll(input).map { it.value }.distinct().joinToString("\n")
        TextTransformType.EXTRACT_PHONES -> phoneRegex.findAll(input)
            .map { it.value.trim() }.filter { it.count(Char::isDigit) >= 7 }.distinct().joinToString("\n")
        TextTransformType.EXTRACT_EMAILS -> emailRegex.findAll(input).map { it.value }.distinct().joinToString("\n")
    }

    fun expandSnippetVariables(template: String, now: Date = Date()): String {
        val dateStr = SimpleDateFormat("yyyy-MM-dd", Locale.US).format(now)
        val timeStr = SimpleDateFormat("HH:mm:ss", Locale.US).format(now)
        return template.replace("{{date}}", dateStr).replace("{{time}}", timeStr)
    }

    fun detectContentType(text: String): String {
        val t = text.trim()
        return if (t.startsWith("http://", true) || t.startsWith("https://", true)) "url" else "text"
    }

    fun looksLikePasswordOrOtp(content: String): Boolean {
        val trimmed = content.trim()
        if (trimmed.isEmpty() || trimmed.contains(' ') || trimmed.contains('\n')) return false
        if (otpRegex.matches(trimmed)) return true
        if (trimmed.length in 10..64 && !trimmed.startsWith("http", ignoreCase = true)) {
            val classes = listOf(
                trimmed.any(Char::isUpperCase),
                trimmed.any(Char::isLowerCase),
                trimmed.any(Char::isDigit),
                trimmed.any { !it.isLetterOrDigit() }
            ).count { it }
            if (classes >= 4) return true
        }
        return false
    }
}
