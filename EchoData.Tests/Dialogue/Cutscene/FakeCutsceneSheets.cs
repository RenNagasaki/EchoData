using EchoData.Dialogue;
using Lumina.Data;
using Lumina.Text.ReadOnly;

namespace EchoData.Tests.Dialogue.Cutscene;

/// <summary>Sheets in the given name order; a sheet without rows stands for an unreadable one.</summary>
internal sealed class FakeCutsceneSheets : ICutsceneSheets
{
    private readonly List<string> names = [];
    private readonly Dictionary<string, List<CutsceneSheetRow>?> sheets = new(StringComparer.Ordinal);

    public List<string> ReadSheets { get; } = [];

    /// <summary>Called with the sheet name before its rows are returned.</summary>
    public Action<string>? OnRows { get; set; }

    public FakeCutsceneSheets Sheet(string name, params (uint RowId, string Key, string MacroText)[] rows)
    {
        names.Add(name);
        sheets[name] = rows
            .Select(r => new CutsceneSheetRow(r.RowId, true, r.Key, ReadOnlySeString.FromMacroString(r.MacroText)))
            .ToList();
        return this;
    }

    public FakeCutsceneSheets UnreadableSheet(string name)
    {
        names.Add(name);
        sheets[name] = null;
        return this;
    }

    public FakeCutsceneSheets UnreadableRow(string name, uint rowId)
    {
        sheets[name]!.Add(new CutsceneSheetRow(rowId, false, "", default));
        return this;
    }

    public IReadOnlyList<string> SheetNames(ICollection<string> diagnostics) => names;

    public IReadOnlyList<CutsceneSheetRow>? Rows(string sheetName, Language language, ICollection<string> diagnostics)
    {
        ReadSheets.Add(sheetName);
        OnRows?.Invoke(sheetName);
        var rows = sheets[sheetName];
        if (rows is null)
            diagnostics.Add($"sheet: {sheetName} SheetNotFoundException");
        return rows;
    }
}
