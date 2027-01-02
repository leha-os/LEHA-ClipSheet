// Copyright © 2026 Le Ha. Licensed under the Apache License, Version 2.0.
// See LICENSE in the project root for full license information.

using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using LEHA.ClipSheet.Data;
using LEHA.ClipSheet.Models;

namespace LEHA.ClipSheet.Core;

public sealed record UpdateCheckResult(bool HasUpdate, UpdateManifest? Manifest, string? ErrorMessage = null);

public sealed class UpdateService
{
    public const int CurrentVersionCode = 102;
    public const string CurrentVersionName = "1.0.2";

    private readonly HttpClient _http;

    public UpdateService(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
        {
            _http.DefaultRequestHeaders.UserAgent.ParseAdd($"LEHA-ClipSheet/{CurrentVersionName}");
        }
    }

    public static bool IsNewerVersion(int remoteCode, string remoteName, int localCode = CurrentVersionCode, string localName = CurrentVersionName)
    {
        if (remoteCode > localCode) return true;
        if (Version.TryParse(NormalizeVersion(remoteName), out var rVer) &&
            Version.TryParse(NormalizeVersion(localName), out var lVer))
        {
            return rVer > lVer;
        }
        return false;
    }

    private static string NormalizeVersion(string v) => v.Trim().TrimStart('v', 'V').Split('-')[0];

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(AppSettings settings, bool manual, CancellationToken ct = default)
    {
        UpdateManifest? manifest = null;
        string? lastError = null;

        // 1) Primary: GitHub Releases API
        if (!string.IsNullOrWhiteSpace(settings.GitHubRepo))
        {
            try
            {
                manifest = await FetchFromGitHubReleasesAsync(settings.GitHubRepo.Trim(), ct);
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
            }
        }

        // 2) Fallback: Self-hosted update.json
        if (manifest == null && !string.IsNullOrWhiteSpace(settings.CustomUpdateUrl))
        {
            try
            {
                manifest = await FetchFromUpdateJsonAsync(settings.CustomUpdateUrl.Trim(), ct);
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
            }
        }

        if (manifest == null)
        {
            return new UpdateCheckResult(false, null, manual ? (lastError ?? "Unable to reach update server.") : null);
        }

        bool newer = IsNewerVersion(manifest.VersionCode, manifest.VersionName);
        if (!newer) return new UpdateCheckResult(false, manifest);

        if (!manual && !manifest.ForceUpdate && string.Equals(settings.SkippedVersion, manifest.VersionName, StringComparison.OrdinalIgnoreCase))
        {
            return new UpdateCheckResult(false, manifest);
        }

        return new UpdateCheckResult(true, manifest);
    }

    private async Task<UpdateManifest?> FetchFromGitHubReleasesAsync(string repo, CancellationToken ct)
    {
        var apiUrl = $"https://api.github.com/repos/{repo}/releases/latest";
        using var resp = await _http.GetAsync(apiUrl, ct);
        if (!resp.IsSuccessStatusCode) return null;

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? string.Empty;
        var published = root.TryGetProperty("published_at", out var pub) ? (pub.GetString() ?? string.Empty) : string.Empty;
        var body = root.TryGetProperty("body", out var b) ? (b.GetString() ?? string.Empty) : string.Empty;

        string? updateJsonUrl = null;
        string? exeAssetUrl = null;

        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString() ?? string.Empty;
                var dl = asset.GetProperty("browser_download_url").GetString() ?? string.Empty;
                if (name.Equals("update.json", StringComparison.OrdinalIgnoreCase)) updateJsonUrl = dl;
                if (name.Equals("ClipSheet-Setup.exe", StringComparison.OrdinalIgnoreCase)) exeAssetUrl = dl;
            }
        }

        if (!string.IsNullOrWhiteSpace(updateJsonUrl))
        {
            var fromAsset = await FetchFromUpdateJsonAsync(updateJsonUrl, ct);
            if (fromAsset != null)
            {
                fromAsset.Source = "GitHub Releases";
                return fromAsset;
            }
        }

        var highlights = body.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(l => l.TrimStart('-', '*', ' '))
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .Take(5)
            .ToList();

        return new UpdateManifest
        {
            VersionName = NormalizeVersion(tag),
            VersionCode = ParseVersionCodeFallback(tag),
            ReleaseDate = published.Length >= 10 ? published[..10] : DateTime.UtcNow.ToString("yyyy-MM-dd"),
            Highlights = highlights,
            ExeUrl = exeAssetUrl ?? string.Empty,
            Source = "GitHub Releases"
        };
    }

    private async Task<UpdateManifest?> FetchFromUpdateJsonAsync(string url, CancellationToken ct)
    {
        var json = await _http.GetStringAsync(url, ct);
        var manifest = JsonSerializer.Deserialize<UpdateManifest>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (manifest != null) manifest.Source = "Self-Hosted Feed";
        return manifest;
    }

    private static int ParseVersionCodeFallback(string tag)
    {
        var parts = NormalizeVersion(tag).Split('.');
        if (parts.Length >= 3 && int.TryParse(parts[0], out var maj) && int.TryParse(parts[1], out var min) && int.TryParse(parts[2], out var pat))
            return maj * 100 + min * 10 + pat;
        return 0;
    }

    public async Task<(bool Ok, string FilePathOrError)> DownloadAndVerifyInstallerAsync(
        UpdateManifest manifest,
        IProgress<double>? progress,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(manifest.ExeUrl))
            return (false, "No Windows installer download URL available in this release.");

        var destPath = Path.Combine(AppPaths.UpdatesDirectory, $"ClipSheet-Setup-{manifest.VersionName}.exe");
        using var resp = await _http.GetAsync(manifest.ExeUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();

        var total = resp.Content.Headers.ContentLength ?? -1L;
        await using (var src = await resp.Content.ReadAsStreamAsync(ct))
        await using (var dst = File.Create(destPath))
        {
            var buffer = new byte[81920];
            long readTotal = 0;
            int read;
            while ((read = await src.ReadAsync(buffer, ct)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, read), ct);
                readTotal += read;
                if (total > 0) progress?.Report((double)readTotal / total * 100.0);
            }
        }

        var expectedSha = !string.IsNullOrWhiteSpace(manifest.ExeSha256) ? manifest.ExeSha256 : manifest.Sha256;
        if (!string.IsNullOrWhiteSpace(expectedSha) && !expectedSha.StartsWith("REPLACE_", StringComparison.OrdinalIgnoreCase))
        {
            var actualSha = ComputeFileSha256(destPath);
            if (!actualSha.Equals(expectedSha.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(destPath);
                return (false, $"SHA-256 verification failed. Expected {expectedSha[..12]}..., received {actualSha[..12]}.... Update rejected.");
            }
        }

        return (true, destPath);
    }

    public static string ComputeFileSha256(string path)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
    }
}
