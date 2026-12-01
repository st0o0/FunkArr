using System.Text.RegularExpressions;
using FunkArr.Messages;

namespace FunkArr.Search;

internal static partial class VariantDetector
{
    private sealed record Value(MediathekVariant Variant, Regex Pattern);

    private static readonly Value[] _patterns =
    [
        new(MediathekVariant.AudioDescription, AudioDescriptionPattern()),
        new(MediathekVariant.SignLanguage, SignLanguagePattern()),
        new(MediathekVariant.PlainLanguage, PlainLanguagePattern()),
        new(MediathekVariant.OriginalVersion, OriginalVersionPattern())
    ];

    [GeneratedRegex(@"\baudio-?deskription\b|\bhörfassung\b|\(\s*AD\s*\)|\bmit\s+AD\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex AudioDescriptionPattern();

    [GeneratedRegex(@"\bgebärdensprache\b|\bDGS\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex SignLanguagePattern();

    [GeneratedRegex(@"\b(klare|leichte|einfache)r?\s+sprache\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex PlainLanguagePattern();

    [GeneratedRegex(@"\boriginal(version|fassung)\b|\boriginal\s+mit\s+untertiteln?\b|\bOV\b|\bOmU\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex OriginalVersionPattern();

    internal static MediathekVariant Detect(string? title, string? topic)
    {
        foreach (var (variant, pattern) in _patterns)
        {
            if (Matches(pattern, title) || Matches(pattern, topic))
            {
                return variant;
            }
        }

        return MediathekVariant.Standard;
    }

    private static bool Matches(Regex pattern, string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        try
        {
            return pattern.IsMatch(value.Normalize(System.Text.NormalizationForm.FormC));
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
