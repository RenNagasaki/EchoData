using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using EchoData.Sharing;
using Lumina.Data;

namespace EchoData.Dialogue;

internal sealed class CutsceneTextLookup : ICutsceneTextLookup
{
    private readonly CutsceneTextPayload _payload;

    public CutsceneTextLookup(CutsceneTextPayload payload, Language language)
    {
        _payload = payload;
        Language = language;
        Diagnostics = Array.AsReadOnly(payload.Item5);
    }

    public Language Language { get; }

    public int EntryCount => _payload.Item1.Count;

    public IReadOnlyDictionary<string, int> Counts => _payload.Item4;

    public IReadOnlyList<string> Diagnostics { get; }

    public IReadOnlyList<string> FindRowKeys(string displayedText, PlayerName name)
    {
        ArgumentNullException.ThrowIfNull(displayedText);
        return FindRowKeysNormalized(DialogueText.Normalize(displayedText, name));
    }

    public IReadOnlyList<string> FindRowKeysNormalized(string normalizedText)
    {
        ArgumentNullException.ThrowIfNull(normalizedText);
        return _payload.Item1.TryGetValue(normalizedText, out var keys)
            ? Array.AsReadOnly(keys)
            : Array.Empty<string>();
    }

    public IReadOnlyList<string> FindRowKeysForPage(string displayedPage, PlayerName name)
    {
        ArgumentNullException.ThrowIfNull(displayedPage);
        return FindRowKeysForPageNormalized(DialogueText.Normalize(displayedPage, name));
    }

    public IReadOnlyList<string> FindRowKeysForPageNormalized(string normalizedPage)
    {
        ArgumentNullException.ThrowIfNull(normalizedPage);
        if (string.IsNullOrWhiteSpace(normalizedPage))
            return Array.Empty<string>();

        var anyPosition = Language == Language.Japanese;
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (text, keys) in _payload.Item1)
        {
            if (ContainsPage(text, normalizedPage, anyPosition))
                found.UnionWith(keys);
        }

        if (found.Count == 0)
            return Array.Empty<string>();
        var ordered = found.ToArray();
        Array.Sort(ordered, CompareRowKeys);
        return Array.AsReadOnly(ordered);
    }

    public IReadOnlyList<string> DisplayedSpeakers(string rowKey)
    {
        ArgumentNullException.ThrowIfNull(rowKey);
        return _payload.Item2.TryGetValue(rowKey, out var speakers)
            ? Array.AsReadOnly(speakers)
            : Array.Empty<string>();
    }

    public string? KeySpeaker(string rowKey)
    {
        ArgumentNullException.ThrowIfNull(rowKey);
        return _payload.Item3.GetValueOrDefault(rowKey);
    }

    private static bool ContainsPage(string text, string page, bool anyPosition)
    {
        var from = 0;
        while (from <= text.Length - page.Length)
        {
            var index = text.IndexOf(page, from, StringComparison.Ordinal);
            if (index < 0)
                return false;
            if (anyPosition || (StartsAtBoundary(text, index, page) && EndsAtBoundary(text, index + page.Length, page)))
                return true;
            from = index + 1;
        }

        return false;
    }

    private static bool IsSpaceBoundary(string text, int i) => i < 0 || i >= text.Length || text[i] == ' ';

    // A page break between first and last name leaves <pc> on both pages, glued to punctuation in the text.
    private static bool StartsAtBoundary(string text, int index, string page) =>
        IsSpaceBoundary(text, index - 1) || page.StartsWith(DialogueText.PlayerPlaceholder, StringComparison.Ordinal);

    private static bool EndsAtBoundary(string text, int end, string page) =>
        IsSpaceBoundary(text, end) || page.EndsWith(DialogueText.PlayerPlaceholder, StringComparison.Ordinal);

    // Row keys are "<sheet>/<row id>"; the index lists them in ordinal sheet name then numeric row id order.
    private static int CompareRowKeys(string a, string b)
    {
        var slashA = a.LastIndexOf('/');
        var slashB = b.LastIndexOf('/');
        var bySheet = a.AsSpan(0, slashA).CompareTo(b.AsSpan(0, slashB), StringComparison.Ordinal);
        if (bySheet != 0)
            return bySheet;
        return RowId(a, slashA).CompareTo(RowId(b, slashB));
    }

    private static uint RowId(string key, int slash) =>
        uint.Parse(key.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture);
}

internal sealed class CutsceneTextLookupHandle : ICutsceneTextLookupHandle
{
    private readonly SharedBuildHandle<CutsceneTextPayload> _handle;

    public CutsceneTextLookupHandle(SharedBuildHandle<CutsceneTextPayload> handle, Language language)
    {
        _handle = handle;
        Ready = Wrap(handle.Result, language);
    }

    public Task<ICutsceneTextLookup> Ready { get; }

    public void Dispose() => _handle.Dispose();

    private static async Task<ICutsceneTextLookup> Wrap(Task<CutsceneTextPayload> build, Language language) =>
        new CutsceneTextLookup(await build.ConfigureAwait(false), language);
}
