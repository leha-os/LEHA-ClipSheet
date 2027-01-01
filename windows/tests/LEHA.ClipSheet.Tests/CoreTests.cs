// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

using LEHA.ClipSheet.Core;
using LEHA.ClipSheet.Data;
using LEHA.ClipSheet.Models;
using System.IO;
using Xunit;

namespace LEHA.ClipSheet.Tests;

public class CoreTests
{
    [Fact]
    public void FormatAsTsvRows_EscapesTabsNewlinesAndQuotes()
    {
        var items = new List<ClipItem>
        {
            new() { Content = "Alpha\tBeta", Device = "PC" },
            new() { Content = "Line1\nLine \"2\"", Device = "Android" }
        };
        var opts = new ExportColumnOptions { IncludeContent = true, IncludeDevice = true };
        var tsv = SheetFormatter.FormatAsTsvRows(items, opts);

        Assert.Equal("\"Alpha\tBeta\"\tPC\r\n\"Line1\nLine \"\"2\"\"\"\tAndroid", tsv);
    }

    [Fact]
    public void TextTransformEngine_ExtractsUrlsEmailsAndDeduplicates()
    {
        var sample = "Visit https://leha.dev and contact team@leha.dev or +1-555-0194";
        Assert.Equal("https://leha.dev", TextTransformEngine.Apply(sample, TextTransformType.ExtractUrls));
        Assert.Equal("team@leha.dev", TextTransformEngine.Apply(sample, TextTransformType.ExtractEmails));
        Assert.Equal("+1-555-0194", TextTransformEngine.Apply(sample, TextTransformType.ExtractPhones));
        Assert.Equal("A" + Environment.NewLine + "B", TextTransformEngine.Apply("A\nB\nA", TextTransformType.RemoveDuplicateLines));
    }

    [Fact]
    public void PrivacyGuard_DetectsOtpAndStrongPasswords()
    {
        Assert.True(TextTransformEngine.LooksLikePasswordOrOtp("482910"));
        Assert.True(TextTransformEngine.LooksLikePasswordOrOtp("Tr0ub4dor&3!"));
        Assert.False(TextTransformEngine.LooksLikePasswordOrOtp("Quarterly sales summary note"));
        Assert.False(TextTransformEngine.LooksLikePasswordOrOtp("https://docs.google.com/spreadsheets"));
    }

    [Fact]
    public void SnippetVariables_ExpandsDateAndTime()
    {
        var dt = new DateTime(2026, 12, 31, 14, 30, 5);
        Assert.Equal("Log 2026-12-31 14:30:05", TextTransformEngine.ExpandSnippetVariables("Log {{date}} {{time}}", dt));
    }

    [Fact]
    public void UpdateService_ComparesVersionCorrectly()
    {
        Assert.True(UpdateService.IsNewerVersion(101, "1.0.1", 100, "1.0.0"));
        Assert.False(UpdateService.IsNewerVersion(100, "1.0.0", 100, "1.0.0"));
        Assert.True(UpdateService.IsNewerVersion(100, "1.1.0", 100, "1.0.0"));
    }

    [Fact]
    public void DatabaseService_CrudAndStatsWork()
    {
        var tempDb = Path.Combine(Path.GetTempPath(), $"clipsheet_test_{Guid.NewGuid():N}.db");
        try
        {
            var db = new DatabaseService(tempDb);
            var inserted = db.InsertClip("https://example.com", "url", "chrome", "PC", "Links");
            Assert.True(inserted.Id > 0);
            Assert.Single(db.QueryClips("example", "Link"));
            var stats = db.GetStatistics();
            Assert.Equal(1, stats.TotalClips);
            Assert.Equal(1, stats.PcClips);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { if (File.Exists(tempDb)) File.Delete(tempDb); } catch { }
        }
    }
}
