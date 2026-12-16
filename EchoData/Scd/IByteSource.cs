using System;
using System.IO;

namespace EchoData.Scd;

/// <summary>
/// Random-access, read-only view on an SCD buffer. Every byte the reader looks at goes through
/// <see cref="Read"/>, which lets tests prove that certain ranges (OGG payloads) are never read.
/// </summary>
public interface IByteSource
{
    /// <summary>Total length in bytes.</summary>
    int Length { get; }

    /// <summary>
    /// Copies <paramref name="count"/> bytes starting at <paramref name="offset"/> into
    /// <paramref name="destination"/>. Throws <see cref="InvalidDataException"/> when the range
    /// lies outside the source.
    /// </summary>
    void Read(int offset, byte[] destination, int destinationOffset, int count);
}

/// <summary>An <see cref="IByteSource"/> over an in-memory byte array (no copy).</summary>
public sealed class ByteArraySource : IByteSource
{
    private readonly byte[] _data;

    /// <summary>Wraps <paramref name="data"/> without copying it.</summary>
    public ByteArraySource(byte[] data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
    }

    /// <inheritdoc />
    public int Length => _data.Length;

    /// <inheritdoc />
    public void Read(int offset, byte[] destination, int destinationOffset, int count)
    {
        if (destination == null) throw new ArgumentNullException(nameof(destination));
        if (offset < 0 || count < 0 || (long)offset + count > _data.Length)
            throw new InvalidDataException(
                $"SCD read out of range: offset {offset}, count {count}, length {_data.Length}.");
        Buffer.BlockCopy(_data, offset, destination, destinationOffset, count);
    }
}
