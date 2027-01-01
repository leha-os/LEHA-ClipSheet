// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

package com.leha.clipsheet.core

import com.leha.clipsheet.data.ClipItem
import com.leha.clipsheet.data.ExportColumnConfig

object SheetFormatter {
    fun formatAsTsvRows(items: List<ClipItem>, config: ExportColumnConfig): String {
        return items.joinToString(separator = "\r\n") { item ->
            extractFields(item, config).joinToString(separator = "\t") { escapeTsvField(it) }
        }
    }

    fun formatAsSingleCell(items: List<ClipItem>): String {
        val joined = items.joinToString(separator = "\n") { it.content }
        return escapeTsvField(joined)
    }

    fun formatAsNumberedList(items: List<ClipItem>): String {
        return items.mapIndexed { idx, item -> "${idx + 1}. ${item.content}" }.joinToString("\n")
    }

    fun formatAsCsv(items: List<ClipItem>, config: ExportColumnConfig): String {
        val headers = mutableListOf<String>()
        if (config.includeContent) headers.add("Content")
        if (config.includeTimestamp) headers.add("Timestamp")
        if (config.includeSourceApp) headers.add("Source App")
        if (config.includeDevice) headers.add("Device")
        if (config.includeCategory) headers.add("Category")
        if (headers.isEmpty()) headers.add("Content")

        val sb = StringBuilder()
        sb.append(headers.joinToString(",") { escapeCsvField(it) }).append("\r\n")
        for (item in items) {
            sb.append(extractFields(item, config).joinToString(",") { escapeCsvField(it) }).append("\r\n")
        }
        return sb.toString()
    }

    private fun extractFields(item: ClipItem, config: ExportColumnConfig): List<String> {
        val fields = mutableListOf<String>()
        if (config.includeContent) fields.add(item.content)
        if (config.includeTimestamp) fields.add(item.formattedTimestamp())
        if (config.includeSourceApp) fields.add(item.sourceApp)
        if (config.includeDevice) fields.add(item.device)
        if (config.includeCategory) fields.add(item.category)
        if (fields.isEmpty()) fields.add(item.content)
        return fields
    }

    fun escapeTsvField(value: String): String {
        val needsQuote = value.contains('\t') || value.contains('\n') || value.contains('\r') || value.contains('"')
        return if (!needsQuote) value else "\"" + value.replace("\"", "\"\"") + "\""
    }

    fun escapeCsvField(value: String): String {
        val needsQuote = value.contains(',') || value.contains('\n') || value.contains('\r') || value.contains('"')
        return if (!needsQuote) value else "\"" + value.replace("\"", "\"\"") + "\""
    }
}
