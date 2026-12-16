using System.Text.Json;
using EchoData.Scd;

namespace EchoData.Tests.Scd;

/// <summary>Ported from Echokraut commit 5f876ee (VoiceActorSplitsTests); key is now NPC name + language.</summary>
public class VoiceActorSplitsTests
{
    private static VoiceActorSplits BuildSplits(params VoiceActorSplitEntry[] entries) =>
        VoiceActorSplits.Build(new VoiceActorSplitsFile { Splits = entries.ToList() }, out _);

    private static VoiceActorSplitEntry Entry(string name, string lang, params string[] boundaries) =>
        new VoiceActorSplitEntry { NpcName = name, Language = lang, BoundaryPatches = boundaries.ToList() };

    [Theory]
    [InlineData("vo_voiceman_06006_000010", true, "06006")]
    [InlineData("vo_manfst_00100_000010", true, "00100")]
    [InlineData("too_short", false, "")]
    [InlineData("vo_voiceman_0600_000010", false, "")]
    [InlineData("vo_voiceman_abcde_000010", false, "")]
    [InlineData("vo_voiceman_０６００６_000010", false, "")] // full-width digits are not digits here
    [InlineData("", false, "")]
    [InlineData(null, false, "")]
    public void TryExtractPatchToken_HandlesShapes(string? audioBase, bool ok, string expected)
    {
        Assert.Equal(ok, VoiceActorSplits.TryExtractPatchToken(audioBase, out var token));
        Assert.Equal(expected, token);
    }

    [Theory]
    [InlineData("06000", new[] { "06010" }, "Pre06010")]
    [InlineData("06009", new[] { "06010" }, "Pre06010")]
    [InlineData("06010", new[] { "06010" }, "Post06010")]
    [InlineData("07410", new[] { "06010" }, "Post06010")]
    [InlineData("02000", new[] { "03000", "06010" }, "Pre03000")]
    [InlineData("03000", new[] { "03000", "06010" }, "From03000")]
    [InlineData("05000", new[] { "03000", "06010" }, "From03000")]
    [InlineData("06010", new[] { "03000", "06010" }, "From06010")]
    [InlineData("07000", new[] { "03000", "06010" }, "From06010")]
    public void EpochName(string token, string[] boundaries, string expected) =>
        Assert.Equal(expected, VoiceActorSplits.EpochName(token, boundaries));

    [Fact]
    public void NoEntry_EmptyEpoch_AndEverythingIsLatest()
    {
        var s = BuildSplits();
        Assert.False(s.HasAnySplits);
        Assert.Same(VoiceActorSplits.Empty, s);
        Assert.Equal("", s.ResolveEpoch("Y'shtola", "DE", "vo_voiceman_06006_000010"));
        Assert.Equal("", s.LatestEpoch("Y'shtola", "DE"));
        Assert.True(s.IsLatestEpoch("Y'shtola", "DE", "vo_voiceman_06006_000010"));
    }

    [Fact]
    public void MatchingEntry_BucketsByPatch_NameAndLanguageCaseInsensitive()
    {
        var s = BuildSplits(Entry("Y'shtola", "DE", "06010"));
        Assert.True(s.HasSplit("  y'SHTOLA ", "de"));
        Assert.Equal("Pre06010", s.ResolveEpoch("Y'shtola", "de", "vo_voiceman_06006_000010"));
        Assert.Equal("Post06010", s.ResolveEpoch("y'shtola", "DE", "vo_voiceman_07410_000010"));
    }

    [Fact]
    public void LanguageMismatch_DoesNotMatch()
    {
        var s = BuildSplits(Entry("Y'shtola", "DE", "06010"));
        Assert.False(s.HasSplit("Y'shtola", "EN"));
        Assert.Equal("", s.ResolveEpoch("Y'shtola", "EN", "vo_voiceman_06006_000010"));
    }

    [Fact]
    public void OtherNpc_DoesNotMatch()
    {
        var s = BuildSplits(Entry("Y'shtola", "DE", "06010"));
        Assert.False(s.HasSplit("Y'shtola Rhul", "DE"));
    }

    [Fact]
    public void UnparseableToken_RoutesToEarliestEpoch()
    {
        var s = BuildSplits(Entry("Y'shtola", "DE", "06010"));
        Assert.Equal("Pre06010", s.ResolveEpoch("Y'shtola", "DE", "garbage"));
        Assert.False(s.IsLatestEpoch("Y'shtola", "DE", "garbage"));
    }

    [Fact]
    public void LatestEpoch_IsNewestBoundary()
    {
        var s = BuildSplits(Entry("A", "EN", "03000", "06010"));
        Assert.Equal("From06010", s.LatestEpoch("A", "EN"));
        Assert.True(s.IsLatestEpoch("A", "EN", "vo_voiceman_07000_000010"));
        Assert.False(s.IsLatestEpoch("A", "EN", "vo_voiceman_05000_000010"));
        Assert.Equal("Post06010", BuildSplits(Entry("B", "EN", "06010")).LatestEpoch("B", "EN"));
    }

    [Fact]
    public void Build_DropsInvalidEntries_WithWarnings()
    {
        var s = VoiceActorSplits.Build(new VoiceActorSplitsFile
        {
            Splits =
            {
                Entry("X", "EN", "06010", "03000"),
                Entry("X", "EN", "6010"),
                Entry("X", "EN"),
                Entry("", "EN", "06010"),
                Entry("X", " ", "06010"),
            },
        }, out var warnings);
        Assert.False(s.HasAnySplits);
        Assert.Equal(5, warnings.Count);
    }

    [Fact]
    public void Build_KeepsValidEntry_AlongsideInvalidOne()
    {
        var s = BuildSplits(Entry("Bad", "EN", "abc"), Entry("Good", "EN", "06010"));
        Assert.True(s.HasAnySplits);
        Assert.False(s.HasSplit("Bad", "EN"));
        Assert.True(s.HasSplit("Good", "EN"));
    }

    [Fact]
    public void Build_DuplicateReplacesEarlier_WithWarning()
    {
        var s = VoiceActorSplits.Build(new VoiceActorSplitsFile
        {
            Splits = { Entry("A", "EN", "03000"), Entry("a", "en", "06010") },
        }, out var warnings);
        Assert.Single(warnings);
        Assert.Equal("Post06010", s.LatestEpoch("A", "EN"));
    }

    [Fact]
    public void Build_NullFile_IsEmpty()
    {
        Assert.Same(VoiceActorSplits.Empty, VoiceActorSplits.Build(null, out var w));
        Assert.Empty(w);
    }

    [Fact]
    public void Schema_DeserializesWithCallerSerializer_IgnoringDocFields()
    {
        // The library has no JSON dependency; callers (the plugin) deserialize like this.
        const string json = """
            {
              "_comment": "docs",
              "_example": { "npcName": "a" },
              "version": 2,
              "splits": [ { "npcName": "Y'shtola", "language": "DE", "comment": "x", "boundaryPatches": ["06010"] } ]
            }
            """;
        var file = JsonSerializer.Deserialize<VoiceActorSplitsFile>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        var s = VoiceActorSplits.Build(file, out var warnings);
        Assert.Empty(warnings);
        Assert.Equal(2, file!.Version);
        Assert.True(s.HasSplit("Y'shtola", "DE"));
    }
}
