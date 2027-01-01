// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

using System.Text;
using LEHA.ClipSheet.Models;

namespace LEHA.ClipSheet.Core;

public static class SheetFormatter
{
    public static string FormatAsTsvRows(IEnumerable<ClipItem> items, ExportColumnOptions options)
    {
        var sb = new StringBuilder();
        var list = items.ToList();
        for (int i = 0; i < list.Count; i++)
        {
            var fields = ExtractFields(list[i], options).Select(EscapeSheetField);
            sb.Append(string.Join("\t", fields));
            if (i < list.Count - 1) sb.Append("\r\n");
        }
        return sb.ToString();
    }

    public static string FormatAsSingleCell(IEnumerable<ClipItem> items)
    {
        var combined = string.Join("\n", items.Select(i => i.Content));
        return EscapeSheetField(combined);
    }

    public static string FormatAsNumberedList(IEnumerable<ClipItem> items)
    {
        var lines = items.Select((item, idx) => $"{idx + 1}. {item.Content}");
        return string.Join(Environment.NewLine, lines);
    }

    public static string FormatAsCsv(IEnumerable<ClipItem> items, ExportColumnOptions options)
    {
        var sb = new StringBuilder();
        var headers = new List<string>();
        if (options.IncludeContent) headers.Add("Content");
        if (options.IncludeTimestamp) headers.Add("Timestamp");
        if (options.IncludeSourceApp) headers.Add("Source App");
        if (options.IncludeDevice) headers.Add("Device");
        if (options.IncludeCategory) headers.Add("Category");
        if (headers.Count == 0) headers.Add("Content");
        sb.AppendLine(string.Join(",", headers.Select(EscapeCsvField)));

        foreach (var item in items)
        {
            var fields = ExtractFields(item, options).Select(EscapeCsvField);
            sb.AppendLine(string.Join(",", fields));
        }
        return sb.ToString();
    }

    private static List<string> ExtractFields(ClipItem item, ExportColumnOptions options)
    {
        var fields = new List<string>();
        if (options.IncludeContent) fields.Add(item.Content);
        if (options.IncludeTimestamp) fields.Add(item.TimestampDisplay);
        if (options.IncludeSourceApp) fields.Add(item.SourceApp);
        if (options.IncludeDevice) fields.Add(item.Device);
        if (options.IncludeCategory) fields.Add(item.Category);
        if (fields.Count == 0) fields.Add(item.Content);
        return fields;
    }

    public static string EscapeSheetField(string? value)
    {
        var v = value ?? string.Empty;
        var needsQuotes = v.Contains('\t') || v.Contains('\n') || v.Contains('\r') || v.Contains('"');
        if (!needsQuotes) return v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }

    public static string EscapeCsvField(string? value)
    {
        var v = value ?? string.Empty;
        var needsQuotes = v.Contains(',') || v.Contains('\n') || v.Contains('\r') || v.Contains('"');
        if (!needsQuotes) return v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }
}
