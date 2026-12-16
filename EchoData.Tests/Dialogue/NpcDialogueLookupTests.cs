using EchoData.Dialogue;
using Lumina.Data;

namespace EchoData.Tests.Dialogue;

public class NpcDialogueLookupTests
{
    private const uint Npc = 1001678;
    private const uint QuestValue = 0x10000 + 389;
    private const string QuestSheet = "quest/003/Q";
    private const uint CustomTalkValue = 0x000B0000 + 327;
    private const uint DefaultTalkValue = 0x00090186;
    private const uint IntermediateValue = 0x00230009;
    private const uint UnknownValue = 0x00070006;
    private const uint GuildleveValue = 0x00060006;

    private const uint SwitchTalkValue = 0x001F0001;

    private static readonly Language En = Language.English;

    private static uint Dt(uint entry) => 0x00090000 + entry;

    private static NpcDialogue Lookup(FakeDialogueSheets sheets, Language? language = null) =>
        new NpcDialogueLookup(sheets).GetLines(Npc, language ?? En);

    private static string[] Keys(NpcDialogue result) => result.Lines.Select(l => l.RowKey).ToArray();

    private static string[] Texts(NpcDialogue result) => result.Lines.Select(l => l.Text.ExtractText()).ToArray();

    private static uint[] Sources(NpcDialogue result) => result.Lines.Select(l => l.SourceRef).ToArray();

    public static TheoryData<string> SheetNames()
    {
        var data = new TheoryData<string>();
        foreach (var sheet in IntermediateSheets.All)
            data.Add(sheet.Name);
        return data;
    }

    private static IntermediateSheet Sheet(string name) => IntermediateSheets.All.Single(s => s.Name == name);

    [Fact]
    public void Quest_YieldsNonEmptyScriptRows()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, QuestValue)
            .Quest(QuestValue, "Q")
            .Script(QuestSheet, En, (1, "a"), (2, ""), (3, "c"));

        var result = Lookup(sheets);

        Assert.True(result.NpcFound);
        Assert.Equal(["quest/003/Q/1", "quest/003/Q/3"], Keys(result));
        Assert.Equal(["a", "c"], Texts(result));
        Assert.Equal([QuestValue, QuestValue], Sources(result));
        Assert.Empty(result.UnresolvedRefs);
    }

    [Fact]
    public void CustomTalk_YieldsCustomKeys()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, CustomTalkValue)
            .CustomTalk(CustomTalkValue, "CtsAbc_00327")
            .Script("custom/003/CtsAbc_00327", En, (1, "hi"), (5, "yo"));

        var result = Lookup(sheets);

        Assert.Equal(["custom/003/CtsAbc_00327/1", "custom/003/CtsAbc_00327/5"], Keys(result));
        Assert.Equal(["hi", "yo"], Texts(result));
        Assert.Equal([CustomTalkValue, CustomTalkValue], Sources(result));
        Assert.Empty(result.UnresolvedRefs);
    }

    [Fact]
    public void CustomTalk_WithoutName_IsUnresolved()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, CustomTalkValue)
            .Script("custom/003/CtsAbc_00327", En, (1, "hi"));

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Equal([CustomTalkValue], result.UnresolvedRefs);
    }

    [Fact]
    public void DefaultTalk_YieldsOneLinePerNonEmptyColumn()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, DefaultTalkValue)
            .DefaultTalk(DefaultTalkValue, En, "x", "", "z");

        var result = Lookup(sheets);

        Assert.Equal(["DefaultTalk/590214/0", "DefaultTalk/590214/2"], Keys(result));
        Assert.Equal(["x", "z"], Texts(result));
        Assert.Equal([DefaultTalkValue, DefaultTalkValue], Sources(result));
        Assert.Empty(result.UnresolvedRefs);
    }

    [Fact]
    public void DefaultTalk_MissingRow_IsUnresolved()
    {
        var sheets = new FakeDialogueSheets().Npc(Npc, DefaultTalkValue);

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Equal([DefaultTalkValue], result.UnresolvedRefs);
    }

    [Fact]
    public void DefaultTalk_OnlyEmptyTexts_IsResolvedWithZeroLines()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, DefaultTalkValue)
            .DefaultTalk(DefaultTalkValue, En, "", "");

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Empty(result.UnresolvedRefs);
    }

    [Theory]
    [MemberData(nameof(SheetNames))]
    public void Intermediate_EveryTableColumnLinksItsRow_DecoyColumnIgnored(string sheetName)
    {
        var sheet = Sheet(sheetName);
        var decoyColumn = sheet.Columns.Max() + 1;
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, IntermediateValue)
            .Link(sheetName, IntermediateValue, decoyColumn, Dt(999))
            .DefaultTalk(Dt(999), En, "decoy");
        for (var i = 0; i < sheet.Columns.Count; i++)
        {
            sheets.Link(sheetName, IntermediateValue, sheet.Columns[i], Dt((uint)(100 + i)))
                .DefaultTalk(Dt((uint)(100 + i)), En, $"t{i}");
        }

        var result = Lookup(sheets);

        var expectedKeys = Enumerable.Range(0, sheet.Columns.Count).Select(i => $"DefaultTalk/{589824 + 100 + i}/0").ToArray();
        Assert.Equal(expectedKeys, Keys(result));
        Assert.All(result.Lines, l => Assert.Equal(IntermediateValue, l.SourceRef));
        Assert.Empty(result.UnresolvedRefs);
    }

    [Theory]
    [MemberData(nameof(SheetNames))]
    public void Intermediate_DefaultTalkLink_MapsToFullValueRow(string sheetName)
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, IntermediateValue)
            .Link(sheetName, IntermediateValue, Sheet(sheetName).Columns[0], 0x0009000D)
            .DefaultTalk(0x0009000D, En, "thirteen")
            .DefaultTalk(13, En, "masked");

        var result = Lookup(sheets);

        Assert.Equal(["DefaultTalk/589837/0"], Keys(result));
        Assert.Equal(["thirteen"], Texts(result));
        Assert.Equal([IntermediateValue], Sources(result));
    }

    [Theory]
    [MemberData(nameof(SheetNames))]
    public void Intermediate_OnlyPlainAndForeignPrefixedLinks_AreUnresolvedWithDiagnostics(string sheetName)
    {
        var sheet = Sheet(sheetName);
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, IntermediateValue)
            .Link(sheetName, IntermediateValue, sheet.Columns[0], 0x0000000C)
            .DefaultTalk(12, En, "plain row must not appear")
            .DefaultTalk(1, En, "masked row must not appear");
        if (sheet.Columns.Count > 1)
            sheets.Link(sheetName, IntermediateValue, sheet.Columns[1], 0x00050001);
        else
            sheets.Link(sheetName, IntermediateValue, sheet.Columns[0], 0x00050001, subrow: 1);

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Equal([IntermediateValue], result.UnresolvedRefs);
        Assert.Equal(
            [$"link: {sheetName} 0x00230009 0x0000000C", $"link: {sheetName} 0x00230009 0x00050001"],
            result.Diagnostics);
    }

    [Theory]
    [MemberData(nameof(SheetNames))]
    public void Intermediate_SwitchTalkLink_ResolvesOneHopThroughSwitchTalkVariation(string sheetName)
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, IntermediateValue)
            .Link(sheetName, IntermediateValue, Sheet(sheetName).Columns[0], SwitchTalkValue)
            .Link("SwitchTalkVariation", SwitchTalkValue, 3, Dt(30), subrow: 0)
            .Link("SwitchTalkVariation", SwitchTalkValue, 3, 0x00050002, subrow: 1)
            .Link("SwitchTalkVariation", SwitchTalkValue, 3, Dt(31), subrow: 2)
            .Link("SwitchTalkVariation", SwitchTalkValue, 3, 0x001F0002, subrow: 3)
            .Link("SwitchTalkVariation", 0x001F0002, 3, Dt(32))
            .DefaultTalk(Dt(30), En, "a")
            .DefaultTalk(Dt(31), En, "b")
            .DefaultTalk(Dt(32), En, "second hop must not appear");

        var result = Lookup(sheets);

        Assert.Equal(["DefaultTalk/589854/0", "DefaultTalk/589855/0"], Keys(result));
        Assert.Equal(["a", "b"], Texts(result));
        Assert.Equal([IntermediateValue, IntermediateValue], Sources(result));
        Assert.Empty(result.UnresolvedRefs);
        Assert.Equal(
            ["link: SwitchTalkVariation 0x001F0001 0x00050002", "link: SwitchTalkVariation 0x001F0001 0x001F0002"],
            result.Diagnostics);
    }

    [Fact]
    public void Intermediate_SwitchTalkLinkWithoutSwitchTalkRow_IsResolvedWithZeroLines()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, IntermediateValue)
            .Link("GilShop", IntermediateValue, 3, SwitchTalkValue);

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Empty(result.UnresolvedRefs);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Intermediate_SwitchTalkVariation_ReadsEverySubrow()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, IntermediateValue)
            .Link("SwitchTalkVariation", IntermediateValue, 3, Dt(20), subrow: 0)
            .Link("SwitchTalkVariation", IntermediateValue, 3, Dt(21), subrow: 1)
            .DefaultTalk(Dt(20), En, "first")
            .DefaultTalk(Dt(21), En, "second");

        var result = Lookup(sheets);

        Assert.Equal(["DefaultTalk/589844/0", "DefaultTalk/589845/0"], Keys(result));
        Assert.Equal([IntermediateValue, IntermediateValue], Sources(result));
    }

    [Fact]
    public void Intermediate_LinksAllIgnoredOrMissing_IsResolvedWithZeroLines()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, IntermediateValue)
            .Link("GilShop", IntermediateValue, 3, 0x00050001)
            .Link("GilShop", IntermediateValue, 4, Dt(77));

        var result = Lookup(sheets);

        Assert.True(result.NpcFound);
        Assert.Empty(result.Lines);
        Assert.Empty(result.UnresolvedRefs);
        Assert.Equal(["link: GilShop 0x00230009 0x00050001"], result.Diagnostics);
    }

    [Fact]
    public void Intermediate_RowWithoutValues_IsUnresolved()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, IntermediateValue)
            .IntermediateRowWithoutValues("Warp", IntermediateValue);

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Equal([IntermediateValue], result.UnresolvedRefs);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Intermediate_EmptyRowNextToALinkingSheet_IsResolved()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, IntermediateValue)
            .IntermediateRowWithoutValues("Warp", IntermediateValue)
            .Link("GilShop", IntermediateValue, 3, Dt(42))
            .DefaultTalk(Dt(42), En, "shop");

        var result = Lookup(sheets);

        Assert.Equal(["shop"], Texts(result));
        Assert.Empty(result.UnresolvedRefs);
    }

    [Fact]
    public void Intermediate_OneExistingOneMissingRow_YieldsExistingRowOnly()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, IntermediateValue)
            .Link("GilShop", IntermediateValue, 3, Dt(40))
            .Link("GilShop", IntermediateValue, 4, Dt(41))
            .DefaultTalk(Dt(40), En, "e1", "e2");

        var result = Lookup(sheets);

        Assert.Equal(["DefaultTalk/589864/0", "DefaultTalk/589864/1"], Keys(result));
        Assert.Equal(["e1", "e2"], Texts(result));
        Assert.Empty(result.UnresolvedRefs);
    }

    [Fact]
    public void Intermediate_ValueInGilShopAndWarp_YieldsBothGilShopFirst()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, IntermediateValue)
            .Link("Warp", IntermediateValue, 2, Dt(49))
            .Link("GilShop", IntermediateValue, 3, Dt(50))
            .DefaultTalk(Dt(49), En, "warp")
            .DefaultTalk(Dt(50), En, "shop");

        var result = Lookup(sheets);

        Assert.Equal(["DefaultTalk/589874/0", "DefaultTalk/589873/0"], Keys(result));
        Assert.Equal(["shop", "warp"], Texts(result));
    }

    [Fact]
    public void SameDefaultTalkDirectAndViaGilShop_EachKeyOnceFirstSourceWins()
    {
        var directFirst = Lookup(SharedDefaultTalk(DefaultTalkValue, IntermediateValue));
        var linkFirst = Lookup(SharedDefaultTalk(IntermediateValue, DefaultTalkValue));

        Assert.Equal(["DefaultTalk/590214/0", "DefaultTalk/590214/1"], Keys(directFirst));
        Assert.Equal([DefaultTalkValue, DefaultTalkValue], Sources(directFirst));
        Assert.Equal(["DefaultTalk/590214/0", "DefaultTalk/590214/1"], Keys(linkFirst));
        Assert.Equal([IntermediateValue, IntermediateValue], Sources(linkFirst));
        Assert.Empty(directFirst.UnresolvedRefs);
        Assert.Empty(linkFirst.UnresolvedRefs);
    }

    private static FakeDialogueSheets SharedDefaultTalk(params uint[] refs) =>
        new FakeDialogueSheets()
            .Npc(Npc, refs)
            .Link("GilShop", IntermediateValue, 3, DefaultTalkValue)
            .DefaultTalk(DefaultTalkValue, En, "a", "b");

    [Fact]
    public void DuplicateUnknownValue_IsUnresolvedOnce()
    {
        var sheets = new FakeDialogueSheets().Npc(Npc, UnknownValue, 0x00070007, UnknownValue);

        var result = Lookup(sheets);

        Assert.Equal([UnknownValue, 0x00070007u], result.UnresolvedRefs);
    }

    [Fact]
    public void UnknownValue_NoSheetHasIt_IsUnresolved()
    {
        var sheets = new FakeDialogueSheets().Npc(Npc, UnknownValue);

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Equal([UnknownValue], result.UnresolvedRefs);
    }

    [Fact]
    public void Lines_FollowEnpcDataOrder()
    {
        FakeDialogueSheets Sheets(params uint[] refs) => new FakeDialogueSheets()
            .Npc(Npc, refs)
            .Quest(QuestValue, "Q")
            .Script(QuestSheet, En, (1, "q"))
            .DefaultTalk(DefaultTalkValue, En, "d");

        var questFirst = Lookup(Sheets(QuestValue, DefaultTalkValue));
        var defaultTalkFirst = Lookup(Sheets(DefaultTalkValue, QuestValue));

        Assert.Equal(["quest/003/Q/1", "DefaultTalk/590214/0"], Keys(questFirst));
        Assert.Equal(["DefaultTalk/590214/0", "quest/003/Q/1"], Keys(defaultTalkFirst));
    }

    [Fact]
    public void GuildleveAssignment_YieldsTalkOfLinkedRow_WithoutZeroPlaceholders()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, GuildleveValue)
            .GuildleveAssignment(GuildleveValue, 7)
            .GuildleveAssignmentTalk(7, En, "greet", "", "0", "bye", "00", " 0")
            .GuildleveAssignmentTalk(GuildleveValue, En, "row id is the ENpcData value: wrong");

        var result = Lookup(sheets);

        Assert.Equal(
            ["GuildleveAssignmentTalk/7/0", "GuildleveAssignmentTalk/7/3", "GuildleveAssignmentTalk/7/4", "GuildleveAssignmentTalk/7/5"],
            Keys(result));
        Assert.Equal(["greet", "bye", "00", " 0"], Texts(result));
        Assert.All(result.Lines, l => Assert.Equal(GuildleveValue, l.SourceRef));
        Assert.Empty(result.UnresolvedRefs);
    }

    [Fact]
    public void GuildleveAssignment_MissingAssignmentRow_IsUnresolved()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, GuildleveValue)
            .GuildleveAssignmentTalk(7, En, "greet");

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Equal([GuildleveValue], result.UnresolvedRefs);
    }

    [Fact]
    public void GuildleveAssignment_MissingTalkRow_IsUnresolved()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, GuildleveValue)
            .GuildleveAssignment(GuildleveValue, 7);

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Equal([GuildleveValue], result.UnresolvedRefs);
    }

    [Fact]
    public void GuildleveAssignment_OnlyEmptyAndPlaceholderTexts_IsResolvedWithZeroLines()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, GuildleveValue)
            .GuildleveAssignment(GuildleveValue, 7)
            .GuildleveAssignmentTalk(7, En, "", "0");

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Empty(result.UnresolvedRefs);
    }

    [Fact]
    public void GuildleveAssignment_LanguageWithoutData_IsUnresolved_KeysSameAcrossLanguages()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, GuildleveValue)
            .GuildleveAssignment(GuildleveValue, 7)
            .GuildleveAssignmentTalk(7, En, "hello", "0")
            .GuildleveAssignmentTalk(7, Language.German, "hallo", "0")
            .LanguageWithoutData(Language.Korean);

        var korean = Lookup(sheets, Language.Korean);

        Assert.Empty(korean.Lines);
        Assert.Equal([GuildleveValue], korean.UnresolvedRefs);
        Assert.Equal(["sheet: GuildleveAssignmentTalk no rows for Korean"], korean.Diagnostics);
        Assert.Equal(Keys(Lookup(sheets)), Keys(Lookup(sheets, Language.German)));
        Assert.Equal(["hallo"], Texts(Lookup(sheets, Language.German)));
    }

    [Fact]
    public void Quest_MissingScriptSheet_IsUnresolved()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, QuestValue)
            .Quest(QuestValue, "Q");

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Equal([QuestValue], result.UnresolvedRefs);
    }

    [Fact]
    public void Quest_MissingQuestId_IsUnresolved()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, QuestValue)
            .Script(QuestSheet, En, (1, "a"));

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Equal([QuestValue], result.UnresolvedRefs);
    }

    [Fact]
    public void Quest_SheetWithOnlyEmptyRows_IsResolvedWithZeroLines()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, QuestValue)
            .Quest(QuestValue, "Q")
            .Script(QuestSheet, En, (1, ""), (2, ""));

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Empty(result.UnresolvedRefs);
    }

    [Fact]
    public void MissingNpc_NotFoundAndEmptyButDiagnosticsKept()
    {
        var sheets = new FakeDialogueSheets()
            .InjectDiagnostic("sheet: ENpcBase SheetNotFoundException");

        var result = Lookup(sheets);

        Assert.False(result.NpcFound);
        Assert.Empty(result.Lines);
        Assert.Empty(result.UnresolvedRefs);
        Assert.Equal(["sheet: ENpcBase SheetNotFoundException"], result.Diagnostics);
    }

    [Fact]
    public void NpcWithoutValues_FoundAndEmpty()
    {
        var result = Lookup(new FakeDialogueSheets().Npc(Npc));

        Assert.True(result.NpcFound);
        Assert.Empty(result.Lines);
        Assert.Empty(result.UnresolvedRefs);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Language_SelectsTextsOfRequestedLanguage_KeysUnchanged()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, QuestValue, DefaultTalkValue)
            .Quest(QuestValue, "Q")
            .Script(QuestSheet, En, (1, "quest en"))
            .Script(QuestSheet, Language.German, (1, "quest de"))
            .DefaultTalk(DefaultTalkValue, En, "hello")
            .DefaultTalk(DefaultTalkValue, Language.German, "hallo");

        var english = Lookup(sheets, En);
        var german = Lookup(sheets, Language.German);

        Assert.Equal(["quest en", "hello"], Texts(english));
        Assert.Equal(["quest de", "hallo"], Texts(german));
        Assert.Equal(Keys(english), Keys(german));
    }

    [Fact]
    public void Language_WithoutData_LeavesValuesUnresolved()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, QuestValue, DefaultTalkValue)
            .Quest(QuestValue, "Q")
            .Script(QuestSheet, En, (1, "quest en"))
            .DefaultTalk(DefaultTalkValue, En, "hello");

        var result = Lookup(sheets, Language.French);

        Assert.Empty(result.Lines);
        Assert.Equal([QuestValue, DefaultTalkValue], result.UnresolvedRefs);
    }

    [Fact]
    public void Language_WithoutData_LeavesIntermediateValueUnresolvedLikeDirectValues()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, DefaultTalkValue, IntermediateValue)
            .Link("GilShop", IntermediateValue, 3, Dt(60))
            .DefaultTalk(DefaultTalkValue, En, "direct")
            .DefaultTalk(Dt(60), En, "linked")
            .LanguageWithoutData(Language.Korean);

        var result = Lookup(sheets, Language.Korean);

        Assert.Empty(result.Lines);
        Assert.Equal([DefaultTalkValue, IntermediateValue], result.UnresolvedRefs);
        Assert.Equal(["sheet: DefaultTalk no rows for Korean"], result.Diagnostics);
    }

    [Fact]
    public void Intermediate_MissingLinkedRowWithLanguageData_StaysResolved()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, IntermediateValue)
            .Link("GilShop", IntermediateValue, 3, Dt(61))
            .InjectDiagnostic("sheet: Quest MismatchedColumnHashException");

        var result = Lookup(sheets);

        Assert.Empty(result.Lines);
        Assert.Empty(result.UnresolvedRefs);
    }

    [Fact]
    public void Diagnostics_FromSheetsAndLinks_AreDistinctInOrder()
    {
        var sheets = new FakeDialogueSheets()
            .Npc(Npc, DefaultTalkValue, IntermediateValue)
            .DefaultTalk(DefaultTalkValue, En, "x")
            .Link("GilShop", IntermediateValue, 3, 0x00050001)
            .InjectDiagnostic("sheet: Quest MismatchedColumnHashException")
            .InjectDiagnostic("column: Warp 9 out of range");

        var result = Lookup(sheets);

        Assert.Equal(
            [
                "sheet: Quest MismatchedColumnHashException",
                "column: Warp 9 out of range",
                "link: GilShop 0x00230009 0x00050001",
            ],
            result.Diagnostics);
    }
}
