using System.Runtime.CompilerServices;
using EchoData.Sharing;

namespace EchoData.Tests.Sharing;

public class SharedBuildRegistryTests
{
    private const string Tag = "EchoData.Test.v1";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly FakeDataShareHost host = new();
    private readonly IDataShare shareA;
    private readonly IDataShare shareB;
    private readonly SharedBuildRegistry registryA = new();
    private readonly SharedBuildRegistry registryB = new();

    public SharedBuildRegistryTests()
    {
        shareA = host.ForPlugin("A");
        shareB = host.ForPlugin("B");
    }

    [Fact]
    public async Task TwoPluginsShareOneBuild()
    {
        var probe = new BuildProbe();

        using var a = registryA.Acquire(shareA, Tag, probe.Build);
        using var b = registryB.Acquire(shareB, Tag, probe.Build);

        Assert.Same(a.Result, b.Result);
        Assert.Equal("build1", await a.Result.WaitAsync(Timeout));
        Assert.Equal(1, probe.Count);
        Assert.Equal(["A", "B"], host.Users(Tag));
    }

    [Fact]
    public async Task ReleaseByOnePluginDoesNotCancelTheBuildOfTheOther()
    {
        var probe = new BuildProbe(blocked: true);
        var a = registryA.Acquire(shareA, Tag, probe.Build);
        using var b = registryB.Acquire(shareB, Tag, probe.Build);
        probe.WaitStarted(1);

        a.Dispose();

        Assert.False(probe.Token(1).IsCancellationRequested);
        Assert.Equal(["B"], host.Users(Tag));
        probe.Unblock();
        Assert.Equal("build1", await b.Result.WaitAsync(Timeout));
        host.AssertNoNonUserRelinquish();
    }

    [Fact]
    public async Task ReleaseByBothPluginsCancelsTheBuild()
    {
        var probe = new BuildProbe(blocked: true);
        var a = registryA.Acquire(shareA, Tag, probe.Build);
        var b = registryB.Acquire(shareB, Tag, probe.Build);
        probe.WaitStarted(1);

        a.Dispose();
        b.Dispose();

        Assert.True(probe.Token(1).IsCancellationRequested);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => b.Result.WaitAsync(Timeout));
        Assert.Equal(TaskStatus.Canceled, b.Result.Status);
        Assert.False(host.HasEntry(Tag));
        host.AssertNoNonUserRelinquish();
    }

    [Fact]
    public async Task AcquireAfterEveryoneReleasedStartsANewBuild()
    {
        var probe = new BuildProbe();
        var first = registryA.Acquire(shareA, Tag, probe.Build);
        await first.Result.WaitAsync(Timeout);
        first.Dispose();

        using var second = registryB.Acquire(shareB, Tag, probe.Build);

        Assert.NotSame(first.Result, second.Result);
        Assert.Equal("build2", await second.Result.WaitAsync(Timeout));
        Assert.Equal(2, probe.Count);
        Assert.Equal(["B"], host.Users(Tag));
    }

    [Fact]
    public async Task OnePluginAcquiringTwiceIsOneHostUserUntilBothHandlesAreDisposed()
    {
        var probe = new BuildProbe();
        var first = registryA.Acquire(shareA, Tag, probe.Build);
        var second = registryA.Acquire(shareA, Tag, probe.Build);
        probe.WaitStarted(1);

        Assert.Same(first.Result, second.Result);
        Assert.Equal(["A"], host.Users(Tag));

        first.Dispose();
        Assert.Equal(["A"], host.Users(Tag));
        Assert.False(probe.Token(1).IsCancellationRequested);

        second.Dispose();
        Assert.False(host.HasEntry(Tag));
        Assert.True(probe.Token(1).IsCancellationRequested);
        Assert.Equal("build1", await first.Result.WaitAsync(Timeout));
        Assert.Equal(1, probe.Count);
        host.AssertNoNonUserRelinquish();
    }

    [Fact]
    public async Task JoiningABuildWhoseLastHolderJustLeftStartsAFreshBuild()
    {
        var probe = new BuildProbe(blocked: true);
        var a = registryA.Acquire(shareA, Tag, probe.Build);
        probe.WaitStarted(1);
        var releasedInCallback = false;
        host.AfterGetOrCreate = (plugin, _) =>
        {
            if (plugin != "B" || releasedInCallback)
                return;
            releasedInCallback = true;
            a.Dispose();
        };

        using var b = registryB.Acquire(shareB, Tag, probe.Build);

        Assert.True(releasedInCallback);
        probe.WaitStarted(1);
        Assert.Equal(2, probe.Count);
        Assert.True(probe.Token(1).IsCancellationRequested);
        Assert.False(probe.Token(2).IsCancellationRequested);
        Assert.NotSame(a.Result, b.Result);
        Assert.Equal(["B"], host.Users(Tag));
        probe.Unblock();
        Assert.Equal("build2", await b.Result.WaitAsync(Timeout));
        host.AssertNoNonUserRelinquish();
    }

    [Fact]
    public async Task AcquireDuringTheLastReleaseOfTheSamePluginWaitsAndStartsANewBuild()
    {
        var probe = new BuildProbe();
        var first = registryA.Acquire(shareA, Tag, probe.Build);
        await first.Result.WaitAsync(Timeout);

        using var relinquishEntered = new ManualResetEventSlim();
        using var relinquishGate = new ManualResetEventSlim();
        var gated = false;
        host.BeforeRelinquish = (_, _) =>
        {
            if (gated)
                return;
            gated = true;
            relinquishEntered.Set();
            Assert.True(relinquishGate.Wait(Timeout));
        };

        var release = Task.Run(first.Dispose);
        Assert.True(relinquishEntered.Wait(Timeout));

        SharedBuildHandle<string>? second = null;
        var acquire = new Thread(() => second = registryA.Acquire(shareA, Tag, probe.Build));
        acquire.Start();
        WaitUntilBlockedOrDone(acquire);
        Assert.Equal(1, probe.Count);

        relinquishGate.Set();
        await release.WaitAsync(Timeout);
        Assert.True(acquire.Join(Timeout));

        Assert.NotNull(second);
        Assert.Equal("build2", await second.Result.WaitAsync(Timeout));
        Assert.Equal(2, probe.Count);
        Assert.True(probe.Token(1).IsCancellationRequested);
        Assert.Equal(["A"], host.Users(Tag));
        second.Dispose();
        host.AssertNoNonUserRelinquish();
    }

    [Fact]
    public void ExhaustedRetriesThrowAndLeaveThePluginOffTheHost()
    {
        var dead = Tuple.Create(new TaskCompletionSource<string>().Task, new CancellationTokenSource(), new StrongBox<int>(0));
        host.ForPlugin("C").GetOrCreate(Tag, () => dead);
        var probe = new BuildProbe();

        Assert.Throws<InvalidOperationException>(() => registryB.Acquire(shareB, Tag, probe.Build));

        Assert.Equal(["C"], host.Users(Tag));
        Assert.Equal(0, probe.Count);
        Assert.Equal(0, dead.Item3.Value);
        host.AssertNoNonUserRelinquish();
    }

    [Fact]
    public void AThrowingRelinquishStillCancelsTheBuild()
    {
        var probe = new BuildProbe(blocked: true);
        var a = registryA.Acquire(shareA, Tag, probe.Build);
        probe.WaitStarted(1);
        var failure = new InvalidOperationException("relinquish failed");
        host.BeforeRelinquish = (_, _) => throw failure;

        var thrown = Assert.Throws<InvalidOperationException>(a.Dispose);

        Assert.Same(failure, thrown);
        Assert.True(probe.Token(1).IsCancellationRequested);
    }

    [Fact]
    public async Task AThrowingShareLeavesNoLocalCount()
    {
        var shareC = host.ForPlugin("C");
        shareC.GetOrCreate(Tag, () => new[] { "foreign" });
        var probe = new BuildProbe();

        Assert.Throws<DataShareTypeMismatchException>(() => registryA.Acquire(shareA, Tag, probe.Build));
        Assert.Equal(["C"], host.Users(Tag));
        shareC.Relinquish(Tag);

        var handle = registryA.Acquire(shareA, Tag, probe.Build);
        Assert.Equal("build1", await handle.Result.WaitAsync(Timeout));
        Assert.Equal(["A"], host.Users(Tag));

        handle.Dispose();
        Assert.False(host.HasEntry(Tag));
        Assert.True(probe.Token(1).IsCancellationRequested);
        host.AssertNoNonUserRelinquish();
    }

    [Fact]
    public async Task AThrowingBuildFaultsTheResult()
    {
        var failure = new FormatException("bad sheet");
        using var handle = registryA.Acquire<string>(shareA, Tag, _ => throw failure);

        var thrown = await Assert.ThrowsAsync<FormatException>(() => handle.Result.WaitAsync(Timeout));

        Assert.Same(failure, thrown);
        Assert.Equal(TaskStatus.Faulted, handle.Result.Status);
    }

    [Fact]
    public void DisposingAHandleTwiceReleasesOnce()
    {
        var probe = new BuildProbe();
        var first = registryA.Acquire(shareA, Tag, probe.Build);
        using var second = registryA.Acquire(shareA, Tag, probe.Build);
        probe.WaitStarted(1);

        first.Dispose();
        first.Dispose();

        Assert.Equal(["A"], host.Users(Tag));
        Assert.False(probe.Token(1).IsCancellationRequested);
    }

    private static void WaitUntilBlockedOrDone(Thread thread)
    {
        var deadline = DateTime.UtcNow + Timeout;
        var spin = new SpinWait();
        while ((thread.ThreadState & (ThreadState.WaitSleepJoin | ThreadState.Stopped)) == 0)
        {
            Assert.True(DateTime.UtcNow < deadline, "Acquire thread neither blocked nor finished.");
            spin.SpinOnce();
        }
    }

    private sealed class BuildProbe(bool blocked = false)
    {
        private readonly object gate = new();
        private readonly List<CancellationToken> tokens = new();
        private readonly TaskCompletionSource unblock = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly SemaphoreSlim started = new(0);

        public int Count
        {
            get
            {
                lock (gate)
                    return tokens.Count;
            }
        }

        public CancellationToken Token(int build)
        {
            lock (gate)
                return tokens[build - 1];
        }

        public string Build(CancellationToken token)
        {
            int number;
            lock (gate)
            {
                tokens.Add(token);
                number = tokens.Count;
            }

            started.Release();
            if (blocked)
                unblock.Task.Wait(token);
            return $"build{number}";
        }

        public void WaitStarted(int count)
        {
            for (var i = 0; i < count; i++)
                Assert.True(started.Wait(Timeout), "Build did not start.");
        }

        public void Unblock() => unblock.TrySetResult();
    }
}
