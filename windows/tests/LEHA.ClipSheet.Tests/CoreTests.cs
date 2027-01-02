// Copyright © 2026 Le Ha. Licensed under the Apache License, Version 2.0.
// See LICENSE in the project root for full license information.

using LEHA.ClipSheet.Core;
using LEHA.ClipSheet.Data;
using LEHA.ClipSheet.Models;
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
        Assert.True(UpdateService.IsNewerVersion(103, "1.0.3", 102, "1.0.2"));
        Assert.False(UpdateService.IsNewerVersion(102, "1.0.2", 102, "1.0.2"));
        Assert.True(UpdateService.IsNewerVersion(102, "1.1.0", 102, "1.0.2"));
    }

    [Fact]
    public void LocalizationService_SwitchesCleanlyBetweenEnglishAndVietnamese()
    {
        I18n.SetLanguage("en");
        Assert.Equal("Open", I18n.T("TrayOpen"));
        Assert.Equal("Update now", I18n.T("BtnUpdateNow"));
        Assert.DoesNotContain(" / ", I18n.T("TooltipLangToggle"));

        I18n.SetLanguage("vi");
        Assert.Equal("Mở", I18n.T("TrayOpen"));
        Assert.Equal("Cập nhật ngay", I18n.T("BtnUpdateNow"));
        Assert.DoesNotContain(" / ", I18n.T("TooltipLangToggle"));
    }

    [Fact]
    public void DatabaseService_CrudStatsAndLocalizedFilterNormalizationWork()
    {
        var tempDb = Path.Combine(Path.GetTempPath(), $"clipsheet_test_{Guid.NewGuid():N}.db");
        try
        {
            var db = new DatabaseService(tempDb);
            var inserted = db.InsertClip("https://example.com", "url", "chrome", "PC", "Links");
            Assert.True(inserted.Id > 0);
            Assert.Single(db.QueryClips("example", "Link"));
            // Verify Vietnamese filter labels never accidentally exclude PC records
            Assert.Single(db.QueryClips("", "Tất cả", "Tất cả", "Tất cả"));
            Assert.Single(db.QueryClips("", "Liên kết", "Links", "PC"));

            var stats = db.GetStatistics();
            Assert.Equal(1, stats.TotalClips);
            Assert.Equal(1, stats.PcClips);
        }
        finally
        {
            if (File.Exists(tempDb)) File.Delete(tempDb);
        }
    }
}
