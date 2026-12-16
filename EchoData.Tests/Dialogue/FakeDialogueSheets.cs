using EchoData.Dialogue;
using Lumina.Data;
using Lumina.Text.ReadOnly;

namespace EchoData.Tests.Dialogue;

internal sealed class FakeDialogueSheets : IDialogueSheets
{
    private readonly Dictionary<uint, uint[]> _npcs = [];
    private readonly Dictionary<uint, string> _questIds = [];
    private readonly Dictionary<uint, string> _customTalkNames = [];
    private readonly Dictionary<(string Sheet, Language Language), ScriptRow[]> _scripts = [];
    private readonly Dictionary<(uint Row, Language Language), ReadOnlySeString[]> _defaultTalks = [];
    private readonly Dictionary<uint, uint> _guildleveAssignments = [];
    private readonly Dictionary<(uint Row, Language Language), ReadOnlySeString[]> _guildleveTalks = [];
    private readonly Dictionary<(string Sheet, uint Row), Dictionary<(int Column, int Subrow), uint>> _links = [];
    private readonly List<string> _injectedDiagnostics = [];
    private readonly HashSet<Language> _languagesWithoutData = [];

    public FakeDialogueSheets Npc(uint enpcBaseId, params uint[] refs)
    {
        _npcs[enpcBaseId] = refs;
        return this;
    }

    public FakeDialogueSheets Quest(uint questRowId, string questId)
    {
        _questIds[questRowId] = questId;
        return this;
    }

    public FakeDialogueSheets CustomTalk(uint customTalkRowId, string name)
    {
        _customTalkNames[customTalkRowId] = name;
        return this;
    }

    public FakeDialogueSheets Script(string sheetName, Language language, params (uint Row, string Text)[] rows)
    {
        _scripts[(sheetName, language)] = rows.Select(r => new ScriptRow(r.Row, new ReadOnlySeString(r.Text))).ToArray();
        return this;
    }

    public FakeDialogueSheets DefaultTalk(uint rowId, Language language, params string[] texts)
    {
        _defaultTalks[(rowId, language)] = texts.Select(t => new ReadOnlySeString(t)).ToArray();
        return this;
    }

    public FakeDialogueSheets GuildleveAssignment(uint assignmentRowId, uint talkRowId)
    {
        _guildleveAssignments[assignmentRowId] = talkRowId;
        return this;
    }

    public FakeDialogueSheets GuildleveAssignmentTalk(uint rowId, Language language, params string[] texts)
    {
        _guildleveTalks[(rowId, language)] = texts.Select(t => new ReadOnlySeString(t)).ToArray();
        return this;
    }

    public FakeDialogueSheets Link(string sheetName, uint rowId, int column, uint value, int subrow = 0)
    {
        IntermediateRow(sheetName, rowId)[(column, subrow)] = value;
        return this;
    }

    public FakeDialogueSheets IntermediateRowWithoutValues(string sheetName, uint rowId)
    {
        IntermediateRow(sheetName, rowId);
        return this;
    }

    // Mirrors the adapter: script and DefaultTalk sheets of this language are empty.
    public FakeDialogueSheets LanguageWithoutData(Language language)
    {
        _languagesWithoutData.Add(language);
        return this;
    }

    // Written into the sink on every call, so the lookup sees each entry more than once.
    public FakeDialogueSheets InjectDiagnostic(string entry)
    {
        _injectedDiagnostics.Add(entry);
        return this;
    }

    public IReadOnlyList<uint>? NpcDataRefs(uint enpcBaseId, ICollection<string> diagnostics) =>
        Report(diagnostics, _npcs.GetValueOrDefault(enpcBaseId));

    public string? QuestId(uint questRowId, ICollection<string> diagnostics) =>
        Report(diagnostics, _questIds.GetValueOrDefault(questRowId));

    public string? CustomTalkName(uint customTalkRowId, ICollection<string> diagnostics) =>
        Report(diagnostics, _customTalkNames.GetValueOrDefault(customTalkRowId));

    public IReadOnlyList<ScriptRow>? ScriptRows(string sheetName, Language language, ICollection<string> diagnostics) =>
        NoData(sheetName, language, diagnostics) ? null : Report(diagnostics, _scripts.GetValueOrDefault((sheetName, language)));

    public IReadOnlyList<ReadOnlySeString>? DefaultTalkTexts(uint rowId, Language language, ICollection<string> diagnostics) =>
        NoData("DefaultTalk", language, diagnostics) ? null : Report(diagnostics, _defaultTalks.GetValueOrDefault((rowId, language)));

    public uint? GuildleveAssignmentTalkRow(uint assignmentRowId, ICollection<string> diagnostics)
    {
        Report<object>(diagnostics, null);
        return _guildleveAssignments.TryGetValue(assignmentRowId, out var row) ? row : null;
    }

    public IReadOnlyList<ReadOnlySeString>? GuildleveAssignmentTalkTexts(uint rowId, Language language, ICollection<string> diagnostics) =>
        NoData("GuildleveAssignmentTalk", language, diagnostics) ? null : Report(diagnostics, _guildleveTalks.GetValueOrDefault((rowId, language)));

    private bool NoData(string sheetName, Language language, ICollection<string> diagnostics)
    {
        if (!_languagesWithoutData.Contains(language))
            return false;
        diagnostics.Add($"sheet: {sheetName} no rows for {language}");
        return true;
    }

    public IReadOnlyList<uint>? LinkedValues(IntermediateSheet sheet, uint rowId, ICollection<string> diagnostics)
    {
        if (!_links.TryGetValue((sheet.Name, rowId), out var cells))
            return Report<IReadOnlyList<uint>>(diagnostics, null);

        var subrows = sheet.Subrows ? cells.Keys.Select(k => k.Subrow).Distinct().Order().ToList() : [0];
        var values = new List<uint>();
        foreach (var subrow in subrows)
        {
            foreach (var column in sheet.Columns)
            {
                if (cells.TryGetValue((column, subrow), out var value) && value != 0)
                    values.Add(value);
            }
        }

        return Report<IReadOnlyList<uint>>(diagnostics, values);
    }

    private Dictionary<(int Column, int Subrow), uint> IntermediateRow(string sheetName, uint rowId)
    {
        if (!_links.TryGetValue((sheetName, rowId), out var cells))
        {
            cells = [];
            _links[(sheetName, rowId)] = cells;
        }

        return cells;
    }

    private T? Report<T>(ICollection<string> diagnostics, T? result) where T : class
    {
        foreach (var entry in _injectedDiagnostics)
            diagnostics.Add(entry);
        return result;
    }
}
