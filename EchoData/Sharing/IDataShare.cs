using System;

namespace EchoData.Sharing;

/// <summary>
/// Adapter over a host-wide data share with Dalamud's semantics (<c>GetOrCreateData</c> /
/// <c>RelinquishData</c>): one object per tag, each plugin counted once as a user.
/// </summary>
public interface IDataShare
{
    /// <summary>
    /// Returns the object stored under <paramref name="tag"/>, creating it with <paramref name="factory"/>
    /// when the tag is new, and registers the calling plugin as a user.
    /// </summary>
    /// <typeparam name="T">Expected type of the stored object; a mismatch throws.</typeparam>
    /// <param name="tag">Share-wide tag of the object.</param>
    /// <param name="factory">Creates the object; runs at most once per tag.</param>
    T GetOrCreate<T>(string tag, Func<T> factory) where T : class;

    /// <summary>
    /// Removes the calling plugin as a user of <paramref name="tag"/>; the last user removes the entry.
    /// </summary>
    /// <param name="tag">Share-wide tag of the object.</param>
    void Relinquish(string tag);
}
