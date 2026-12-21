using System.Runtime.CompilerServices;
using EchoData.Dialogue;
using EchoData.Sharing;
using EchoData.Tests.Sharing;
using Lumina.Data;
using CutsceneTextPayload = System.Tuple<
    System.Collections.ObjectModel.ReadOnlyDictionary<string, string[]>,
    System.Collections.ObjectModel.ReadOnlyDictionary<string, string[]>,
    System.Collections.ObjectModel.ReadOnlyDictionary<string, string>,
    System.Collections.ObjectModel.ReadOnlyDictionary<string, int>,
    string[]>;

namespace EchoData.Tests.Dialogue.Cutscene;

public class CutsceneTextShareTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly FakeDataShareHost host = new();
    private int builds;

    private FakeCutsceneSheets Sheets()
    {
        Interlocked.Increment(ref builds);
        return new FakeCutsceneSheets().Sheet("cut_scene/054/VoiceMan_05400", (47, "TEXT_X_1_NPC", "Well met, <string(gstr1)>!"));
    }

    [Fact]
    public async Task Acquire_ByTwoPlugins_BuildsOnceAndFindsRows()
    {
        var tag = CutsceneTextShare.Tag(Language.French);
        var a = CutsceneTextShare.Acquire(new SharedBuildRegistry(), host.ForPlugin("A"), Language.French, Sheets);
        var b = CutsceneTextShare.Acquire(new SharedBuildRegistry(), host.ForPlugin("B"), Language.French, Sheets);

        var lookupA = await a.Ready.WaitAsync(Timeout);
        var lookupB = await b.Ready.WaitAsync(Timeout);

        Assert.Equal(1, builds);
        Assert.Equal(Language.French, lookupA.Language);
        Assert.Equal(["cut_scene/054/VoiceMan_05400/47"], lookupA.FindRowKeys("Well met, Wol Tester!", PlayerName.FromFull("Wol Tester")));
        Assert.Equal(["cut_scene/054/VoiceMan_05400/47"], lookupB.FindRowKeysNormalized("Well met, <pc>!"));
        Assert.Equal(["A", "B"], host.Users(tag));

        a.Dispose();
        b.Dispose();

        Assert.False(host.HasEntry(tag));
        host.AssertNoNonUserRelinquish();
    }

    [Fact]
    public async Task FailedBuild_SurfacesThroughReady()
    {
        using var handle = CutsceneTextShare.Acquire(
            new SharedBuildRegistry(), host.ForPlugin("A"), Language.English, () => throw new InvalidDataException("broken"));

        var error = await Assert.ThrowsAsync<InvalidDataException>(() => handle.Ready.WaitAsync(Timeout));
        Assert.Equal("broken", error.Message);
    }

    [Fact]
    public void SharedObjectType_ConsistsOfRuntimeTypesOnly()
    {
        RuntimeTypeCheck.AssertRuntimeOnly(typeof(Tuple<Task<CutsceneTextPayload>, CancellationTokenSource, StrongBox<int>>));
    }

    [Fact]
    public void PayloadAlias_MatchesTheBuilderResult()
    {
        var payload = CutsceneTextIndexBuilder.Build(new FakeCutsceneSheets(), Language.English, default);

        Assert.Equal(typeof(CutsceneTextPayload), payload.GetType());
    }
}
