using System;
using System.Collections.Generic;
using System.IO;

namespace EchoScd;

/// <summary>
/// ADPCM-only reader for FFXIV SCD containers (layout after SaintCoinach's <c>ScdFile</c>, see
/// echokraut-tools <c>docs/AUDIO-EXTRACTION.md</c>).
/// <para>
/// <see cref="Parse(IByteSource)"/> reads the file header, the SCD header, the entry table and each
/// 32-byte entry header — and nothing else. Payload bytes are read only by
/// <see cref="ReadAdpcm"/>, which refuses every entry that is not MS-ADPCM. OGG entries are
/// therefore never read beyond their entry header, and there is no decryption code here.
/// </para>
/// </summary>
public sealed class ScdFile
{
    private const long Magic = 0x5345444253534346; // "SEDBSSCF" read big-endian
    private const int EntryHeaderSize = 0x20;
    private const int WaveFormatSize = 0x10;

    /// <summary>Hard cap to keep a corrupt entry count from allocating huge tables.</summary>
    public const int MaxEntries = 4096;

    private readonly IByteSource _source;
    private readonly bool _littleEndian;

    private ScdFile(IByteSource source, bool littleEndian, IReadOnlyList<ScdEntryInfo> entries)
    {
        _source = source;
        _littleEndian = littleEndian;
        Entries = entries;
    }

    /// <summary>All entries in table order, metadata only.</summary>
    public IReadOnlyList<ScdEntryInfo> Entries { get; }

    /// <summary>True when the container's integers are little-endian.</summary>
    public bool IsLittleEndian => _littleEndian;

    /// <summary>Parses an SCD held in a byte array.</summary>
    public static ScdFile Parse(byte[] data) => Parse(new ByteArraySource(data));

    /// <summary>
    /// Parses headers and entry table. Throws <see cref="InvalidDataException"/> for anything that
    /// is not a well-formed SCD.
    /// </summary>
    public static ScdFile Parse(IByteSource source)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (source.Length < 0x10) throw new InvalidDataException("Buffer too small for an SCD header.");

        if (ReadInt64(source, 0, littleEndian: false) != Magic)
            throw new InvalidDataException("Not an SCD file (bad magic).");

        var versionBe = ReadInt32(source, 8, littleEndian: false);
        var versionLe = ReadInt32(source, 8, littleEndian: true);
        bool le;
        if (versionBe == 2 || versionBe == 3) le = false;
        else if (versionLe == 2 || versionLe == 3) le = true;
        else throw new InvalidDataException("Unrecognised SCD version.");

        var scdHeaderOffset = ReadInt16(source, 0x0E, le);
        var entryCount = ReadInt16(source, scdHeaderOffset + 0x04, le);
        var entryTableOffset = ReadInt32(source, scdHeaderOffset + 0x0C, le);
        if (entryCount < 0 || entryCount > MaxEntries)
            throw new InvalidDataException($"Implausible SCD entry count {entryCount}.");

        var entries = new ScdEntryInfo[entryCount];
        for (var i = 0; i < entryCount; i++)
        {
            var headerOffset = ReadInt32(source, entryTableOffset + 4 * i, le);
            if (headerOffset < 0 || (long)headerOffset + EntryHeaderSize > source.Length)
                throw new InvalidDataException($"SCD entry {i} header offset {headerOffset} out of range.");

            var header = new byte[EntryHeaderSize];
            source.Read(headerOffset, header, 0, EntryHeaderSize);
            entries[i] = new ScdEntryInfo(
                index: i,
                headerOffset: headerOffset,
                rawCodec: ToInt32(header, 0x0C, le),
                dataSize: ToInt32(header, 0x00, le),
                channelCount: ToInt32(header, 0x04, le),
                frequency: ToInt32(header, 0x08, le),
                samplesOffset: ToInt32(header, 0x18, le),
                auxChunkCount: ToInt16(header, 0x1C, le));
        }

        return new ScdFile(source, le, entries);
    }

    /// <summary>
    /// Reads the WAVEFORMATEX and ADPCM blocks of an MS-ADPCM entry. Throws
    /// <see cref="InvalidOperationException"/> for any other codec — before a single payload byte
    /// is read.
    /// </summary>
    public AdpcmClip ReadAdpcm(ScdEntryInfo entry)
    {
        if (entry == null) throw new ArgumentNullException(nameof(entry));
        if (entry.Index < 0 || entry.Index >= Entries.Count || !ReferenceEquals(Entries[entry.Index], entry))
            throw new ArgumentException("Entry does not belong to this SCD.", nameof(entry));
        if (!entry.IsDecodable)
            throw new InvalidOperationException(
                $"SCD entry {entry.Index} has codec 0x{entry.RawCodec:X2}; only MS-ADPCM may be read.");
        if (entry.DataSize < 0)
            throw new InvalidDataException($"SCD entry {entry.Index} has negative data size.");

        var chunksOffset = entry.HeaderOffset + EntryHeaderSize;

        // Codec header follows the aux chunks; each aux chunk stores its total size at +4.
        var formatOffset = chunksOffset;
        for (var j = 0; j < entry.AuxChunkCount; j++)
        {
            var chunkSize = ReadInt32(_source, formatOffset + 4, _littleEndian);
            if (chunkSize < 8) throw new InvalidDataException($"SCD aux chunk {j} has size {chunkSize}.");
            formatOffset += chunkSize;
        }

        // WAVEFORMATEX is copied verbatim into a RIFF file by SaintCoinach, so it is little-endian
        // regardless of the container's byte order.
        var fmt = new byte[WaveFormatSize];
        _source.Read(formatOffset, fmt, 0, WaveFormatSize);
        var channels = ToInt16(fmt, 0x02, littleEndian: true);
        var sampleRate = ToInt32(fmt, 0x04, littleEndian: true);
        var blockAlign = ToInt16(fmt, 0x0C, littleEndian: true);
        var bitsPerSample = ToInt16(fmt, 0x0E, littleEndian: true);

        // Range check before allocating, so a corrupt size can't trigger a huge allocation.
        var samplesStart = (long)chunksOffset + entry.SamplesOffset;
        if (entry.SamplesOffset < 0 || samplesStart + entry.DataSize > _source.Length)
            throw new InvalidDataException($"SCD entry {entry.Index} sample data out of range.");
        var data = new byte[entry.DataSize];
        _source.Read((int)samplesStart, data, 0, entry.DataSize);
        return new AdpcmClip(channels, sampleRate, blockAlign, bitsPerSample, data);
    }

    private static short ReadInt16(IByteSource s, int offset, bool littleEndian)
    {
        var b = new byte[2];
        s.Read(offset, b, 0, 2);
        return ToInt16(b, 0, littleEndian);
    }

    private static int ReadInt32(IByteSource s, int offset, bool littleEndian)
    {
        var b = new byte[4];
        s.Read(offset, b, 0, 4);
        return ToInt32(b, 0, littleEndian);
    }

    private static long ReadInt64(IByteSource s, int offset, bool littleEndian)
    {
        var b = new byte[8];
        s.Read(offset, b, 0, 8);
        var hi = (uint)ToInt32(b, littleEndian ? 4 : 0, littleEndian);
        var lo = (uint)ToInt32(b, littleEndian ? 0 : 4, littleEndian);
        return (long)(((ulong)hi << 32) | lo);
    }

    internal static short ToInt16(byte[] b, int o, bool littleEndian) =>
        littleEndian ? (short)(b[o] | (b[o + 1] << 8)) : (short)((b[o] << 8) | b[o + 1]);

    internal static int ToInt32(byte[] b, int o, bool littleEndian) =>
        littleEndian
            ? b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24)
            : (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];
}
