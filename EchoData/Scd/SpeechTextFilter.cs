using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace EchoData.Scd;

/// <summary>
/// Decides from a voice line's text whether the clip is real dialogue or a non-speech
/// vocalization (laugh, grunt, single-word exclamation, onomatopoeia, sound description).
/// Ported from Echokraut <c>VoiceExtractTextCleaner.IsSpeech</c> (commit 5f876ee); the
/// Dalamud <c>ClientLanguage</c> was replaced by a language code so the library stays
/// dependency-free. Operates on already-cleaned text (tags stripped).
/// </summary>
public static class SpeechTextFilter
{
    /// <summary>Minimum word count for English ("I see." is not speech, "Thank you for coming." is).</summary>
    public const int EnglishMinWords = 4;

    /// <summary>German compounds words, so 4 EN words ≈ 3 DE words.</summary>
    public const int GermanMinWords = 3;

    /// <summary>French structure is close to English.</summary>
    public const int FrenchMinWords = 4;

    /// <summary>Japanese counts characters (whitespace splitting is unreliable for CJK).</summary>
    public const int JapaneseMinChars = 8;

    // A single letter repeated 4+ times in a row (Noooo, Aaaah, ははは…).
    private static readonly Regex OnomatopoeiaCharRun =
        new Regex(@"(\p{L})\1{3,}", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // The whole (whitespace-collapsed) string is a 1-3 letter unit repeated (Hahaha, Heehee, "Ho ho ho").
    private static readonly Regex OnomatopoeiaReduplication =
        new Regex(@"^(\p{L}{1,3})\1+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // *sigh*, [laughter]
    private static readonly Regex BracketedSound =
        new Regex(@"^(\*.*\*|\[.*\]|\(.*\))$", RegexOptions.Compiled);

    private static readonly char[] OuterPunctuation =
    {
        ' ', '\t', '\n', '\r', '.', '…', '!', '?', ',', ';', ':', '"', '“', '”', '\'',
        '-', '—', '~', '〜', '★', '。', '、', '！', '？', '「', '」', '『', '』', '・',
    };

    /// <summary>
    /// True when <paramref name="cleanedText"/> looks like spoken dialogue.
    /// <paramref name="languageCode"/> is the client language: <c>EN</c>, <c>DE</c>, <c>FR</c>
    /// or <c>JA</c>/<c>JP</c> (case-insensitive); unknown codes use the English threshold.
    /// Thresholds are start values and still have to be tuned against real text dumps.
    /// </summary>
    public static bool IsSpeech(string? cleanedText, string? languageCode)
    {
        if (cleanedText == null || string.IsNullOrWhiteSpace(cleanedText))
            return false;

        var core = cleanedText.Trim();
        if (BracketedSound.IsMatch(core))
            return false;

        var stripped = core.Trim(OuterPunctuation);
        if (stripped.Length == 0)
            return false;

        var collapsed = new string(stripped.Where(c => !char.IsWhiteSpace(c)).ToArray());

        // Reduplication runs on the collapsed form ("Ha ha ha" → "hahaha"); char runs on the
        // spaced form so they are never built across word boundaries ("see eels").
        if (OnomatopoeiaReduplication.IsMatch(collapsed))
            return false;
        if (OnomatopoeiaCharRun.IsMatch(stripped))
            return false;

        var lang = (languageCode ?? string.Empty).Trim().ToUpperInvariant();
        if (lang == "JA" || lang == "JP")
            return collapsed.Length >= JapaneseMinChars;

        int minWords;
        switch (lang)
        {
            case "DE": minWords = GermanMinWords; break;
            case "FR": minWords = FrenchMinWords; break;
            default: minWords = EnglishMinWords; break;
        }
        var words = stripped.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        return words >= minWords;
    }
}
