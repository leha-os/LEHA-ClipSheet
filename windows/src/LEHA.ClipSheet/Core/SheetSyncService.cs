// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

using System.Net.Http;
using System.Text;
using System.Text.Json;
using LEHA.ClipSheet.Models;

namespace LEHA.ClipSheet.Core;

public sealed record SyncOutcome(bool Success, string Message, int AppendedCount = 0);

public sealed class SheetSyncService
{
    private readonly HttpClient _http;

    public SheetSyncService(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient(new HttpClientHandler { AllowAutoRedirect = true })
        {
            Timeout = TimeSpan.FromSeconds(25)
        };
    }

    public async Task<SyncOutcome> TestConnectionAsync(AppSettings settings, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(settings.SheetWebAppUrl))
            return new SyncOutcome(false, "Apps Script Web App URL is not configured.");

        var payload = new
        {
            token = settings.SheetSecretToken,
            action = "ping",
            tabName = settings.SheetTabName,
            startColumn = settings.SheetStartColumn,
            columns = settings.ExportColumns.ToColumnKeys()
        };

        return await PostPayloadAsync(settings.SheetWebAppUrl, payload, ct);
    }

    public async Task<SyncOutcome> SendItemsAsync(AppSettings settings, IReadOnlyList<ClipItem> items, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(settings.SheetWebAppUrl))
            return new SyncOutcome(false, "Apps Script Web App URL is not configured.");
        if (items.Count == 0)
            return new SyncOutcome(true, "No items queued for sync.", 0);

        var payload = new
        {
            token = settings.SheetSecretToken,
            action = "append",
            tabName = settings.SheetTabName,
            startColumn = settings.SheetStartColumn,
            columns = settings.ExportColumns.ToColumnKeys(),
            items = items.Select(i => new
            {
                content = i.Content,
                timestamp = i.TimestampDisplay,
                sourceApp = i.SourceApp,
                device = i.Device,
                category = i.Category,
                type = i.ContentType
            }).ToList()
        };

        return await PostPayloadAsync(settings.SheetWebAppUrl, payload, ct);
    }

    private async Task<SyncOutcome> PostPayloadAsync(string url, object payload, CancellationToken ct)
    {
        try
        {
            var json = JsonSerializer.Serialize(payload);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _http.PostAsync(url.Trim(), content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
                return new SyncOutcome(false, $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}");

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            bool ok = root.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
            if (!ok)
            {
                var err = root.TryGetProperty("message", out var msgProp) ? msgProp.GetString() : "Sync rejected by Apps Script.";
                return new SyncOutcome(false, err ?? "Unknown Apps Script error.");
            }

            if (root.TryGetProperty("spreadsheetName", out var ssName))
                return new SyncOutcome(true, $"Connected to spreadsheet: {ssName.GetString()}");

            int appended = root.TryGetProperty("appended", out var appProp) ? appProp.GetInt32() : 0;
            return new SyncOutcome(true, $"Synced {appended} row(s) to Google Sheets.", appended);
        }
        catch (JsonException)
        {
            return new SyncOutcome(false, "Invalid JSON response. Ensure Apps Script deployment access is set to Anyone.");
        }
        catch (Exception ex)
        {
            return new SyncOutcome(false, ex.Message);
        }
    }

    public static string SerializeQrConfig(AppSettings settings)
    {
        var qr = new SheetQrConfig
        {
            Url = settings.SheetWebAppUrl,
            Token = settings.SheetSecretToken,
            TabName = settings.SheetTabName,
            StartColumn = settings.SheetStartColumn,
            Columns = settings.ExportColumns.ToColumnKeys()
        };
        return JsonSerializer.Serialize(qr);
    }

    public static bool TryApplyQrConfig(string json, AppSettings settings)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<SheetQrConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (parsed == null || string.IsNullOrWhiteSpace(parsed.Url)) return false;
            settings.SheetWebAppUrl = parsed.Url.Trim();
            settings.SheetSecretToken = parsed.Token.Trim();
            settings.SheetTabName = string.IsNullOrWhiteSpace(parsed.TabName) ? "ClipSheet" : parsed.TabName.Trim();
            settings.SheetStartColumn = string.IsNullOrWhiteSpace(parsed.StartColumn) ? "A" : parsed.StartColumn.Trim().ToUpperInvariant();
            if (parsed.Columns.Count > 0)
            {
                settings.ExportColumns.IncludeContent = parsed.Columns.Contains("content");
                settings.ExportColumns.IncludeTimestamp = parsed.Columns.Contains("timestamp");
                settings.ExportColumns.IncludeSourceApp = parsed.Columns.Contains("source");
                settings.ExportColumns.IncludeDevice = parsed.Columns.Contains("device");
                settings.ExportColumns.IncludeCategory = parsed.Columns.Contains("category");
            }
            return true;
        }
        catch
        {
            return false;
        }
    }
}
