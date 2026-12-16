using System.Reflection;
using EchoData.Dialogue;
using Lumina.Data;
using Lumina.Data.Files.Excel;
using Lumina.Data.Structs.Excel;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace EchoData.Tests.Integration;

[Collection(GameDataFixture.CollectionName)]
public class LuminaDialogueSheetsTests
{
    private const uint QuestRowId = 0x00010185;
    private const uint DefaultTalkRowId = 0x00090186;
    private const ushort SwitchTalkHandlerType = 0x001F;

    private readonly GameDataFixture _game;
    private readonly List<string> _diagnostics = [];

    public LuminaDialogueSheetsTests(GameDataFixture game)
    {
        _game = game;
    }

    private LuminaDialogueSheets Sheets => new(_game.Excel);

    private string QuestScriptSheet => DialogueRowKeys.QuestSheetName(QuestRowId, Sheets.QuestId(QuestRowId, _diagnostics)!);

    [GameDataFact]
    public void NpcDataRefs_KnownNpcs_ContainMeasuredValues()
    {
        Assert.Contains(0x000B0147u, Sheets.NpcDataRefs(1017072, _diagnostics)!);
        Assert.Equal([0x00090186u, 0x00010185u, 0x000100EEu], Sheets.NpcDataRefs(1001678, _diagnostics)!);
        Assert.Superset(new HashSet<uint> { 0x00060006, 0x000102AF }, Sheets.NpcDataRefs(1001794, _diagnostics)!.ToHashSet());
        Assert.Superset(new HashSet<uint> { 0x00230009, 0x000B009D }, Sheets.NpcDataRefs(1001353, _diagnostics)!.ToHashSet());
        Assert.Empty(_diagnostics);
    }

    [GameDataFact]
    public void NpcDataRefs_MissingNpc_ReturnsNullWithoutDiagnostic()
    {
        Assert.Null(Sheets.NpcDataRefs(1, _diagnostics));
        Assert.Empty(_diagnostics);
    }

    [GameDataFact]
    public void QuestId_And_CustomTalkName_ReadTheirSheets()
    {
        Assert.EndsWith("_00389", Sheets.QuestId(QuestRowId, _diagnostics));
        Assert.StartsWith("CmnDef", Sheets.CustomTalkName(0x000B0147, _diagnostics));
        Assert.Null(Sheets.QuestId(0xFFFFFFFF, _diagnostics));
        Assert.Null(Sheets.CustomTalkName(0xFFFFFFFF, _diagnostics));
        Assert.Empty(_diagnostics);
    }

    [GameDataFact]
    public void IntermediateSheets_EveryColumnIsAnInRangeIntegerColumn()
    {
        foreach (var sheet in IntermediateSheets.All)
        {
            var definitions = sheet.Subrows
                ? _game.Excel.GetSubrowSheet<RawSubrow>(name: sheet.Name).Columns
                : _game.Excel.GetSheet<RawRow>(name: sheet.Name).Columns;

            foreach (var column in sheet.Columns)
            {
                Assert.True(column < definitions.Count, $"{sheet.Name} column {column} of {definitions.Count}");
                Assert.True(
                    definitions[column].Type is ExcelColumnDataType.UInt32 or ExcelColumnDataType.Int32,
                    $"{sheet.Name} column {column} is {definitions[column].Type}");
            }

            Assert.NotNull(Sheets.LinkedValues(sheet, RowIds(sheet).First(), _diagnostics));
            Assert.Empty(_diagnostics);
        }
    }

    [GameDataFact]
    public void IntermediateSheets_LinkedValuesHaveTheExpectedIdFormat()
    {
        var switchTalk = _game.Excel.GetSubrowSheet<RawSubrow>(name: "SwitchTalkVariation");
        foreach (var sheet in IntermediateSheets.All)
        {
            foreach (var rowId in RowIds(sheet))
            {
                foreach (var value in Sheets.LinkedValues(sheet, rowId, _diagnostics)!)
                {
                    var prefix = value >> 16;
                    var valid = prefix == DialogueRowKeys.DefaultTalkHandlerType
                                || (sheet.Name == "Warp" && prefix == SwitchTalkHandlerType && switchTalk.HasRow(value));
                    Assert.True(valid, $"{sheet.Name} 0x{rowId:X8} links 0x{value:X8}");
                }
            }
        }

        Assert.Empty(_diagnostics);
    }

    [GameDataFact]
    public void IntermediateSheets_EachLinksAtLeastOneSpokenDefaultTalkRow()
    {
        foreach (var sheet in IntermediateSheets.All)
        {
            var found = RowIds(sheet).Any(rowId => Sheets.LinkedValues(sheet, rowId, _diagnostics)!
                .Where(value => value >> 16 == DialogueRowKeys.DefaultTalkHandlerType)
                .Any(value => Sheets.DefaultTalkTexts(value, Language.English, _diagnostics) is [var first, ..] && !first.IsEmpty));
            Assert.True(found, $"{sheet.Name} links no DefaultTalk row with a first text");
        }

        Assert.Empty(_diagnostics);
    }

    [GameDataFact]
    public void LinkedValues_MeasuredRows()
    {
        Assert.Contains(Sheets.LinkedValues(Table("TripleTriad"), 0x00230009, _diagnostics)!, value => value != 0);
        Assert.Contains(0x001F06E2u, Sheets.LinkedValues(Table("Warp"), 0x000201DA, _diagnostics)!);
        Assert.Null(Sheets.LinkedValues(Table("GilShop"), 0x00230009, _diagnostics));
        Assert.Empty(_diagnostics);
    }

    [GameDataFact]
    public void TypedSheets_MatchTheGameColumnHashes()
    {
        AssertHash<ENpcBase>();
        AssertHash<Quest>();
        AssertHash<CustomTalk>();
        AssertHash<DefaultTalk>();
        AssertHash<GuildleveAssignment>();
        AssertHash<GuildleveAssignmentTalk>();
    }

    [GameDataFact]
    public void GuildleveAssignment_EveryRowLinksAnExistingTalkRow()
    {
        var talk = _game.Excel.GetSheet<GuildleveAssignmentTalk>();
        var assignments = _game.Excel.GetSheet<GuildleveAssignment>();

        Assert.Equal(7u, Sheets.GuildleveAssignmentTalkRow(0x00060006, _diagnostics));
        Assert.Null(Sheets.GuildleveAssignmentTalkRow(0x0006FFFF, _diagnostics));
        Assert.All(assignments, row => Assert.True(
            row.RowId >> 16 == DialogueRowKeys.GuildleveAssignmentHandlerType && talk.HasRow(row.AssignmentTalk.RowId),
            $"GuildleveAssignment 0x{row.RowId:X8} -> {row.AssignmentTalk.RowId}"));
        Assert.Empty(_diagnostics);
    }

    // The lookup drops "0" entries. In rows an NPC reaches they sit at the same index in every language,
    // except row 5 index 2, "0" only in Japanese (that key is missing there, like an empty text).
    [GameDataFact]
    public void GuildleveAssignmentTalk_ZeroPlaceholdersOfNpcRowsMatchEnglishExceptOneJapaneseSlot()
    {
        var npcValues = _game.Excel.GetSheet<ENpcBase>()
            .SelectMany(npc => npc.ENpcData.Select(data => data.RowId))
            .Where(value => value >> 16 == DialogueRowKeys.GuildleveAssignmentHandlerType)
            .ToHashSet();
        var assignments = _game.Excel.GetSheet<GuildleveAssignment>();
        var linked = npcValues.Where(assignments.HasRow).Select(value => assignments.GetRow(value).AssignmentTalk.RowId).ToHashSet();

        Assert.DoesNotContain(1u, linked);
        var english = Zeros(Language.English);

        Assert.Contains((7u, 5), english);
        Assert.Equal(english, Zeros(Language.German));
        Assert.Equal(english, Zeros(Language.French));
        Assert.Equal([(5u, 2)], Zeros(Language.Japanese).Except(english));
        Assert.Empty(english.Except(Zeros(Language.Japanese)));

        List<(uint Row, int Index)> Zeros(Language language) =>
            _game.Excel.GetSheet<GuildleveAssignmentTalk>(language)
                .Where(row => linked.Contains(row.RowId))
                .SelectMany(row => Enumerable.Range(0, row.Talk.Count)
                    .Where(i => row.Talk[i].ExtractText() == "0")
                    .Select(i => (row.RowId, i)))
                .ToList();
    }

    [GameDataFact]
    public void UnknownSheet_ReturnsNullWithSheetDiagnostic()
    {
        Assert.Null(Sheets.ScriptRows("quest/999/NoSuchSheet_99999", Language.English, _diagnostics));
        Assert.Null(Sheets.LinkedValues(new IntermediateSheet("NoSuchSheet", [1], false), 1, _diagnostics));
        Assert.Equal(
            ["sheet: quest/999/NoSuchSheet_99999 SheetNotFoundException", "sheet: NoSuchSheet SheetNotFoundException"],
            _diagnostics);
    }

    [GameDataFact]
    public void SubrowSheetRequestedAsRowSheet_ReturnsNullWithSheetDiagnostic()
    {
        var sheet = new IntermediateSheet("SwitchTalkVariation", [3], false);

        Assert.Null(Sheets.LinkedValues(sheet, 0x001F0001, _diagnostics));
        Assert.Equal(["sheet: SwitchTalkVariation NotSupportedException"], _diagnostics);
    }

    [GameDataFact]
    public void LanguageWithoutData_ReturnsNullWithSheetDiagnostic()
    {
        var scriptSheet = QuestScriptSheet;

        Assert.Null(Sheets.ScriptRows(scriptSheet, Language.Korean, _diagnostics));
        Assert.Null(Sheets.DefaultTalkTexts(DefaultTalkRowId, Language.Korean, _diagnostics));
        Assert.Equal([$"sheet: {scriptSheet} no rows for Korean", "sheet: DefaultTalk no rows for Korean"], _diagnostics);
    }

    [GameDataFact]
    public void LinkedValues_ColumnOutOfRange_IsLeftOutWithColumnDiagnostic()
    {
        var gilShop = _game.Excel.GetSheet<RawRow>(name: "GilShop");

        var values = Sheets.LinkedValues(new IntermediateSheet("GilShop", [9999], false), gilShop.First().RowId, _diagnostics);

        Assert.Empty(values!);
        Assert.Equal([$"column: GilShop 9999 out of range ({gilShop.Columns.Count} columns)"], _diagnostics);
    }

    [GameDataFact]
    public void LinkedValues_ColumnOfOtherType_IsLeftOutWithColumnDiagnostic()
    {
        var gilShop = _game.Excel.GetSheet<RawRow>(name: "GilShop");
        var column = Enumerable.Range(0, gilShop.Columns.Count)
            .First(c => gilShop.Columns[c].Type is not (ExcelColumnDataType.UInt32 or ExcelColumnDataType.Int32));

        var values = Sheets.LinkedValues(new IntermediateSheet("GilShop", [column], false), gilShop.First().RowId, _diagnostics);

        Assert.Empty(values!);
        Assert.Equal([$"column: GilShop {column} type {gilShop.Columns[column].Type}"], _diagnostics);
    }

    [GameDataFact]
    public void DefaultTalkTexts_UseTheFullRowId()
    {
        var texts = Sheets.DefaultTalkTexts(DefaultTalkRowId, Language.English, _diagnostics);

        Assert.Equal(3, texts!.Count);
        Assert.Contains("full speed ahead", texts[0].ExtractText());
        Assert.Null(Sheets.DefaultTalkTexts(390, Language.English, _diagnostics));
        Assert.Empty(_diagnostics);
    }

    [GameDataFact]
    public void ScriptRows_ReadTheTextColumnPerLanguage()
    {
        var english = Sheets.ScriptRows(QuestScriptSheet, Language.English, _diagnostics)!;
        var german = Sheets.ScriptRows(QuestScriptSheet, Language.German, _diagnostics)!;

        Assert.NotEmpty(english);
        Assert.Equal(english.Select(row => row.RowId), german.Select(row => row.RowId));
        Assert.Contains("Kekezani", english[0].Text.ExtractText());
        Assert.Contains("Pflichten", german[0].Text.ExtractText());
        Assert.Empty(_diagnostics);
    }

    private static IntermediateSheet Table(string name) => IntermediateSheets.All.Single(sheet => sheet.Name == name);

    private List<uint> RowIds(IntermediateSheet sheet) => sheet.Subrows
        ? _game.Excel.GetSubrowSheet<RawSubrow>(name: sheet.Name).Select(rows => rows.RowId).ToList()
        : _game.Excel.GetSheet<RawRow>(name: sheet.Name).Select(row => row.RowId).ToList();

    private void AssertHash<T>()
        where T : struct, IExcelRow<T>
    {
        var attribute = typeof(T).GetCustomAttribute<SheetAttribute>()!;
        var header = _game.GameData.GetFile<ExcelHeaderFile>($"exd/{attribute.Name}.exh")!;

        Assert.Equal(attribute.ColumnHash, header.GetColumnsHash());
    }
}
