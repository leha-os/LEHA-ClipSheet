// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet

import com.leha.clipsheet.core.SheetFormatter
import com.leha.clipsheet.core.TextTransformEngine
import com.leha.clipsheet.core.TextTransformType
import com.leha.clipsheet.core.UpdateChecker
import com.leha.clipsheet.data.ClipItem
import com.leha.clipsheet.data.ExportColumnConfig
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class ClipSheetCoreTest {

    @Test
    fun tsvFormatter_escapesTabsQuotesAndNewlines() {
        val items = listOf(
            ClipItem(content = "Alpha\tBeta", device = "PC"),
            ClipItem(content = "Row1\nSay \"Hi\"", device = "Android")
        )
        val out = SheetFormatter.formatAsTsvRows(items, ExportColumnConfig(includeContent = true, includeDevice = true))
        assertEquals("\"Alpha\tBeta\"\tPC\r\n\"Row1\nSay \"\"Hi\"\"\"\tAndroid", out)
    }

    @Test
    fun transformEngine_extractsEntitiesAndDeduplicates() {
        val text = "See https://leha.dev or email ops@leha.dev or call +1-555-0194"
        assertEquals("https://leha.dev", TextTransformEngine.apply(text, TextTransformType.EXTRACT_URLS))
        assertEquals("ops@leha.dev", TextTransformEngine.apply(text, TextTransformType.EXTRACT_EMAILS))
        assertEquals("+1-555-0194", TextTransformEngine.apply(text, TextTransformType.EXTRACT_PHONES))
        assertEquals("One\nTwo", TextTransformEngine.apply("One\nTwo\nOne", TextTransformType.DEDUPE_LINES))
    }

    @Test
    fun privacyFilter_detectsOtpAndStrongPasswords() {
        assertTrue(TextTransformEngine.looksLikePasswordOrOtp("629401"))
        assertTrue(TextTransformEngine.looksLikePasswordOrOtp("P@ssw0rd!2026"))
        assertFalse(TextTransformEngine.looksLikePasswordOrOtp("Invoice note for warehouse"))
        assertFalse(TextTransformEngine.looksLikePasswordOrOtp("https://docs.google.com/spreadsheets"))
    }

    @Test
    fun updateChecker_comparesVersionsCorrectly() {
        assertTrue(UpdateChecker.isNewerVersion(101, "1.0.1", 100, "1.0.0"))
        assertFalse(UpdateChecker.isNewerVersion(100, "1.0.0", 100, "1.0.0"))
        assertTrue(UpdateChecker.isNewerVersion(100, "1.2.0", 100, "1.0.0"))
    }
}
