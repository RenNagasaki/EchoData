using System;
using System.Collections.Generic;
using Lumina.Data;
using Lumina.Data.Structs.Excel;
using Lumina.Excel;
using Lumina.Excel.Exceptions;
using Lumina.Excel.Sheets;
using Lumina.Text.ReadOnly;

namespace EchoData.Dialogue;

internal sealed class LuminaDialogueSheets : IDialogueSheets
{
    private readonly ExcelModule _excel;

    public LuminaDialogueSheets(ExcelModule excel)
    {
        _excel = excel;
    }

    public IReadOnlyList<uint>? NpcDataRefs(uint enpcBaseId, ICollection<string> diagnostics)
    {
        var sheet = Open(nameof(ENpcBase), () => _excel.GetSheet<ENpcBase>(), diagnostics);
        if (sheet is null || !sheet.TryGetRow(enpcBaseId, out var row))
            return null;

        var refs = new List<uint>();
        foreach (var data in row.ENpcData)
        {
            if (data.RowId != 0)
                refs.Add(data.RowId);
        }

        return refs;
    }

    public string? QuestId(uint questRowId, ICollection<string> diagnostics)
    {
        var sheet = Open(nameof(Quest), () => _excel.GetSheet<Quest>(), diagnostics);
        if (sheet is null || !sheet.TryGetRow(questRowId, out var row))
            return null;

        return NullIfEmpty(row.Id.ExtractText());
    }

    public string? CustomTalkName(uint customTalkRowId, ICollection<string> diagnostics)
    {
        var sheet = Open(nameof(CustomTalk), () => _excel.GetSheet<CustomTalk>(), diagnostics);
        if (sheet is null || !sheet.TryGetRow(customTalkRowId, out var row))
            return null;

        return NullIfEmpty(row.Name.ExtractText());
    }

    public IReadOnlyList<ScriptRow>? ScriptRows(string sheetName, Language language, ICollection<string> diagnostics)
    {
        var sheet = Open(sheetName, () => _excel.GetSheet<RawRow>(language, sheetName), diagnostics);
        if (sheet is null || IsEmptyForLanguage(sheet.Count, sheetName, language, diagnostics))
            return null;

        var rows = new List<ScriptRow>(sheet.Count);
        foreach (var row in sheet)
            rows.Add(new ScriptRow(row.RowId, row.ReadStringColumn(DialogueRowKeys.ScriptSheetTextColumn)));

        return rows;
    }

    public IReadOnlyList<ReadOnlySeString>? DefaultTalkTexts(uint rowId, Language language, ICollection<string> diagnostics)
    {
        var name = DialogueRowKeys.DefaultTalkSheetName;
        var sheet = Open(name, () => _excel.GetSheet<DefaultTalk>(language), diagnostics);
        if (sheet is null || IsEmptyForLanguage(sheet.Count, name, language, diagnostics))
            return null;

        return sheet.TryGetRow(rowId, out var row) ? ToList(row.Text) : null;
    }

    public uint? GuildleveAssignmentTalkRow(uint assignmentRowId, ICollection<string> diagnostics)
    {
        var sheet = Open(nameof(GuildleveAssignment), () => _excel.GetSheet<GuildleveAssignment>(), diagnostics);
        if (sheet is null || !sheet.TryGetRow(assignmentRowId, out var row))
            return null;

        return row.AssignmentTalk.RowId;
    }

    public IReadOnlyList<ReadOnlySeString>? GuildleveAssignmentTalkTexts(uint rowId, Language language, ICollection<string> diagnostics)
    {
        var name = DialogueRowKeys.GuildleveAssignmentTalkSheetName;
        var sheet = Open(name, () => _excel.GetSheet<GuildleveAssignmentTalk>(language), diagnostics);
        if (sheet is null || IsEmptyForLanguage(sheet.Count, name, language, diagnostics))
            return null;

        return sheet.TryGetRow(rowId, out var row) ? ToList(row.Talk) : null;
    }

    private static List<ReadOnlySeString> ToList(Collection<ReadOnlySeString> texts)
    {
        var list = new List<ReadOnlySeString>(texts.Count);
        foreach (var text in texts)
            list.Add(text);

        return list;
    }

    public IReadOnlyList<uint>? LinkedValues(IntermediateSheet sheet, uint rowId, ICollection<string> diagnostics)
    {
        if (sheet.Subrows)
        {
            var subrowSheet = Open(sheet.Name, () => _excel.GetSubrowSheet<RawSubrow>(null, sheet.Name), diagnostics);
            if (subrowSheet is null)
                return null;

            var columns = UsableColumns(sheet, subrowSheet.Columns, diagnostics);
            if (!subrowSheet.TryGetRow(rowId, out var subrows))
                return null;

            var values = new List<uint>();
            foreach (var subrow in subrows)
            {
                foreach (var (column, signed) in columns)
                    AddNonZero(values, signed ? unchecked((uint)subrow.ReadInt32Column(column)) : subrow.ReadUInt32Column(column));
            }

            return values;
        }

        var rowSheet = Open(sheet.Name, () => _excel.GetSheet<RawRow>(null, sheet.Name), diagnostics);
        if (rowSheet is null)
            return null;

        var rowColumns = UsableColumns(sheet, rowSheet.Columns, diagnostics);
        if (!rowSheet.TryGetRow(rowId, out var row))
            return null;

        var rowValues = new List<uint>();
        foreach (var (column, signed) in rowColumns)
            AddNonZero(rowValues, signed ? unchecked((uint)row.ReadInt32Column(column)) : row.ReadUInt32Column(column));

        return rowValues;
    }

    private static T? Open<T>(string name, Func<T> open, ICollection<string> diagnostics)
        where T : class
    {
        try
        {
            return open();
        }
        catch (Exception e) when (e is SheetNotFoundException or UnsupportedLanguageException
                                      or MismatchedColumnHashException or NotSupportedException)
        {
            diagnostics.Add($"sheet: {name} {e.GetType().Name}");
            return null;
        }
    }

    // Lumina returns an empty sheet instead of throwing for a language the install does not ship.
    private static bool IsEmptyForLanguage(int count, string name, Language language, ICollection<string> diagnostics)
    {
        if (count != 0)
            return false;

        diagnostics.Add($"sheet: {name} no rows for {language}");
        return true;
    }

    private static List<(int Column, bool Signed)> UsableColumns(
        IntermediateSheet sheet, IReadOnlyList<ExcelColumnDefinition> definitions, ICollection<string> diagnostics)
    {
        var usable = new List<(int, bool)>(sheet.Columns.Count);
        foreach (var column in sheet.Columns)
        {
            if (column < 0 || column >= definitions.Count)
            {
                diagnostics.Add($"column: {sheet.Name} {column} out of range ({definitions.Count} columns)");
                continue;
            }

            var type = definitions[column].Type;
            if (type == ExcelColumnDataType.UInt32)
                usable.Add((column, false));
            else if (type == ExcelColumnDataType.Int32)
                usable.Add((column, true));
            else
                diagnostics.Add($"column: {sheet.Name} {column} type {type}");
        }

        return usable;
    }

    private static void AddNonZero(List<uint> values, uint value)
    {
        if (value != 0)
            values.Add(value);
    }

    private static string? NullIfEmpty(string text) => text.Length == 0 ? null : text;
}
