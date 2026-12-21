using EchoData.Sharing;

namespace EchoData.Tests.Sharing;

/// <summary>
/// Mirrors Dalamud's DataShare: a lazy generator per tag (runs once, concurrent callers wait), an
/// `is T` check, each plugin counted once, removal when the last user relinquishes (Dispose only for
/// IDisposable), a throwing generator leaves a faulted entry, a non-user relinquish is ignored.
/// </summary>
internal sealed class FakeDataShareHost
{
    private readonly object gate = new();
    private readonly Dictionary<string, Lazy<Cache>> caches = new(StringComparer.Ordinal);
    private readonly List<string> nonUserRelinquishes = new();

    /// <summary>Called after a successful GetOrCreate, outside the host lock.</summary>
    public Action<string, string>? AfterGetOrCreate { get; set; }

    /// <summary>Called at the start of Relinquish, outside the host lock; may throw.</summary>
    public Action<string, string>? BeforeRelinquish { get; set; }

    public IDataShare ForPlugin(string name) => new PluginShare(this, name);

    public string[] Users(string tag)
    {
        lock (gate)
        {
            if (!caches.TryGetValue(tag, out var lazy) || !lazy.IsValueCreated)
                return [];
            return lazy.Value.Users.Order(StringComparer.Ordinal).ToArray();
        }
    }

    public bool HasEntry(string tag)
    {
        lock (gate)
            return caches.ContainsKey(tag);
    }

    public void AssertNoNonUserRelinquish()
    {
        lock (gate)
            Assert.Empty(nonUserRelinquishes);
    }

    private T GetOrCreate<T>(string plugin, string tag, Func<T> factory) where T : class
    {
        Lazy<Cache> lazy;
        lock (gate)
        {
            if (!caches.TryGetValue(tag, out lazy!))
            {
                lazy = new Lazy<Cache>(() => Cache.From(factory), LazyThreadSafetyMode.ExecutionAndPublication);
                caches[tag] = lazy;
            }
        }

        var cache = lazy.Value;
        T result;
        lock (gate)
        {
            if (cache.Error is not null)
                throw new DataShareCreationException(tag, cache.Error);
            if (cache.Data is not T typed)
                throw new DataShareTypeMismatchException(tag, typeof(T), cache.Data!.GetType());
            cache.Users.Add(plugin);
            result = typed;
        }

        AfterGetOrCreate?.Invoke(plugin, tag);
        return result;
    }

    private void Relinquish(string plugin, string tag)
    {
        BeforeRelinquish?.Invoke(plugin, tag);

        object? removed;
        lock (gate)
        {
            if (!caches.TryGetValue(tag, out var lazy) || !lazy.IsValueCreated || !lazy.Value.Users.Remove(plugin))
            {
                nonUserRelinquishes.Add($"{plugin}:{tag}");
                return;
            }

            if (lazy.Value.Users.Count > 0)
                return;
            caches.Remove(tag);
            removed = lazy.Value.Data;
        }

        (removed as IDisposable)?.Dispose();
    }

    private sealed class Cache
    {
        public object? Data { get; private init; }

        public Exception? Error { get; private init; }

        public HashSet<string> Users { get; } = new(StringComparer.Ordinal);

        public static Cache From<T>(Func<T> factory)
        {
            try
            {
                return new Cache { Data = factory() };
            }
            catch (Exception e)
            {
                return new Cache { Error = e };
            }
        }
    }

    private sealed class PluginShare(FakeDataShareHost host, string name) : IDataShare
    {
        public T GetOrCreate<T>(string tag, Func<T> factory) where T : class => host.GetOrCreate(name, tag, factory);

        public void Relinquish(string tag) => host.Relinquish(name, tag);
    }
}

internal sealed class DataShareTypeMismatchException(string tag, Type expected, Type actual)
    : Exception($"Tag '{tag}' holds {actual}, requested {expected}.");

internal sealed class DataShareCreationException(string tag, Exception inner)
    : Exception($"Creating the data for tag '{tag}' failed.", inner);
