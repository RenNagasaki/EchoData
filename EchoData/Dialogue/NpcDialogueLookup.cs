using System;
using System.Collections.Generic;
using System.Linq;
using Lumina.Data;
using Lumina.Excel;
using Lumina.Text.ReadOnly;

namespace EchoData.Dialogue;

/// <summary>
/// Resolves an NPC's ENpcData values (quest, DefaultTalk, CustomTalk and intermediate sheets) to raw
/// lines. Stateless; thread-safe as far as the <see cref="ExcelModule"/> is.
/// </summary>
public sealed class NpcDialogueLookup : INpcDialogueLookup
{
    private readonly IDialogueSheets _sheets;

    /// <summary>Creates a lookup over the game's Excel sheets.</summary>
    /// <param name="excel">Lumina Excel module, e.g. Dalamud's <c>IDataManager.Excel</c>.</param>
    public NpcDialogueLookup(ExcelModule excel) : this(new LuminaDialogueSheets(excel))
    {
    }

    internal NpcDialogueLookup(IDialogueSheets sheets)
    {
        _sheets = sheets;
    }

    /// <inheritdoc />
    public NpcDialogue GetLines(uint enpcBaseId, Language language)
    {
        var diagnostics = new List<string>();
        var refs = _sheets.NpcDataRefs(enpcBaseId, diagnostics);
        if (refs is null)
            return new NpcDialogue(false, [], [], diagnostics.Distinct().ToList());

        var result = new Collector(language, diagnostics);
        var seen = new HashSet<uint>();
        foreach (var value in refs)
        {
            if (!seen.Add(value))
                continue;
            if (!Resolve(value, result))
                result.Unresolved.Add(value);
        }

        return new NpcDialogue(true, result.Lines, result.Unresolved, diagnostics.Distinct().ToList());
    }

    private const uint SwitchTalkHandlerType = 0x001F;

    private static readonly IntermediateSheet SwitchTalkVariation =
        IntermediateSheets.All.Single(s => s.Name == "SwitchTalkVariation");

    private bool Resolve(uint value, Collector result) =>
        (value >> 16) switch
        {
            DialogueRowKeys.QuestHandlerType => ResolveQuest(value, result),
            DialogueRowKeys.CustomTalkHandlerType => ResolveCustomTalk(value, result),
            DialogueRowKeys.DefaultTalkHandlerType => AddDefaultTalk(value, value, result),
            DialogueRowKeys.GuildleveAssignmentHandlerType => ResolveGuildleveAssignment(value, result),
            _ => ResolveIntermediate(value, result),
        };

    private bool ResolveQuest(uint value, Collector result)
    {
        var id = _sheets.QuestId(value, result.Diagnostics);
        return id is not null && AddScript(DialogueRowKeys.QuestSheetName(value, id), value, result);
    }

    private bool ResolveCustomTalk(uint value, Collector result)
    {
        var name = _sheets.CustomTalkName(value, result.Diagnostics);
        return name is not null && AddScript(DialogueRowKeys.CustomTalkSheetName(value, name), value, result);
    }

    private bool AddScript(string sheetName, uint value, Collector result)
    {
        var rows = _sheets.ScriptRows(sheetName, result.Language, result.Diagnostics);
        if (rows is null)
            return false;
        foreach (var row in rows)
            result.Add(DialogueRowKeys.ScriptRowKey(sheetName, row.RowId), row.Text, value);
        return true;
    }

    private bool AddDefaultTalk(uint row, uint value, Collector result)
    {
        var texts = _sheets.DefaultTalkTexts(row, result.Language, result.Diagnostics);
        if (texts is null)
            return false;
        for (var column = 0; column < texts.Count; column++)
            result.Add(DialogueRowKeys.DefaultTalkRowKey(row, column), texts[column], value);
        return true;
    }

    // Resolved once any row links a DefaultTalk or SwitchTalk row, even if that row does not exist.
    private bool ResolveGuildleveAssignment(uint value, Collector result)
    {
        var row = _sheets.GuildleveAssignmentTalkRow(value, result.Diagnostics);
        if (row is not { } talkRow)
            return false;

        var texts = _sheets.GuildleveAssignmentTalkTexts(talkRow, result.Language, result.Diagnostics);
        if (texts is null)
            return false;
        for (var index = 0; index < texts.Count; index++)
        {
            if (!IsGuildleveTalkPlaceholder(texts[index]))
                result.Add(DialogueRowKeys.GuildleveAssignmentTalkRowKey(talkRow, index), texts[index], value);
        }

        return true;
    }

    // Unused Talk entries hold the bare text "0" in every language.
    private static bool IsGuildleveTalkPlaceholder(ReadOnlySeString text) => text.Data.Span.SequenceEqual("0"u8);

    private bool ResolveIntermediate(uint value, Collector result)
    {
        var anyDialogueLink = false;
        result.UnusableLanguage = false;
        foreach (var sheet in IntermediateSheets.All)
        {
            var linked = _sheets.LinkedValues(sheet, value, result.Diagnostics);
            if (linked is null)
                continue;
            foreach (var link in linked)
            {
                if (link >> 16 == SwitchTalkHandlerType)
                {
                    anyDialogueLink = true;
                    AddSwitchTalk(link, value, result);
                }
                else
                    anyDialogueLink |= AddLinkedDefaultTalk(sheet, value, link, value, result);
            }
        }

        return anyDialogueLink && !result.UnusableLanguage;
    }

    private void AddSwitchTalk(uint switchTalkRow, uint value, Collector result)
    {
        var linked = _sheets.LinkedValues(SwitchTalkVariation, switchTalkRow, result.Diagnostics);
        if (linked is null)
            return;
        foreach (var link in linked)
            _ = AddLinkedDefaultTalk(SwitchTalkVariation, switchTalkRow, link, value, result);
    }

    // True for a DefaultTalk link, whether or not its row exists.
    private bool AddLinkedDefaultTalk(IntermediateSheet sheet, uint row, uint link, uint value, Collector result)
    {
        if (link >> 16 != DialogueRowKeys.DefaultTalkHandlerType)
        {
            result.Diagnostics.Add($"link: {sheet.Name} 0x{row:X8} 0x{link:X8}");
            return false;
        }

        var before = result.Diagnostics.Count;
        if (!AddDefaultTalk(link, value, result) && HasNewSheetDiagnostic(result.Diagnostics, before))
            result.UnusableLanguage = true;
        return true;
    }

    // The adapter reports a sheet: entry only for an unusable sheet or language, never for a missing row.
    private static bool HasNewSheetDiagnostic(List<string> diagnostics, int before) =>
        diagnostics.Skip(before).Any(d => d.StartsWith($"sheet: {DialogueRowKeys.DefaultTalkSheetName} ", System.StringComparison.Ordinal));

    private sealed class Collector(Language language, List<string> diagnostics)
    {
        private readonly HashSet<string> _keys = [];

        public Language Language { get; } = language;

        public List<string> Diagnostics { get; } = diagnostics;

        public List<DialogueLine> Lines { get; } = [];

        public List<uint> Unresolved { get; } = [];

        public bool UnusableLanguage { get; set; }

        public void Add(string rowKey, ReadOnlySeString text, uint sourceRef)
        {
            if (!text.IsEmpty && _keys.Add(rowKey))
                Lines.Add(new DialogueLine(rowKey, text, sourceRef));
        }
    }
}
