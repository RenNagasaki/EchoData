using EchoData.Scd;

namespace EchoData.Tests.Support;

/// <summary>
/// Byte source that throws as soon as a read overlaps a forbidden range — used to prove that OGG
/// payloads are never read.
/// </summary>
internal sealed class GuardedByteSource : IByteSource
{
    private readonly ByteArraySource _inner;
    private readonly List<(int Start, int End)> _forbidden;

    public GuardedByteSource(byte[] data, IEnumerable<(int Start, int End)> forbidden)
    {
        _inner = new ByteArraySource(data);
        _forbidden = forbidden.ToList();
    }

    public int Length => _inner.Length;

    public void Read(int offset, byte[] destination, int destinationOffset, int count)
    {
        foreach (var (start, end) in _forbidden)
            if (count > 0 && offset < end && offset + count > start)
                throw new ForbiddenReadException($"Read [{offset}, {offset + count}) touches forbidden [{start}, {end}).");
        _inner.Read(offset, destination, destinationOffset, count);
    }
}

internal sealed class ForbiddenReadException(string message) : Exception(message);
