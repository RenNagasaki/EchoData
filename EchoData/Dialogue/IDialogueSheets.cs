using System.Collections.Generic;
using Lumina.Data;
using Lumina.Text.ReadOnly;

namespace EchoData.Dialogue;

// null = missing or unusable data. Implementations never throw; unusable data (not a plain missing row)
// adds a prefixed entry to the diagnostics sink.
internal interface IDialogueSheets
{
    IReadOnlyList<uint>? NpcDataRefs(uint enpcBaseId, ICollection<string> diagnostics);

    string? QuestId(uint questRowId, ICollection<string> diagnostics);

    string? CustomTalkName(uint customTalkRowId, ICollection<string> diagnostics);

    IReadOnlyList<ScriptRow>? ScriptRows(string sheetName, Language language, ICollection<string> diagnostics);

    IReadOnlyList<ReadOnlySeString>? DefaultTalkTexts(uint rowId, Language language, ICollection<string> diagnostics);

    uint? GuildleveAssignmentTalkRow(uint assignmentRowId, ICollection<string> diagnostics);

    IReadOnlyList<ReadOnlySeString>? GuildleveAssignmentTalkTexts(uint rowId, Language language, ICollection<string> diagnostics);

    // Empty when the row exists but no column is usable.
    IReadOnlyList<uint>? LinkedValues(IntermediateSheet sheet, uint rowId, ICollection<string> diagnostics);
}

internal readonly record struct ScriptRow(uint RowId, ReadOnlySeString Text);
