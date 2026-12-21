global using CutsceneTextPayload = System.Tuple<
    System.Collections.ObjectModel.ReadOnlyDictionary<string, string[]>,
    System.Collections.ObjectModel.ReadOnlyDictionary<string, string[]>,
    System.Collections.ObjectModel.ReadOnlyDictionary<string, string>,
    System.Collections.ObjectModel.ReadOnlyDictionary<string, int>,
    string[]>;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using Lumina.Data;

namespace EchoData.Dialogue;

/// <summary>
/// Builds the format v1 payload of the cutscene text index: normalized text -> row keys, row key ->
/// displayed speakers (female form first), row key -> key speaker, counts per skip reason (and the
/// counters <see cref="PcAdjacentCounter"/>, <see cref="PrefixedCounter"/>, <see cref="PrefixUnclosedCounter"/>,
/// <see cref="PrefixUnsupportedCounter"/>), diagnostics. All dictionaries use ordinal comparers.
/// </summary>
internal static class CutsceneTextIndexBuilder
{
    internal const string CutsceneSheetRoot = "cut_scene";
    internal const string JournalReason = "journal";
    internal const string ChoiceReason = "choice";
    internal const string UnreadableReason = "unreadable";
    internal const string EmptyReason = "empty";
    internal const string PcAdjacentCounter = "pc-adjacent";
    internal const string PrefixedCounter = "prefixed";
    internal const string PrefixUnclosedCounter = "prefix-unclosed";
    internal const string PrefixUnsupportedCounter = "prefix-unsupported";

    private const int RowTypeToken = 3;
    private static readonly string[] Roots = [CutsceneSheetRoot + "/", DialogueRowKeys.QuestSheetRoot + "/"];
    private static readonly HashSet<string> JournalTypes = new(StringComparer.Ordinal) { "SEQ", "TODO", "POP" };

    internal static CutsceneTextPayload Build(ICutsceneSheets sheets, Language language, CancellationToken ct)
    {
        var diagnostics = new List<string>();
        var state = new BuildState();

        var names = sheets.SheetNames(diagnostics)
            .Where(IsIndexedSheet)
            .Order(StringComparer.Ordinal)
            .ToList();

        foreach (var name in names)
        {
            ct.ThrowIfCancellationRequested();
            var rows = sheets.Rows(name, language, diagnostics);
            if (rows is null)
                continue;

            foreach (var row in rows.OrderBy(r => r.RowId))
                AddRow(name, row, state);
        }

        var frozen = new Dictionary<string, string[]>(state.Index.Count, StringComparer.Ordinal);
        foreach (var (text, keys) in state.Index)
            frozen.Add(text, keys.ToArray());

        return Tuple.Create(
            new ReadOnlyDictionary<string, string[]>(frozen),
            new ReadOnlyDictionary<string, string[]>(state.DisplayedSpeakers),
            new ReadOnlyDictionary<string, string>(state.KeySpeakers),
            new ReadOnlyDictionary<string, int>(state.Counts),
            diagnostics.ToArray());
    }

    private static bool IsIndexedSheet(string name)
    {
        foreach (var root in Roots)
        {
            if (name.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static void AddRow(string sheetName, CutsceneSheetRow row, BuildState state)
    {
        var counts = state.Counts;
        var reason = row.Readable ? FilterReason(row.Key) : UnreadableReason;
        if (reason is not null)
        {
            Count(counts, reason);
            return;
        }

        var forms = SheetTextEvaluator.Evaluate(row.Text);
        if (forms.UnsupportedReason is { } unsupported)
        {
            Count(counts, unsupported);
            return;
        }

        var female = forms.Female!;
        var male = forms.Male!;
        if (female.Length == 0 && male.Length == 0)
        {
            Count(counts, EmptyReason);
            return;
        }

        if (HasPcAdjacent(female) || HasPcAdjacent(male))
            Count(counts, PcAdjacentCounter);
        if (forms.PrefixUnclosed)
            Count(counts, PrefixUnclosedCounter);
        if (forms.PrefixUnsupportedReason is not null)
            Count(counts, PrefixUnsupportedCounter);

        var key = DialogueRowKeys.ScriptRowKey(sheetName, row.RowId);
        Add(state.Index, female, key);
        if (!string.Equals(female, male, StringComparison.Ordinal))
            Add(state.Index, male, key);

        if (forms.FemaleSpeaker is not null || forms.MaleSpeaker is not null)
        {
            Count(counts, PrefixedCounter);
            state.DisplayedSpeakers.Add(key, state.Speakers(forms.FemaleSpeaker, forms.MaleSpeaker));
        }

        if (CutsceneRowKeys.KeySpeaker(row.Key) is { } keySpeaker)
            state.KeySpeakers.Add(key, state.Intern(keySpeaker));
    }

    /// <returns>The skip reason of a row by the 4th <c>_</c> token of its key, or null to index it.</returns>
    internal static string? FilterReason(string key)
    {
        var tokens = key.Split('_');
        if (tokens.Length <= RowTypeToken)
            return null;

        var type = tokens[RowTypeToken];
        if (JournalTypes.Contains(type))
            return JournalReason;
        if (type.Length > 1 && type[0] is 'Q' or 'A' && !type.AsSpan(1).ContainsAnyExceptInRange('0', '9'))
            return ChoiceReason;
        return null;
    }

    private static bool HasPcAdjacent(string text)
    {
        var placeholder = DialogueText.PlayerPlaceholder;
        var from = 0;
        int index;
        while ((index = text.IndexOf(placeholder, from, StringComparison.Ordinal)) >= 0)
        {
            var end = index + placeholder.Length;
            if (IsAsciiLetterOrDigitAt(text, index - 1) || IsAsciiLetterOrDigitAt(text, end))
                return true;
            from = end;
        }

        return false;
    }

    private static bool IsAsciiLetterOrDigitAt(string text, int i) =>
        i >= 0 && i < text.Length && char.IsAsciiLetterOrDigit(text[i]);

    private static void Add(Dictionary<string, List<string>> index, string text, string key)
    {
        if (text.Length == 0)
            return;
        if (!index.TryGetValue(text, out var keys))
            index.Add(text, keys = new List<string>(1));
        keys.Add(key);
    }

    private static void Count(Dictionary<string, int> counts, string reason) =>
        counts[reason] = counts.GetValueOrDefault(reason) + 1;

    /// <summary>Collections of one build; speaker strings and single-speaker arrays are shared between rows.</summary>
    private sealed class BuildState
    {
        private readonly Dictionary<string, string> _speakers = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string[]> _singleSpeakers = new(StringComparer.Ordinal);

        public Dictionary<string, List<string>> Index { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, string[]> DisplayedSpeakers { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, string> KeySpeakers { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, int> Counts { get; } = new(StringComparer.Ordinal);

        public string Intern(string speaker)
        {
            if (_speakers.TryGetValue(speaker, out var interned))
                return interned;
            _speakers.Add(speaker, speaker);
            return speaker;
        }

        /// <returns>The distinct speakers, female form first; at least one of both is not null.</returns>
        public string[] Speakers(string? female, string? male)
        {
            if (female is not null && male is not null && !string.Equals(female, male, StringComparison.Ordinal))
                return [Intern(female), Intern(male)];

            var speaker = Intern((female ?? male)!);
            if (!_singleSpeakers.TryGetValue(speaker, out var single))
                _singleSpeakers.Add(speaker, single = [speaker]);
            return single;
        }
    }
}
