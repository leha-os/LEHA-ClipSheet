// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// See LICENSE in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;

namespace LEHA.ClipSheet.Core;

public enum TextTransformType
{
    Trim,
    RemoveLineBreaks,
    UpperCase,
    LowerCase,
    Capitalize,
    RemoveDuplicateLines,
    ExtractUrls,
    ExtractPhones,
    ExtractEmails
}

public static partial class TextTransformEngine
{
    [GeneratedRegex(@"https?://\S+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"(?<!\d)(?:\+?\d{1,3}[\s.-]?)?(?:\(?\d{2,4}\)?[\s.-]?)?\d{3,4}[\s.-]?\d{3,4}(?!\d)")]
    private static partial Regex PhoneRegex();

    [GeneratedRegex(@"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}")]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"^\d{4,8}$")]
    private static partial Regex OtpCodeRegex();

    private static readonly string[] LineSeparators = ["\r\n", "\n", "\r"];

    public static string Apply(string input, TextTransformType type)
    {
        var text = input ?? string.Empty;
        return type switch
        {
            TextTransformType.Trim => string.Join(Environment.NewLine, text.Split(LineSeparators, StringSplitOptions.None).Select(l => l.Trim())).Trim(),
            TextTransformType.RemoveLineBreaks => Regex.Replace(text, @"[\r\n]+", " ").Trim(),
            TextTransformType.UpperCase => text.ToUpperInvariant(),
            TextTransformType.LowerCase => text.ToLowerInvariant(),
            TextTransformType.Capitalize => CultureInfo.CurrentCulture.TextInfo.ToTitleCase(text.ToLower(CultureInfo.CurrentCulture)),
            TextTransformType.RemoveDuplicateLines => string.Join(Environment.NewLine, text.Split(LineSeparators, StringSplitOptions.None).Distinct()),
            TextTransformType.ExtractUrls => string.Join(Environment.NewLine, UrlRegex().Matches(text).Select(m => m.Value.TrimEnd('.', ',', ';', ')', '"', '\'')).Distinct()),
            TextTransformType.ExtractPhones => string.Join(Environment.NewLine, PhoneRegex().Matches(text).Select(m => m.Value.Trim()).Where(p => p.Count(char.IsDigit) >= 7).Distinct()),
            TextTransformType.ExtractEmails => string.Join(Environment.NewLine, EmailRegex().Matches(text).Select(m => m.Value).Distinct()),
            _ => text
        };
    }

    public static string ExpandSnippetVariables(string template, DateTime? nowOverride = null)
    {
        var now = nowOverride ?? DateTime.Now;
        return (template ?? string.Empty)
            .Replace("{{date}}", now.ToString("yyyy-MM-dd"))
            .Replace("{{time}}", now.ToString("HH:mm:ss"));
    }

    public static string DetectContentType(string content)
    {
        var trimmed = (content ?? string.Empty).Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return "url";
        }
        return "text";
    }

    public static bool IsBlacklistedSource(string sourceApp, string blacklistCsv)
    {
        if (string.IsNullOrWhiteSpace(sourceApp) || string.IsNullOrWhiteSpace(blacklistCsv)) return false;
        var lowered = sourceApp.ToLowerInvariant();
        return blacklistCsv
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(entry => lowered.Contains(entry.ToLowerInvariant()));
    }

    public static bool LooksLikePasswordOrOtp(string content)
    {
        var trimmed = (content ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Contains(' ') || trimmed.Contains('\n')) return false;
        if (OtpCodeRegex().IsMatch(trimmed)) return true;

        if (trimmed.Length is >= 10 and <= 64)
        {
            bool hasUpper = trimmed.Any(char.IsUpper);
            bool hasLower = trimmed.Any(char.IsLower);
            bool hasDigit = trimmed.Any(char.IsDigit);
            bool hasSymbol = trimmed.Any(c => !char.IsLetterOrDigit(c));
            int categories = (hasUpper ? 1 : 0) + (hasLower ? 1 : 0) + (hasDigit ? 1 : 0) + (hasSymbol ? 1 : 0);
            if (categories >= 4 && !trimmed.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
