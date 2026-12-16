using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoData.Scd;

/// <summary>
/// Schema of the voice-actor split file (JSON). Some characters changed their dub actor mid-game;
/// mixing both actors in one reference blurs the voice. The caller deserializes the JSON with its
/// own serializer (the library has no JSON dependency) and passes the result to
/// <see cref="VoiceActorSplits.Build"/>. Unknown fields such as <c>_comment</c> are expected to be ignored.
/// </summary>
public sealed class VoiceActorSplitsFile
{
    /// <summary>Schema version (2 = keyed by NPC name; 1 was keyed by the old voice key).</summary>
    public int Version { get; set; }

    /// <summary>Split entries.</summary>
    public List<VoiceActorSplitEntry> Splits { get; set; } = new List<VoiceActorSplitEntry>();
}

/// <summary>One actor change for one NPC in one dub language.</summary>
public sealed class VoiceActorSplitEntry
{
    /// <summary>NPC name as shown in game (matched trimmed and case-insensitively).</summary>
    public string NpcName { get; set; } = string.Empty;

    /// <summary>Client language code: <c>EN</c>/<c>DE</c>/<c>FR</c>/<c>JA</c> (case-insensitive).</summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>Optional note, ignored.</summary>
    public string? Comment { get; set; }

    /// <summary>
    /// First patch the NEW actor speaks in, as 5-digit tokens (third underscore segment of the
    /// audio base, e.g. <c>"06010"</c>), strictly ascending. N boundaries → N+1 epochs.
    /// </summary>
    public List<string> BoundaryPatches { get; set; } = new List<string>();
}

/// <summary>
/// Validated view over <see cref="VoiceActorSplitsFile"/>, ported from Echokraut
/// <c>VoiceActorSplits</c> (commit 5f876ee). Key is now <c>NPC name + language</c> instead of the
/// voice key. Resolves a clip's audio base (<c>vo_voiceman_06006_000010</c>) to its epoch name.
/// </summary>
public sealed class VoiceActorSplits
{
    private readonly Dictionary<string, string[]> _byKey;

    private VoiceActorSplits(Dictionary<string, string[]> byKey) => _byKey = byKey;

    /// <summary>No entries: every NPC resolves to the empty epoch.</summary>
    public static readonly VoiceActorSplits Empty = new VoiceActorSplits(new Dictionary<string, string[]>());

    /// <summary>True when at least one valid entry is configured.</summary>
    public bool HasAnySplits => _byKey.Count > 0;

    /// <summary>
    /// Builds and validates. Invalid entries (missing name/language, empty, non-5-digit or
    /// non-ascending boundaries) are dropped and reported in <paramref name="warnings"/>;
    /// a later duplicate replaces an earlier one (with a warning).
    /// </summary>
    public static VoiceActorSplits Build(VoiceActorSplitsFile? file, out List<string> warnings)
    {
        warnings = new List<string>();
        if (file?.Splits == null) return Empty;
        var map = new Dictionary<string, string[]>(StringComparer.Ordinal);

        foreach (var entry in file.Splits)
        {
            if (entry == null) continue;
            if (string.IsNullOrWhiteSpace(entry.NpcName) || string.IsNullOrWhiteSpace(entry.Language))
            {
                warnings.Add($"Split entry skipped: missing npcName or language ({entry.NpcName}/{entry.Language}).");
                continue;
            }
            if (entry.BoundaryPatches == null || entry.BoundaryPatches.Count == 0)
            {
                warnings.Add($"Split entry '{entry.NpcName}' skipped: no boundaryPatches.");
                continue;
            }
            if (!ValidateBoundaries(entry.BoundaryPatches, out var reason))
            {
                warnings.Add($"Split entry '{entry.NpcName}' skipped: {reason}");
                continue;
            }
            var key = MakeKey(entry.NpcName, entry.Language);
            if (map.ContainsKey(key))
                warnings.Add($"Split entry '{entry.NpcName}/{entry.Language}' overrides an earlier duplicate.");
            map[key] = entry.BoundaryPatches.ToArray();
        }
        return map.Count == 0 ? Empty : new VoiceActorSplits(map);
    }

    /// <summary>True when a split is configured for this NPC + language.</summary>
    public bool HasSplit(string npcName, string languageCode) =>
        _byKey.ContainsKey(MakeKey(npcName, languageCode));

    /// <summary>
    /// Epoch of one clip. Empty string when no split applies. With a split but no usable patch
    /// token, the clip goes to the earliest epoch (treated as oldest content), never dropped.
    /// </summary>
    public string ResolveEpoch(string npcName, string languageCode, string audioFileBase)
    {
        if (!_byKey.TryGetValue(MakeKey(npcName, languageCode), out var boundaries))
            return string.Empty;
        var token = TryExtractPatchToken(audioFileBase, out var t) ? t : "00000";
        return EpochName(token, boundaries);
    }

    /// <summary>
    /// Name of the newest epoch (the current actor; plan decision F4: always use the newest).
    /// Empty string when no split applies.
    /// </summary>
    public string LatestEpoch(string npcName, string languageCode)
    {
        if (!_byKey.TryGetValue(MakeKey(npcName, languageCode), out var boundaries))
            return string.Empty;
        return EpochName(boundaries[boundaries.Length - 1], boundaries);
    }

    /// <summary>True when the clip belongs to <see cref="LatestEpoch"/> (always true without a split).</summary>
    public bool IsLatestEpoch(string npcName, string languageCode, string audioFileBase) =>
        ResolveEpoch(npcName, languageCode, audioFileBase) == LatestEpoch(npcName, languageCode);

    /// <summary>
    /// One boundary → <c>Pre{b}</c>/<c>Post{b}</c>; several → <c>Pre{b1}</c> for the oldest and
    /// <c>From{bk}</c> for every epoch at or after a boundary.
    /// </summary>
    internal static string EpochName(string token, string[] boundaries)
    {
        if (boundaries.Length == 0) return string.Empty;
        if (string.CompareOrdinal(token, boundaries[0]) < 0)
            return "Pre" + boundaries[0];

        var idx = 0;
        for (var i = 0; i < boundaries.Length; i++)
            if (string.CompareOrdinal(token, boundaries[i]) >= 0) idx = i;

        return boundaries.Length == 1 ? "Post" + boundaries[0] : "From" + boundaries[idx];
    }

    /// <summary><c>vo_voiceman_06006_000010</c> → <c>"06006"</c>; false for other shapes.</summary>
    internal static bool TryExtractPatchToken(string? audioFileBase, out string token)
    {
        token = string.Empty;
        if (string.IsNullOrEmpty(audioFileBase)) return false;
        var parts = audioFileBase!.Split('_');
        if (parts.Length < 3) return false;
        var t = parts[2];
        if (!IsFiveDigits(t)) return false;
        token = t;
        return true;
    }

    private static bool IsFiveDigits(string? s) => s != null && s.Length == 5 && s.All(c => c >= '0' && c <= '9');

    private static bool ValidateBoundaries(IReadOnlyList<string> boundaries, out string reason)
    {
        reason = string.Empty;
        string? prev = null;
        foreach (var b in boundaries)
        {
            if (!IsFiveDigits(b))
            {
                reason = $"boundary '{b}' is not a 5-digit token";
                return false;
            }
            if (prev != null && string.CompareOrdinal(b, prev) <= 0)
            {
                reason = $"boundaries not strictly ascending ('{prev}' then '{b}')";
                return false;
            }
            prev = b;
        }
        return true;
    }

    private static string MakeKey(string npcName, string languageCode) =>
        (npcName ?? string.Empty).Trim().ToLowerInvariant() + "|" + (languageCode ?? string.Empty).Trim().ToUpperInvariant();
}
