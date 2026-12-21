using EchoData.Dialogue;
using Lumina.Data;

namespace EchoData.Tests.Dialogue.Cutscene;

public class CutsceneSpeakerAndPageTests
{
    private const string QuestSheet = "quest/005/ManWil005_00550";
    private const string OtherQuestSheet = "quest/048/KinGba401_04836";

    private static readonly PlayerName Wol = PlayerName.FromFull("Wol Tester");

    private static ICutsceneTextLookup Build(FakeCutsceneSheets sheets, Language language = Language.German) =>
        new CutsceneTextLookup(CutsceneTextIndexBuilder.Build(sheets, language, default), language);

    private static ICutsceneTextLookup BuildTexts(params string[] texts) =>
        Build(new FakeCutsceneSheets().Sheet(QuestSheet,
            texts.Select((text, i) => ((uint)i, "TEXT_X_1_NPC", text)).ToArray()));

    [Fact]
    public void PrefixedRow_IsIndexedWithoutPrefixAndKeepsBothSpeakers()
    {
        var lookup = Build(new FakeCutsceneSheets()
            .Sheet(QuestSheet, (62, "TEXT_MANWIL005_00550_000030_THANCRED", "(-???-)Ah ... Lilira.")));

        Assert.Equal([$"{QuestSheet}/62"], lookup.FindRowKeysNormalized("Ah ... Lilira."));
        Assert.Empty(lookup.FindRowKeysNormalized("(-???-)Ah ... Lilira."));
        Assert.Equal(["???"], lookup.DisplayedSpeakers($"{QuestSheet}/62"));
        Assert.Equal("THANCRED", lookup.KeySpeaker($"{QuestSheet}/62"));
        Assert.Equal(new Dictionary<string, int> { ["prefixed"] = 1 }, lookup.Counts);
    }

    [Fact]
    public void GenderedPrefix_ListsDistinctSpeakersFemaleFirst()
    {
        var lookup = Build(new FakeCutsceneSheets().Sheet(QuestSheet,
            (1, "TEXT_X_1_NPC", "(-<if(gnum4,Heldin,Held)>-)Hi"),
            (2, "TEXT_X_1_NPC", "(-<if(gnum4,Heldin,)>-)Ho"),
            (3, "TEXT_X_1_NPC", "(-<if(gnum4,,Held)>-)He"),
            (4, "TEXT_X_1_NPC", "(-<string(gstr1)>-)Hu"),
            (5, "TEXT_X_1_NPC", "Without prefix.")));

        Assert.Equal(["Heldin", "Held"], lookup.DisplayedSpeakers($"{QuestSheet}/1"));
        Assert.Equal(["Heldin"], lookup.DisplayedSpeakers($"{QuestSheet}/2"));
        Assert.Equal(["Held"], lookup.DisplayedSpeakers($"{QuestSheet}/3"));
        Assert.Equal(["<pc>"], lookup.DisplayedSpeakers($"{QuestSheet}/4"));
        Assert.Empty(lookup.DisplayedSpeakers($"{QuestSheet}/5"));
        Assert.Equal(4, lookup.Counts["prefixed"]);
    }

    [Fact]
    public void PrefixVariants_AreCountedAndIndexedAsSpecified()
    {
        var lookup = Build(new FakeCutsceneSheets().Sheet(QuestSheet,
            (1, "TEXT_X_1_NPC", "(--)Hi"),
            (2, "TEXT_X_1_NPC", "(-A-)"),
            (3, "TEXT_X_1_NPC", "(-Alles gut"),
            (4, "TEXT_X_1_NPC", "(-A <switch(gnum71,a,b)>-)Ho"),
            (5, "TEXT_X_1_NPC", "(-A-)Hu <switch(gnum71,a,b)>")));

        Assert.Equal([$"{QuestSheet}/1"], lookup.FindRowKeysNormalized("Hi"));
        Assert.Empty(lookup.DisplayedSpeakers($"{QuestSheet}/1"));
        Assert.Empty(lookup.DisplayedSpeakers($"{QuestSheet}/2"));
        Assert.Equal([$"{QuestSheet}/3"], lookup.FindRowKeysNormalized("(-Alles gut"));
        Assert.Equal([$"{QuestSheet}/4"], lookup.FindRowKeysNormalized("Ho"));
        Assert.Empty(lookup.DisplayedSpeakers($"{QuestSheet}/4"));
        Assert.Equal(
            new Dictionary<string, int> { ["empty"] = 1, ["prefix-unclosed"] = 1, ["prefix-unsupported"] = 1, ["Switch"] = 1 },
            lookup.Counts);
        Assert.Equal(3, lookup.EntryCount);
    }

    [Fact]
    public void KeySpeaker_IsStoredForIndexedRowsOnly()
    {
        var lookup = Build(new FakeCutsceneSheets().Sheet(QuestSheet,
            (0, "TEXT_MANWIL005_00550_SEQ_00", "Journal."),
            (60, "TEXT_MANWIL005_00550_LILILA_000_010", "(-Lilira-)Sasagan ..."),
            (61, "TEXT_MANWIL005_00550_LILILA_000_011", ""),
            (64, "TEXT_MANWIL005_00550_000040_SYSTEM", "No speaker in key.")));

        Assert.Null(lookup.KeySpeaker($"{QuestSheet}/0"));
        Assert.Equal("LILILA", lookup.KeySpeaker($"{QuestSheet}/60"));
        Assert.Equal(["Lilira"], lookup.DisplayedSpeakers($"{QuestSheet}/60"));
        Assert.Null(lookup.KeySpeaker($"{QuestSheet}/61"));
        Assert.Null(lookup.KeySpeaker($"{QuestSheet}/64"));
    }

    [Fact]
    public void UnknownRowKey_HasNoSpeakers()
    {
        var lookup = BuildTexts("(-A-)Hi");

        Assert.Empty(lookup.DisplayedSpeakers("quest/000/Unknown_00000/1"));
        Assert.Null(lookup.KeySpeaker("quest/000/Unknown_00000/1"));
    }

    [Fact]
    public void Payload_SharesRowKeyAndSpeakerInstances()
    {
        var payload = CutsceneTextIndexBuilder.Build(new FakeCutsceneSheets().Sheet(QuestSheet,
            (1, "TEXT_X_1_THANCRED", "(-???-)Erste."),
            (2, "TEXT_X_1_THANCRED", "(-???-)Zweite.")), Language.German, default);

        var key = payload.Item1["Erste."][0];
        Assert.Same(key, payload.Item2.Keys.First(k => k == $"{QuestSheet}/1"));
        Assert.Same(key, payload.Item3.Keys.First(k => k == $"{QuestSheet}/1"));
        Assert.Same(payload.Item2[$"{QuestSheet}/1"][0], payload.Item2[$"{QuestSheet}/2"][0]);
        Assert.Same(payload.Item3[$"{QuestSheet}/1"], payload.Item3[$"{QuestSheet}/2"]);
    }

    [Fact]
    public void Lookup_DoesNotHandOutTheSpeakerArrays()
    {
        var lookup = BuildTexts("(-A-)Hi");

        var speakers = lookup.DisplayedSpeakers($"{QuestSheet}/0");

        Assert.Throws<NotSupportedException>(() => ((IList<string>)speakers)[0] = "changed");
        Assert.Equal(["A"], lookup.DisplayedSpeakers($"{QuestSheet}/0"));
    }

    [Theory]
    [InlineData("Hello world")]
    [InlineData("Hello")]
    [InlineData("world")]
    public void Page_MatchesWholeTextOrAtSpaceBoundaries(string page)
    {
        var lookup = BuildTexts("Hello world");

        Assert.Equal([$"{QuestSheet}/0"], lookup.FindRowKeysForPageNormalized(page));
    }

    [Theory]
    [InlineData("orld")]
    [InlineData("Hell")]
    [InlineData("lo wo")]
    [InlineData("Hello world!")]
    [InlineData("")]
    [InlineData("   ")]
    public void Page_PartOfAWordOrEmpty_FindsNothing(string page)
    {
        var lookup = BuildTexts("Hello world");

        Assert.Empty(lookup.FindRowKeysForPageNormalized(page));
    }

    [Fact]
    public void Page_FirstMiddleAndLastPageOfALongRow()
    {
        var lookup = BuildTexts("Eins zwei drei. Vier fuenf sechs. Sieben acht.");

        Assert.Equal([$"{QuestSheet}/0"], lookup.FindRowKeysForPageNormalized("Eins zwei drei."));
        Assert.Equal([$"{QuestSheet}/0"], lookup.FindRowKeysForPageNormalized("Vier fuenf sechs."));
        Assert.Equal([$"{QuestSheet}/0"], lookup.FindRowKeysForPageNormalized("Sieben acht."));
    }

    [Fact]
    public void Page_LaterHitAtABoundaryCounts()
    {
        var lookup = BuildTexts("Xja ja. ja ja.");

        Assert.Equal([$"{QuestSheet}/0"], lookup.FindRowKeysForPageNormalized("ja ja."));
    }

    [Fact]
    public void ShortPage_FindsEveryRowThatContainsIt()
    {
        var lookup = BuildTexts("Ja. Gut.", "Nein. Ja.", "Jawohl.");

        Assert.Equal([$"{QuestSheet}/0", $"{QuestSheet}/1"], lookup.FindRowKeysForPageNormalized("Ja."));
    }

    [Fact]
    public void Page_KeysInSheetThenRowIdOrderWithoutDuplicates()
    {
        var lookup = Build(new FakeCutsceneSheets()
            .Sheet(OtherQuestSheet, (1, "TEXT_X_1_NPC", "Seite eins. Ende."))
            .Sheet(QuestSheet,
                (10, "TEXT_X_1_NPC", "Seite eins. Mitte."),
                (2, "TEXT_X_1_NPC", "Seite eins. <if(gnum4,Sie,Er)>.")));

        Assert.Equal(
            [$"{QuestSheet}/2", $"{QuestSheet}/10", $"{OtherQuestSheet}/1"],
            lookup.FindRowKeysForPageNormalized("Seite eins."));
    }

    [Fact]
    public void FindRowKeys_StaysExact()
    {
        var lookup = BuildTexts("Hello world");

        Assert.Empty(lookup.FindRowKeys("world", Wol));
        Assert.Equal([$"{QuestSheet}/0"], lookup.FindRowKeys("Hello world", Wol));
    }

    [Fact]
    public void Japanese_MatchesAtAnyPosition()
    {
        var sheets = new FakeCutsceneSheets().Sheet(QuestSheet, (0, "TEXT_X_1_NPC", "\u3042\u3044\u3046\u3048\u304a"));

        Assert.Equal([$"{QuestSheet}/0"], Build(sheets, Language.Japanese).FindRowKeysForPageNormalized("\u3046\u3048"));
        Assert.Empty(Build(sheets, Language.German).FindRowKeysForPageNormalized("\u3046\u3048"));
    }

    [Fact]
    public void FullNameSplitOverPages_FindsTheRowWithBothPages()
    {
        var lookup = BuildTexts("Sei gegruesst, <string(gstr1)> aus Gridania. Schoen, dich zu sehen.");

        Assert.Equal([$"{QuestSheet}/0"], lookup.FindRowKeysForPage("Sei gegruesst, Wol", Wol));
        Assert.Equal([$"{QuestSheet}/0"], lookup.FindRowKeysForPage("Tester aus Gridania. Schoen, dich zu sehen.", Wol));
    }

    [Fact]
    public void FullNameSplitBeforePunctuation_FindsTheRowWithBothPages()
    {
        var lookup = BuildTexts("Sei gegruesst, <string(gstr1)>. Schoen, dich zu sehen.");

        Assert.Equal([$"{QuestSheet}/0"], lookup.FindRowKeysForPage("Sei gegruesst, Wol", Wol));
        Assert.Equal([$"{QuestSheet}/0"], lookup.FindRowKeysForPage("Tester. Schoen, dich zu sehen.", Wol));
    }

    [Fact]
    public void CapturedPageSplit_FindsTheRowWithEachPage()
    {
        var lookup = BuildTexts(
            "Ich verstehe mich ein bisschen aufs Kochen. Hast du schon mal von meinem Crumpet, eine Art Butterpfannkuchen, gehört? Der ist bis über die Grenzen der Stadt hinaus bekannt. Es würde mich doch sehr wundern, wenn er dir nicht auch schmecken würde. Die anderen Speisen sind natürlich auch nicht zu verachten ...");

        Assert.Equal([$"{QuestSheet}/0"], lookup.FindRowKeysForPage(
            "Ich verstehe mich ein bisschen aufs Kochen. Hast du schon mal von meinem \r\nCrumpet, eine Art Butterpfannkuchen, gehört? Der ist bis über die Grenzen \r\nder Stadt hinaus bekannt. Es würde mich doch sehr wundern, wenn er dir \r\nnicht auch schmecken würde. Die anderen Speisen sind natürlich auch nicht \r\n",
            Wol));
        Assert.Equal([$"{QuestSheet}/0"], lookup.FindRowKeysForPage("zu verachten ...", Wol));
    }
}
