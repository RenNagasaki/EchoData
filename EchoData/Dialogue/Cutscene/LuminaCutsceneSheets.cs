using System;
using System.Collections.Generic;
using System.IO;
using Lumina.Data;
using Lumina.Data.Structs.Excel;
using Lumina.Excel;
using Lumina.Excel.Exceptions;

namespace EchoData.Dialogue;

internal sealed class LuminaCutsceneSheets : ICutsceneSheets
{
    private const int KeyColumn = 0;

    private readonly ExcelModule _excel;
    private readonly HashSet<string> _rootsWithoutRows = new(StringComparer.Ordinal);

    public LuminaCutsceneSheets(ExcelModule excel)
    {
        _excel = excel;
    }

    public IReadOnlyList<string> SheetNames(ICollection<string> diagnostics) => _excel.SheetNames;

    public IReadOnlyList<CutsceneSheetRow>? Rows(string sheetName, Language language, ICollection<string> diagnostics)
    {
        ExcelSheet<RawRow> sheet;
        try
        {
            sheet = _excel.GetSheet<RawRow>(language, sheetName);
        }
        catch (Exception e) when (e is SheetNotFoundException or UnsupportedLanguageException
                                      or MismatchedColumnHashException or NotSupportedException)
        {
            diagnostics.Add($"sheet: {sheetName} {e.GetType().Name}");
            return null;
        }

        if (sheet.Count == 0)
        {
            ReportNoRows(sheetName, language, diagnostics);
            return null;
        }

        if (!HasStringColumns(sheet.Columns))
        {
            diagnostics.Add($"column: {sheetName} key and text columns are not strings ({sheet.Columns.Count} columns)");
            return null;
        }

        var rows = new List<CutsceneSheetRow>(sheet.Count);
        foreach (var row in sheet)
            rows.Add(Read(row));

        return rows;
    }

    private static CutsceneSheetRow Read(RawRow row)
    {
        try
        {
            return new CutsceneSheetRow(
                row.RowId,
                true,
                row.ReadStringColumn(KeyColumn).ExtractText(),
                row.ReadStringColumn(DialogueRowKeys.ScriptSheetTextColumn));
        }
        catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException or InvalidDataException)
        {
            return new CutsceneSheetRow(row.RowId, false, "", default);
        }
    }

    private static bool HasStringColumns(IReadOnlyList<ExcelColumnDefinition> columns) =>
        columns.Count > DialogueRowKeys.ScriptSheetTextColumn
        && columns[KeyColumn].Type == ExcelColumnDataType.String
        && columns[DialogueRowKeys.ScriptSheetTextColumn].Type == ExcelColumnDataType.String;

    // Lumina returns empty sheets for a language the install does not ship; report that once per root folder.
    private void ReportNoRows(string sheetName, Language language, ICollection<string> diagnostics)
    {
        var slash = sheetName.IndexOf('/');
        var root = slash < 0 ? sheetName : sheetName[..slash];
        if (_rootsWithoutRows.Add(root))
            diagnostics.Add($"sheet: {root}/* no rows for {language}");
    }
}
