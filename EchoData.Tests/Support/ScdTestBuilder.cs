using EchoData.Scd;

namespace EchoData.Tests.Support;

/// <summary>
/// Builds synthetic SCD buffers (no game data). Layout: file header 0x30, SCD header 0x20,
/// entry table, then per entry a 32-byte entry header followed by its body.
/// </summary>
internal sealed class ScdTestBuilder
{
    private readonly List<Entry> _entries = new();
    private bool _littleEndian = true;
    private int _version = 3;

    private sealed record Entry(int Codec, int Channels, int Frequency, byte[] Body, int SamplesOffset,
        int AuxCount, int DataSize);

    /// <summary>Absolute [start, end) of each entry body (everything after the entry header).</summary>
    public List<(int Start, int End)> BodyRanges { get; } = new();

    /// <summary>Absolute offset of each entry header.</summary>
    public List<int> HeaderOffsets { get; } = new();

    public ScdTestBuilder BigEndian() { _littleEndian = false; return this; }

    public ScdTestBuilder Version(int v) { _version = v; return this; }

    /// <summary>MS-ADPCM entry: optional aux chunks, 16-byte WAVEFORMATEX (always LE), then the blocks.</summary>
    public ScdTestBuilder AddAdpcm(int channels, int sampleRate, int blockAlign, byte[] blocks, int auxChunks = 0,
        int? dataSizeOverride = null)
    {
        var body = new List<byte>();
        for (var a = 0; a < auxChunks; a++)
        {
            const int size = 0x18;
            body.AddRange("MARK"u8.ToArray());
            body.AddRange(Int32(size, _littleEndian));
            body.AddRange(new byte[size - 8]);
        }
        var auxBytes = body.Count;

        body.AddRange(Int16(2, true));                                  // wFormatTag
        body.AddRange(Int16((short)channels, true));
        body.AddRange(Int32(sampleRate, true));
        body.AddRange(Int32(sampleRate * blockAlign / Math.Max(1, MsAdpcmDecoder.FramesPerBlock(blockAlign, channels)), true));
        body.AddRange(Int16((short)blockAlign, true));
        body.AddRange(Int16(4, true));                                  // bits per sample
        body.AddRange(blocks);

        _entries.Add(new Entry((int)ScdCodec.MsAdpcm, channels, sampleRate, body.ToArray(), auxBytes + 0x10,
            auxChunks, dataSizeOverride ?? blocks.Length));
        return this;
    }

    /// <summary>OGG-coded entry with an opaque body (stand-in for Vorbis header + payload).</summary>
    public ScdTestBuilder AddOgg(int bodyLength = 256)
    {
        var body = new byte[bodyLength];
        for (var i = 0; i < body.Length; i++) body[i] = (byte)(0xA5 ^ i);
        _entries.Add(new Entry((int)ScdCodec.Ogg, 2, 44100, body, 0x20, 0, bodyLength));
        return this;
    }

    /// <summary>Entry with an arbitrary codec value.</summary>
    public ScdTestBuilder AddRaw(int codec, int bodyLength = 64, int? dataSize = null)
    {
        _entries.Add(new Entry(codec, 1, 22050, new byte[bodyLength], 0, 0, dataSize ?? bodyLength));
        return this;
    }

    public byte[] Build()
    {
        const int fileHeaderSize = 0x30;
        const int scdHeaderSize = 0x20;
        var tableOffset = fileHeaderSize + scdHeaderSize;
        var firstEntry = Align16(tableOffset + 4 * _entries.Count);

        var buf = new List<byte>();
        buf.AddRange("SEDBSSCF"u8.ToArray());
        buf.AddRange(Int32(_version, _littleEndian));
        buf.AddRange(Int16(0, _littleEndian));
        buf.AddRange(Int16(fileHeaderSize, _littleEndian));
        Pad(buf, fileHeaderSize);

        buf.AddRange(Int16(0, _littleEndian));
        buf.AddRange(Int16(0, _littleEndian));
        buf.AddRange(Int16((short)_entries.Count, _littleEndian));
        buf.AddRange(Int16(0, _littleEndian));
        buf.AddRange(Int32(0, _littleEndian));
        buf.AddRange(Int32(tableOffset, _littleEndian));
        Pad(buf, tableOffset);

        var offset = firstEntry;
        var offsets = new List<int>();
        foreach (var e in _entries)
        {
            offsets.Add(offset);
            offset = Align16(offset + 0x20 + e.Body.Length);
        }
        foreach (var o in offsets) buf.AddRange(Int32(o, _littleEndian));
        Pad(buf, firstEntry);

        HeaderOffsets.Clear();
        BodyRanges.Clear();
        for (var i = 0; i < _entries.Count; i++)
        {
            var e = _entries[i];
            Pad(buf, offsets[i]);
            HeaderOffsets.Add(buf.Count);
            buf.AddRange(Int32(e.DataSize, _littleEndian));
            buf.AddRange(Int32(e.Channels, _littleEndian));
            buf.AddRange(Int32(e.Frequency, _littleEndian));
            buf.AddRange(Int32(e.Codec, _littleEndian));
            buf.AddRange(Int32(0, _littleEndian));
            buf.AddRange(Int32(0, _littleEndian));
            buf.AddRange(Int32(e.SamplesOffset, _littleEndian));
            buf.AddRange(Int16((short)e.AuxCount, _littleEndian));
            buf.AddRange(Int16(0, _littleEndian));
            var start = buf.Count;
            buf.AddRange(e.Body);
            BodyRanges.Add((start, buf.Count));
        }

        return buf.ToArray();
    }

    private static int Align16(int v) => (v + 15) & ~15;

    private static void Pad(List<byte> buf, int to)
    {
        while (buf.Count < to) buf.Add(0);
    }

    internal static byte[] Int16(short v, bool le)
    {
        var b = BitConverter.GetBytes(v);
        if (BitConverter.IsLittleEndian != le) Array.Reverse(b);
        return b;
    }

    internal static byte[] Int32(int v, bool le)
    {
        var b = BitConverter.GetBytes(v);
        if (BitConverter.IsLittleEndian != le) Array.Reverse(b);
        return b;
    }
}
