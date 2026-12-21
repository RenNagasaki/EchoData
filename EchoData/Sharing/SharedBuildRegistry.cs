using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace EchoData.Sharing;

/// <summary>
/// Per-plugin view of shared background builds. The shared object for payload <c>T</c> is
/// <c>Tuple&lt;Task&lt;T&gt;, CancellationTokenSource, StrongBox&lt;int&gt;&gt;</c>: the build, its
/// cancellation source and the number of plugins holding it. The build is cancelled when the last
/// plugin releases it. Create one instance per plugin.
/// </summary>
public sealed class SharedBuildRegistry
{
    private const int MaxAttempts = 3;

    private readonly object gate = new();
    private readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);

    /// <summary>
    /// Acquires the build shared under <paramref name="tag"/>, starting it in the background when no
    /// plugin holds it.
    /// </summary>
    /// <typeparam name="T">Payload type; must consist of runtime (BCL) types only.</typeparam>
    /// <param name="share">The plugin's data share adapter.</param>
    /// <param name="tag">Share-wide tag of the build.</param>
    /// <param name="build">Builds the payload; observes the token for cancellation.</param>
    /// <returns>A hold on the build; dispose it when the plugin no longer needs the payload.</returns>
    /// <exception cref="InvalidOperationException">The shared build was released by its last holder on every attempt to join it.</exception>
    public SharedBuildHandle<T> Acquire<T>(IDataShare share, string tag, Func<CancellationToken, T> build)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(share);
        ArgumentNullException.ThrowIfNull(tag);
        ArgumentNullException.ThrowIfNull(build);

        lock (gate)
        {
            if (entries.TryGetValue(tag, out var entry))
            {
                var held = (Tuple<Task<T>, CancellationTokenSource, StrongBox<int>>)entry.Shared;
                entry.Count++;
                return new SharedBuildHandle<T>(this, tag, held.Item1);
            }

            var shared = AcquireFromShare(share, tag, build);
            entries[tag] = new Entry(share, shared, shared.Item2, shared.Item3);
            return new SharedBuildHandle<T>(this, tag, shared.Item1);
        }
    }

    internal void Release(string tag)
    {
        lock (gate)
        {
            if (!entries.TryGetValue(tag, out var entry))
                return;
            if (--entry.Count > 0)
                return;

            entries.Remove(tag);
            try
            {
                entry.Share.Relinquish(tag);
            }
            finally
            {
                if (Interlocked.Decrement(ref entry.Holders.Value) == 0)
                    entry.Cancellation.Cancel();
            }
        }
    }

    private static Tuple<Task<T>, CancellationTokenSource, StrongBox<int>> AcquireFromShare<T>(
        IDataShare share, string tag, Func<CancellationToken, T> build)
        where T : class
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var created = false;
            var shared = share.GetOrCreate(tag, () =>
            {
                created = true;
                var cancellation = new CancellationTokenSource();
                return Tuple.Create(
                    Task.Run(() => build(cancellation.Token), cancellation.Token),
                    cancellation,
                    new StrongBox<int>(1));
            });

            if (created || TryJoin(shared.Item3))
                return shared;

            // The last holder released it after the host handed it out; leave so the host drops the entry.
            share.Relinquish(tag);
        }

        throw new InvalidOperationException(
            $"Shared build '{tag}' was released by its last holder on each of {MaxAttempts} attempts to join it.");
    }

    private static bool TryJoin(StrongBox<int> holders)
    {
        var current = Volatile.Read(ref holders.Value);
        while (current > 0)
        {
            var seen = Interlocked.CompareExchange(ref holders.Value, current + 1, current);
            if (seen == current)
                return true;
            current = seen;
        }

        return false;
    }

    private sealed class Entry(IDataShare share, object shared, CancellationTokenSource cancellation, StrongBox<int> holders)
    {
        public IDataShare Share { get; } = share;

        public object Shared { get; } = shared;

        public CancellationTokenSource Cancellation { get; } = cancellation;

        public StrongBox<int> Holders { get; } = holders;

        public int Count { get; set; } = 1;
    }
}
