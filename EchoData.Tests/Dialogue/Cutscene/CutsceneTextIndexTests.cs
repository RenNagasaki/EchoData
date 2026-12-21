using EchoData.Dialogue;
using Lumina.Data;

namespace EchoData.Tests.Dialogue.Cutscene;

public class CutsceneTextIndexTests
{
    private const string VoiceSheet = "cut_scene/054/VoiceMan_05400";
    private const string QuestSheet = "quest/048/KinGba401_04836";

    private static readonly PlayerName Wol = PlayerName.FromFull("Wol Tester");

    private static ICutsceneTextLookup Build(FakeCutsceneSheets sheets, CancellationToken ct = default) =>
        new CutsceneTextLookup(CutsceneTextIndexBuilder.Build(sheets, Language.English, ct), Language.English);

    [Fact]
    public void JournalAndChoiceRows_AreLeftOutWithTheirReasons()
    {
        var lookup = Build(new FakeCutsceneSheets()
            .Sheet(QuestSheet,
                (0, "TEXT_X_00001_SEQ_00", "Journal line."),
                (1, "TEXT_X_00001_Q1_000_000", "Choice question."),
                (2, "TEXT_X_00001_TODO_00", "Todo line."))
            .Sheet(VoiceSheet,
                (93, "TEXT_VOICEMAN_06200_A3_000_001_NONE_VOICE", "Strictly speaking, I'm <string(gstr1)>."),
                (430, "TEXT_VOICEMAN_05400_000430_YSHTOLA", "Speaker line."),
                (431, "TEXT_X_1", "Three token line.")));

        Assert.Empty(lookup.FindRowKeysNormalized("Journal line."));
        Assert.Empty(lookup.FindRowKeysNormalized("Choice question."));
        Assert.Empty(lookup.FindRowKeysNormalized("Todo line."));
        Assert.Empty(lookup.FindRowKeysNormalized("Strictly speaking, I'm <pc>."));
        Assert.Equal([$"{VoiceSheet}/430"], lookup.FindRowKeysNormalized("Speaker line."));
        Assert.Equal([$"{VoiceSheet}/431"], lookup.FindRowKeysNormalized("Three token line."));
        Assert.Equal(new Dictionary<string, int> { ["journal"] = 2, ["choice"] = 2 }, lookup.Counts);
        Assert.Equal(2, lookup.EntryCount);
    }

    [Theory]
    [InlineData("TEXT_X_1_SEQ", "journal")]
    [InlineData("TEXT_X_1_SYSTEM_00", null)]
    [InlineData("TEXT_X_1_POP_00", "journal")]
    [InlineData("TEXT_X_1_seq_00", null)]
    [InlineData("TEXT_X_1_A12_00", "choice")]
    [InlineData("TEXT_X_1_Q_00", null)]
    [InlineData("TEXT_X_1_A1B_00", null)]
    [InlineData("TEXT_X_1_ALPHINAUD", null)]
    [InlineData("TEXT_X_1", null)]
    [InlineData("", null)]
    public void FilterReason_ByFourthKeyToken(string key, string? reason)
    {
        Assert.Equal(reason, CutsceneTextIndexBuilder.FilterReason(key));
    }

    [Fact]
    public void GenderedRow_IsFoundUnderBothFormsWithOneKey()
    {
        var lookup = Build(new FakeCutsceneSheets()
            .Sheet(VoiceSheet, (47, "TEXT_VOICEMAN_05400_000470_GRAHA", "mit <if(gnum4,deiner Heldin,deinem Helden)>.")));

        Assert.Equal([$"{VoiceSheet}/47"], lookup.FindRowKeysNormalized("mit deiner Heldin."));
        Assert.Equal([$"{VoiceSheet}/47"], lookup.FindRowKeysNormalized("mit deinem Helden."));
        Assert.Equal(2, lookup.EntryCount);
    }

    [Fact]
    public void RowWithOneEmptyGenderForm_IsFoundUnderTheOtherOnly()
    {
        var lookup = Build(new FakeCutsceneSheets()
            .Sheet(VoiceSheet, (5, "TEXT_X_1_NPC", "<if(gnum4,,Hallo)>")));

        Assert.Equal([$"{VoiceSheet}/5"], lookup.FindRowKeysNormalized("Hallo"));
        Assert.Empty(lookup.FindRowKeysNormalized(""));
        Assert.Equal(1, lookup.EntryCount);
    }

    [Fact]
    public void RowEmptyInBothForms_IsCountedAsEmpty()
    {
        var lookup = Build(new FakeCutsceneSheets()
            .Sheet(VoiceSheet, (5, "TEXT_X_1_NPC", ""), (6, "TEXT_X_1_NPC", " <if(gnum4,,)> ")));

        Assert.Equal(new Dictionary<string, int> { ["empty"] = 2 }, lookup.Counts);
        Assert.Equal(0, lookup.EntryCount);
    }

    [Fact]
    public void SharedText_ListsKeysInOrdinalSheetThenRowIdOrder()
    {
        var lookup = Build(new FakeCutsceneSheets()
            .Sheet(QuestSheet, (60, "TEXT_X_1_NPC", "Same."))
            .Sheet(VoiceSheet, (10, "TEXT_X_1_NPC", "Same."), (2, "TEXT_X_1_NPC", "Same."))
            .Sheet("custom/000/Other_00000", (1, "TEXT_X_1_NPC", "Same.")));

        Assert.Equal([$"{VoiceSheet}/2", $"{VoiceSheet}/10", $"{QuestSheet}/60"], lookup.FindRowKeysNormalized("Same."));
    }

    [Fact]
    public void OnlyCutsceneAndQuestSheetsAreRead_IgnoringCase()
    {
        var sheets = new FakeCutsceneSheets()
            .Sheet("custom/000/Other_00000", (1, "TEXT_X_1_NPC", "Custom."))
            .Sheet("Quest/000/Upper_00000", (1, "TEXT_X_1_NPC", "Upper."))
            .Sheet("DefaultTalk", (1, "TEXT_X_1_NPC", "Default."))
            .Sheet("questionable", (1, "TEXT_X_1_NPC", "No folder."));

        var lookup = Build(sheets);

        Assert.Equal(["Quest/000/Upper_00000"], sheets.ReadSheets);
        Assert.Equal(["Quest/000/Upper_00000/1"], lookup.FindRowKeysNormalized("Upper."));
    }

    [Fact]
    public void UnsupportedRow_IsCountedAndAbsent()
    {
        var lookup = Build(new FakeCutsceneSheets()
            .Sheet(VoiceSheet, (1, "TEXT_X_1_NPC", "a<switch(gnum71,b,c)>"), (2, "TEXT_X_1_NPC", "Kept.")));

        Assert.Equal(new Dictionary<string, int> { ["Switch"] = 1 }, lookup.Counts);
        Assert.Equal(1, lookup.EntryCount);
        Assert.Equal([$"{VoiceSheet}/2"], lookup.FindRowKeysNormalized("Kept."));
    }

    [Fact]
    public void PlaceholderNextToLetter_IsCountedAndStillIndexed()
    {
        var lookup = Build(new FakeCutsceneSheets()
            .Sheet(VoiceSheet,
                (1, "TEXT_X_1_NPC", "Hi <string(gstr1)>s book"),
                (2, "TEXT_X_1_NPC", "Hi <string(gstr1)>, book")));

        Assert.Equal(new Dictionary<string, int> { ["pc-adjacent"] = 1 }, lookup.Counts);
        Assert.Equal([$"{VoiceSheet}/1"], lookup.FindRowKeysNormalized("Hi <pc>s book"));
        Assert.Equal([$"{VoiceSheet}/2"], lookup.FindRowKeysNormalized("Hi <pc>, book"));
    }

    [Fact]
    public void UnreadableSheetAndRow_AreReportedWhileOthersIndex()
    {
        var sheets = new FakeCutsceneSheets()
            .UnreadableSheet("cut_scene/000/Broken")
            .Sheet(VoiceSheet, (1, "TEXT_X_1_NPC", "Kept."))
            .UnreadableRow(VoiceSheet, 2);

        var lookup = Build(sheets);

        Assert.Equal(["sheet: cut_scene/000/Broken SheetNotFoundException"], lookup.Diagnostics);
        Assert.Equal(new Dictionary<string, int> { ["unreadable"] = 1 }, lookup.Counts);
        Assert.Equal([$"{VoiceSheet}/1"], lookup.FindRowKeysNormalized("Kept."));
    }

    [Fact]
    public void CancellationBeforeTheSecondSheet_Throws()
    {
        using var cts = new CancellationTokenSource();
        var sheets = new FakeCutsceneSheets()
            .Sheet(VoiceSheet, (1, "TEXT_X_1_NPC", "First."))
            .Sheet(QuestSheet, (1, "TEXT_X_1_NPC", "Second."));
        sheets.OnRows = _ => cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => Build(sheets, cts.Token));
        Assert.Equal([VoiceSheet], sheets.ReadSheets);
    }

    [Fact]
    public void FindRowKeys_NormalizesWithThePlayerName()
    {
        var lookup = Build(new FakeCutsceneSheets()
            .Sheet(QuestSheet, (110, "TEXT_X_1_NPC", "How about you, <split(<string(gstr1)>, ,1)>? Well met, <string(gstr1)>.")));

        Assert.Equal([$"{QuestSheet}/110"], lookup.FindRowKeys("How about you, Wol?\r\n Well met,  Wol Tester.", Wol));
        Assert.Empty(lookup.FindRowKeys("How about you, Wolf? Well met, Wol Tester.", Wol));
        Assert.Empty(lookup.FindRowKeys("", Wol));
    }

    [Fact]
    public void Lookup_DoesNotHandOutThePayloadArrays()
    {
        var payload = CutsceneTextIndexBuilder.Build(
            new FakeCutsceneSheets().Sheet(VoiceSheet, (1, "TEXT_X_1_NPC", "Kept.")), Language.English, default);
        var lookup = new CutsceneTextLookup(payload, Language.English);

        var keys = lookup.FindRowKeysNormalized("Kept.");

        Assert.Throws<NotSupportedException>(() => ((IList<string>)keys)[0] = "changed");
        Assert.Equal($"{VoiceSheet}/1", payload.Item1["Kept."][0]);
    }

    [Fact]
    public void Tag_ContainsFormatVersionAndLanguage()
    {
        Assert.Equal("EchoData.CutsceneText.v1.German", CutsceneTextShare.Tag(Language.German));
    }
}
