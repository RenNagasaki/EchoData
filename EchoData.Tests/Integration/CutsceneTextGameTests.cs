using System.Diagnostics;
using System.Runtime.CompilerServices;
using EchoData.Dialogue;
using Lumina.Data;
using Lumina.Excel;
using Xunit.Abstractions;

namespace EchoData.Tests.Integration;

[Collection(GameDataFixture.CollectionName)]
public class CutsceneTextGameTests
{
    private const string GrahaSheet = "cut_scene/054/VoiceMan_05400";
    private const string KinGbaSheet = "quest/048/KinGba401_04836";
    private const string ManWilSheet = "quest/005/ManWil005_00550";
    private const string MissPage = "Zzqx kein Treffer qxzz";

    private static readonly PlayerName Wol = PlayerName.FromFull("Wol Tester");

    private readonly GameDataFixture _game;
    private readonly ITestOutputHelper _output;

    public CutsceneTextGameTests(GameDataFixture game, ITestOutputHelper output)
    {
        _game = game;
        _output = output;
    }

    [GameDataFact]
    public void German_GenderedLinesResolveAndJournalRowIsAbsent()
    {
        var lookup = CutsceneTextShare.Build(_game.GameData, Language.German, CancellationToken.None);

        const string graha = "Keine falsche Bescheidenheit, G'raha Tia. Niemand steht zwischen dir und großen Abenteuern mit ";
        Assert.Contains($"{GrahaSheet}/47", lookup.FindRowKeys(graha + "deiner persönlichen Heldin.", Wol));
        Assert.Contains($"{GrahaSheet}/47", lookup.FindRowKeys(graha + "deinem persönlichen Helden.", Wol));

        const string before = "Da du von jenseits der See kommst, wird dein Wissen über diese Länder für sie von unschätzbarem Wert sein. "
            + "Und nicht nur das: Wenn dieser Übeltäter beschließt, von Stahlschwein Gebrauch zu machen, kann nur noch";
        const string after = " sich gegen einen solchen Feind behaupten... Ceetol Ja hätte nicht die geringste Chance.";
        Assert.Contains($"{KinGbaSheet}/60", lookup.FindRowKeys(before + "eine erfahrene Kriegerin" + after, Wol));
        Assert.Contains($"{KinGbaSheet}/60", lookup.FindRowKeys(before + "ein erfahrener Krieger" + after, Wol));

        Assert.DoesNotContain($"{KinGbaSheet}/0", lookup.FindRowKeys("Raholl Ja blickt äußerst erwartungsvoll drein.", Wol));
    }

    [GameDataFact]
    public void English_GenderedAndNamedLinesResolveAndChoiceRowIsAbsent()
    {
        var lookup = CutsceneTextShare.Build(_game.GameData, Language.English, CancellationToken.None);

        Assert.Contains($"{GrahaSheet}/358", lookup.FindRowKeys(Informing("her", "her", "her"), Wol));
        Assert.Contains($"{GrahaSheet}/358", lookup.FindRowKeys(Informing("him", "his", "him"), Wol));
        Assert.Empty(lookup.FindRowKeys(Informing("her", "his", "her"), Wol));

        Assert.Contains($"{KinGbaSheet}/110", lookup.FindRowKeys(
            "How about you, Wol? I hope I can count on you to be there for whatever else comes next.", Wol));

        Assert.DoesNotContain("cut_scene/062/VoiceMan_06200/93", lookup.FindRowKeys("Strictly speaking, I'm Wol Tester.", Wol));
    }

    [GameDataFact]
    public void German_CapturedLinesResolveWithSpeakers()
    {
        var lookup = CutsceneTextShare.Build(_game.GameData, Language.German, CancellationToken.None);

        AssertCaptured(lookup, "Sasagan ... Es betrübt mich so sehr, Euch Kummer zu bereiten ... Durch \r\nmeinen Fehler ist der wertvollste aller Schätze verloren ...",
            $"{ManWilSheet}/60", ["Lilira"], "LILILA");
        AssertCaptured(lookup, "Ah ... Lilira. Da seid Ihr ja. ", $"{ManWilSheet}/62", ["???"], "THANCRED");
        AssertCaptured(lookup, "Hm! Das soll nicht eure Sorge sein. Lasst mich alleine. Tut so, als hättet ihr \r\nmich nicht gesehen.",
            $"{ManWilSheet}/64", [], "LILILA");
        AssertCaptured(lookup, "Ah ... Wenn Ihr nur nicht so viele Verehrer hättet, Gnädigste!", $"{ManWilSheet}/73", ["???"], "THANCRED");

        Assert.Contains("quest/003/SubWil066_00320/86", lookup.FindRowKeys(
            "Du Narr! Hast du allen Ernstes geglaubt, die Sil'dih-Ruinen würden immer \r\nnoch Erzvorkommen beherbergen? Hier ist seit Jahrzehnten nichts mehr zu \r\nholen. Aber was erzähle ich das einem ungebildeten Emporkömmling wie dir. \r\nReine Zeitverschwendung.",
            Wol));
        Assert.Contains("quest/001/SubFst035_00129/75", lookup.FindRowKeys(
            "Zürnende Stimme der Schöpfung! Erfülle diese Steine mit deiner Seele und \r\nerwecke sie in deinem Angesicht zum Leben!",
            Wol));
    }

    [GameDataFact]
    public void German_SecondCaptureResolves()
    {
        var lookup = CutsceneTextShare.Build(_game.GameData, Language.German, CancellationToken.None);
        const string Horizon = "quest/006/SubWil026_00623";
        const string Pugilist = "quest/005/ClsPgl020_00533";

        AssertCaptured(lookup, "So oder so, Hals- und Beinbruch, meine Liebe!", $"{Horizon}/56", [], "MOMODI");
        AssertCaptured(lookup, "Fähige Abenteuerinnen wie du sind uns daher stets willkommen! Wende dich \r\neinfach an mich, wenn du dir ein paar Gil dazuverdienen möchtest.",
            $"{Horizon}/60", [], "DADANEN");
        AssertCaptured(lookup, "Oh, hallo Wol! Wie ist es dir in letzter Zeit ergangen? Sag nicht, dass du dich \r\ngerade langweilst?",
            $"{Horizon}/48", [], "MOMODI");
        AssertCaptured(lookup, "Wenn du zu wahrer Stärke gelangen willst, darfst du dein Training nicht ver-\rnachlässigen. Die Stärke eines Faustkämpfers ergibt sich aus der Anzahl der \r\nSchläge, die er austeilt.",
            $"{Pugilist}/68", [], "HAMON");
        AssertCaptured(lookup, "Warum hast du ... Moment mal, Kekezani hatte den Fahrplan? Die Un-\rpünktlichkeit ist ja schon schlimm genug, aber jetzt auch noch dieser Ärger ...",
            "quest/003/SubWil028_00389/52", [], "GIGINASU");
        AssertCaptured(lookup, "Sobald du als Faustkämpferin Stufe 5 erreicht hast, kannst du von Hamon den \r\nnächsten Auftrag annehmen.",
            $"{Pugilist}/71", [], null);
        Assert.Null(lookup.KeySpeaker("quest/001/ClsAlc001_00190/58"));

        Assert.Empty(lookup.FindRowKeys(
            "Hier in Horizont ist eine Menge los, wie du siehst. Ständig erreichen uns neue \r\nLieferungen über den Hafen in der Bucht des Abendsterns. Viele Händler \r\nversuchen hier ihr Glück und Beamte aus Ul'dah fahnden nach säumigen \r\nSteuerzahlern und Schmugglern. Ein bunter Haufen, so geschäftig und fleißig \r\n",
            Wol));
        Assert.Contains($"{Horizon}/58", lookup.FindRowKeysForPage(
            "Hier in Horizont ist eine Menge los, wie du siehst. Ständig erreichen uns neue \r\nLieferungen über den Hafen in der Bucht des Abendsterns. Viele Händler \r\nversuchen hier ihr Glück und Beamte aus Ul'dah fahnden nach säumigen \r\nSteuerzahlern und Schmugglern. Ein bunter Haufen, so geschäftig und fleißig \r\n",
            Wol));
        Assert.Contains($"{Horizon}/58", lookup.FindRowKeysForPage("wie 'ne ganze Bienenkolonie.", Wol));
    }

    [GameDataFact]
    public void German_LongQuestRowIsFoundByEachOfTwoPages()
    {
        var (rowKey, text) = LongQuestRow(Language.German, 300);
        var lookup = CutsceneTextShare.Build(_game.GameData, Language.German, CancellationToken.None);
        var (first, second) = SplitNearMiddle(text);
        _output.WriteLine($"{rowKey}: {first.Length} + {second.Length} characters");

        Assert.Contains(rowKey, lookup.FindRowKeysNormalized(text));
        Assert.Contains(rowKey, lookup.FindRowKeysForPage(first, Wol));
        Assert.Contains(rowKey, lookup.FindRowKeysForPage(second, Wol));
        Assert.Empty(lookup.FindRowKeysForPage(MissPage, Wol));
    }

    [GameDataFact]
    public void Measurement_PerLanguage()
    {
        _output.WriteLine($"game data open, {_game.GameData.Excel.SheetNames.Count} sheet names");
        foreach (var language in new[] { Language.English, Language.German, Language.French, Language.Japanese })
        {
            var hitPage = SplitNearMiddle(LongQuestRow(language, language == Language.Japanese ? 80 : 300).Text).Second;
            var before = Memory();
            var (entries, alive, elapsed) = BuildAndReport(language, hitPage);
            var released = Memory();

            _output.WriteLine($"[{language}] build {elapsed} ms, entries {entries}, memory (GetTotalMemory / live heap) "
                + $"before {Mb(before)} MB, with lookup {Mb(alive)} MB, after release {Mb(released)} MB");
            _output.WriteLine($"  row types: {RowTypeHistogram(language)}");
            Assert.True(entries > 150_000, $"{language}: {entries} entries");
        }
    }

    private static void AssertCaptured(
        ICutsceneTextLookup lookup, string displayed, string rowKey, string[] displayedSpeakers, string? keySpeaker)
    {
        Assert.Contains(rowKey, lookup.FindRowKeys(displayed, Wol));
        Assert.Equal(displayedSpeakers, lookup.DisplayedSpeakers(rowKey));
        Assert.Equal(keySpeaker, lookup.KeySpeaker(rowKey));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private (int Entries, (long, long) Alive, long ElapsedMs) BuildAndReport(Language language, string hitPage)
    {
        var watch = Stopwatch.StartNew();
        var lookup = CutsceneTextShare.Build(_game.GameData, language, CancellationToken.None);
        watch.Stop();
        var alive = Memory();

        _output.WriteLine($"[{language}] counts: {string.Join(", ", lookup.Counts.OrderByDescending(c => c.Value).Select(c => $"{c.Key}={c.Value}"))}");
        _output.WriteLine($"[{language}] prefixed {lookup.Counts.GetValueOrDefault("prefixed")}, "
            + $"prefix-unclosed {lookup.Counts.GetValueOrDefault("prefix-unclosed")}, "
            + $"prefix-unsupported {lookup.Counts.GetValueOrDefault("prefix-unsupported")}");
        _output.WriteLine($"[{language}] diagnostics ({lookup.Diagnostics.Count}): {string.Join(" | ", lookup.Diagnostics.Take(10))}");

        var (hitMs, hits) = TimePage(lookup, hitPage);
        var (missMs, misses) = TimePage(lookup, MissPage);
        _output.WriteLine($"[{language}] page lookup ms (mean of 5 after one warm-up): hit {hitMs:F1} ({hits} keys), miss {missMs:F1} ({misses} keys)");
        Assert.NotEqual(0, hits);
        Assert.Equal(0, misses);

        GC.KeepAlive(lookup);
        return (lookup.EntryCount, alive, watch.ElapsedMilliseconds);
    }

    private static (double Ms, int Keys) TimePage(ICutsceneTextLookup lookup, string page)
    {
        const int runs = 5;
        var keys = lookup.FindRowKeysForPage(page, Wol).Count;
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < runs; i++)
            lookup.FindRowKeysForPage(page, Wol);
        watch.Stop();
        return (watch.Elapsed.TotalMilliseconds / runs, keys);
    }

    /// <summary>First quest Talk row (ordinal sheet, row id) without prefix and gender branches, longer than <paramref name="minLength"/>.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private (string RowKey, string Text) LongQuestRow(Language language, int minLength)
    {
        var sheets = new LuminaCutsceneSheets(new ExcelModule(_game.GameData));
        var diagnostics = new List<string>();
        var names = sheets.SheetNames(diagnostics)
            .Where(n => n.StartsWith("quest/", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal);
        foreach (var name in names)
        {
            foreach (var row in (sheets.Rows(name, language, diagnostics) ?? []).OrderBy(r => r.RowId))
            {
                if (!row.Readable || CutsceneTextIndexBuilder.FilterReason(row.Key) is not null)
                    continue;
                var forms = SheetTextEvaluator.Evaluate(row.Text);
                if (forms.UnsupportedReason is null && forms.FemaleSpeaker is null && forms.MaleSpeaker is null
                    && !forms.PrefixUnclosed && forms.Female == forms.Male && forms.Female!.Length > minLength)
                    return (DialogueRowKeys.ScriptRowKey(name, row.RowId), forms.Female);
            }
        }

        throw new InvalidOperationException($"no quest row longer than {minLength} characters for {language}");
    }

    /// <summary>Splits at the space nearest the middle, or at the middle when the text has no space (Japanese).</summary>
    private static (string First, string Second) SplitNearMiddle(string text)
    {
        var middle = text.Length / 2;
        var best = -1;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == ' ' && (best < 0 || Math.Abs(i - middle) < Math.Abs(best - middle)))
                best = i;
        }

        return best < 0 ? (text[..middle], text[middle..]) : (text[..best], text[(best + 1)..]);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private string RowTypeHistogram(Language language)
    {
        var sheets = new LuminaCutsceneSheets(new ExcelModule(_game.GameData));
        var diagnostics = new List<string>();
        var histogram = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var name in sheets.SheetNames(diagnostics))
        {
            if (!name.StartsWith("cut_scene/", StringComparison.OrdinalIgnoreCase)
                && !name.StartsWith("quest/", StringComparison.OrdinalIgnoreCase))
                continue;
            foreach (var row in sheets.Rows(name, language, diagnostics) ?? [])
            {
                var tokens = row.Key.Split('_');
                var type = tokens.Length > 3 ? tokens[3] : "(none)";
                histogram[type] = histogram.GetValueOrDefault(type) + 1;
            }
        }

        return string.Join(", ", histogram.OrderByDescending(h => h.Value).Take(20).Select(h => $"{h.Key}={h.Value}"));
    }

    private static string Informing(string first, string second, string third) =>
        $"I took the liberty of informing {first} that you await {second} coming. "
        + $"Though, I confess, I may have singed {third} a little in the process.";

    // GetTotalMemory runs well above the live heap after large builds; both are printed.
    private static (long Total, long Live) Memory()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        var total = GC.GetTotalMemory(true);
        var info = GC.GetGCMemoryInfo();
        return (total, info.HeapSizeBytes - info.FragmentedBytes);
    }

    private static string Mb((long Total, long Live) memory) => $"{memory.Total >> 20}/{memory.Live >> 20}";
}
