using System;
using System.Threading;
using System.Threading.Tasks;

namespace EchoData.Sharing;

/// <summary>One plugin-side hold on a shared background build; dispose it to release the hold.</summary>
/// <typeparam name="T">Payload type of the build.</typeparam>
public sealed class SharedBuildHandle<T> : IDisposable where T : class
{
    private readonly SharedBuildRegistry registry;
    private readonly string tag;
    private int released;

    internal SharedBuildHandle(SharedBuildRegistry registry, string tag, Task<T> result)
    {
        this.registry = registry;
        this.tag = tag;
        Result = result;
    }

    /// <summary>
    /// The shared build task, the same instance for every holder. A failed or cancelled build
    /// surfaces here.
    /// </summary>
    public Task<T> Result { get; }

    /// <summary>Releases this hold; further calls do nothing.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref released, 1) == 0)
            registry.Release(tag);
    }
}
