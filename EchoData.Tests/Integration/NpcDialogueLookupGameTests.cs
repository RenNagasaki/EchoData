using EchoData.Dialogue;
using Lumina.Data;

namespace EchoData.Tests.Integration;

[Collection(GameDataFixture.CollectionName)]
public class NpcDialogueLookupGameTests
{
    private const uint Lehrmeister = 1017072;
    private const uint Kekezani = 1001678;
    private const uint Eustace = 1001794;
    private const uint Momodi = 1001353;

    private readonly GameDataFixture _game;

    public NpcDialogueLookupGameTests(GameDataFixture game)
    {
        _game = game;
    }

    private NpcDialogue Lines(uint npc, Language language = Language.English) =>
        new NpcDialogueLookup(_game.Excel).GetLines(npc, language);

    [GameDataFact]
    public void Lehrmeister_AllLinesComeFromItsCustomTalkSheet()
    {
        var name = new LuminaDialogueSheets(_game.Excel).CustomTalkName(0x000B0147, new List<string>());
        var prefix = DialogueRowKeys.CustomTalkSheetName(0x000B0147, name!) + "/";

        var result = Lines(Lehrmeister);

        Assert.True(result.NpcFound);
        Assert.StartsWith("custom/003/", prefix);
        Assert.NotEmpty(result.Lines);
        Assert.All(result.Lines, line => Assert.StartsWith(prefix, line.RowKey));
        Assert.All(result.Lines, line => Assert.Equal(0x000B0147u, line.SourceRef));
        Assert.DoesNotContain(0x000B0147u, result.UnresolvedRefs);
    }

    [GameDataFact]
    public void Kekezani_HasDefaultTalkAndBothQuestSheets()
    {
        var keys = Lines(Kekezani).Lines.Select(l => l.RowKey).ToList();

        Assert.Contains("DefaultTalk/590214/0", keys);
        Assert.Contains(keys, k => k.StartsWith("quest/003/", StringComparison.Ordinal));
        Assert.Contains(keys, k => k.StartsWith("quest/002/", StringComparison.Ordinal));
    }

    [GameDataFact]
    public void Eustace_QuestResolves_AndHandler0006IsNeverDroppedSilently()
    {
        var result = Lines(Eustace);

        Assert.Contains(result.Lines, l => l.RowKey.StartsWith("quest/006/", StringComparison.Ordinal));
        Assert.True(result.UnresolvedRefs.Contains(0x00060006u) || result.Lines.Any(l => l.SourceRef == 0x00060006u));
    }

    [GameDataFact]
    public void Momodi_HasCustomTalkAndTripleTriadDefaultTalk()
    {
        var result = Lines(Momodi);

        Assert.Contains(result.Lines, l => l.RowKey.StartsWith("custom/001/", StringComparison.Ordinal));
        Assert.Contains(result.Lines, l => l.SourceRef == 0x00230009u && l.RowKey.StartsWith("DefaultTalk/", StringComparison.Ordinal));
    }

    // Row 54 is empty in English but holds the placeholder "\u7a7a\u30e9\u30d9\u30eb" in the other languages;
    // placeholders are filtered by the caller, so only that row may differ.
    [GameDataFact]
    public void Kekezani_RowKeysAreTheSameInEveryLanguage_ExceptTheEnglishEmptyRow()
    {
        const string englishEmptyRow = "quest/003/SubWil028_00389/54";
        var english = Keys(Language.English);

        Assert.DoesNotContain(englishEmptyRow, english);
        foreach (var language in new[] { Language.German, Language.French, Language.Japanese })
        {
            var other = Keys(language);
            Assert.Empty(english.Except(other));
            Assert.Equal([englishEmptyRow], other.Except(english));
        }

        IReadOnlyList<string> Keys(Language language) =>
            Lines(Kekezani, language).Lines.Select(l => l.RowKey).ToList();
    }

    [GameDataFact]
    public void MeasuredNpcs_ProduceNoSheetOrColumnDiagnostics()
    {
        foreach (var npc in new[] { Lehrmeister, Kekezani, Eustace, Momodi })
        {
            var diagnostics = Lines(npc).Diagnostics;
            Assert.DoesNotContain(diagnostics, d => d.StartsWith("sheet:", StringComparison.Ordinal) || d.StartsWith("column:", StringComparison.Ordinal));
        }
    }
}
