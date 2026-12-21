using System.Collections.Generic;
using Lumina.Data;
using Lumina.Text.ReadOnly;

namespace EchoData.Dialogue;

/// <summary>One row of a script sheet as the cutscene index reads it.</summary>
/// <param name="RowId">Row id in the sheet.</param>
/// <param name="Readable">False when the row's columns could not be read; key and text are empty then.</param>
/// <param name="Key">Text key (column 0), e.g. <c>TEXT_VOICEMAN_05400_000430_YSHTOLA</c>.</param>
/// <param name="Text">Raw text (column 1).</param>
internal readonly record struct CutsceneSheetRow(uint RowId, bool Readable, string Key, ReadOnlySeString Text);

/// <summary>Game data access of the cutscene text index; faked in tests.</summary>
internal interface ICutsceneSheets
{
    /// <summary>All sheet names of the game data (the builder filters them).</summary>
    IReadOnlyList<string> SheetNames(ICollection<string> diagnostics);

    /// <summary>Rows of a script sheet in one language, or null when the sheet cannot be read or has no rows.</summary>
    IReadOnlyList<CutsceneSheetRow>? Rows(string sheetName, Language language, ICollection<string> diagnostics);
}
