namespace EchoData.Scd;

/// <summary>Codec field of an SCD entry header.</summary>
public enum ScdCodec
{
    /// <summary>Empty entry (codec 0 or data size 0).</summary>
    None = 0x00,

    /// <summary>
    /// Ogg-coded audio. Only named so it can be recognised and <b>skipped</b>: this library never reads
    /// an OGG entry's payload and contains no decryption code of any kind.
    /// </summary>
    Ogg = 0x06,

    /// <summary>Microsoft ADPCM, the only codec this library decodes.</summary>
    MsAdpcm = 0x0C,
}

/// <summary>
/// Metadata of one SCD entry, taken from its 32-byte entry header only. Building this never touches
/// the entry's payload.
/// </summary>
public sealed class ScdEntryInfo
{
    internal ScdEntryInfo(int index, int headerOffset, int rawCodec, int dataSize, int channelCount,
        int frequency, int samplesOffset, int auxChunkCount)
    {
        Index = index;
        HeaderOffset = headerOffset;
        RawCodec = rawCodec;
        DataSize = dataSize;
        ChannelCount = channelCount;
        Frequency = frequency;
        SamplesOffset = samplesOffset;
        AuxChunkCount = auxChunkCount;
    }

    /// <summary>Position in the entry table.</summary>
    public int Index { get; }

    /// <summary>Absolute offset of the entry header in the SCD buffer.</summary>
    public int HeaderOffset { get; }

    /// <summary>Codec value exactly as stored (also for unknown codecs).</summary>
    public int RawCodec { get; }

    /// <summary>Payload size in bytes.</summary>
    public int DataSize { get; }

    /// <summary>Channel count from the entry header.</summary>
    public int ChannelCount { get; }

    /// <summary>Sample rate from the entry header.</summary>
    public int Frequency { get; }

    /// <summary>Offset of the sample data relative to the end of the entry header.</summary>
    public int SamplesOffset { get; }

    /// <summary>Number of auxiliary chunks between entry header and codec header.</summary>
    public int AuxChunkCount { get; }

    /// <summary>
    /// Decoded codec. <see cref="ScdCodec.None"/> for empty entries; unknown codec values map to
    /// <see cref="ScdCodec.None"/> as well (see <see cref="RawCodec"/>).
    /// </summary>
    public ScdCodec Codec =>
        DataSize == 0 ? ScdCodec.None
        : RawCodec == (int)ScdCodec.MsAdpcm ? ScdCodec.MsAdpcm
        : RawCodec == (int)ScdCodec.Ogg ? ScdCodec.Ogg
        : ScdCodec.None;

    /// <summary>True only for MS-ADPCM entries with data — the only entries that may be read.</summary>
    public bool IsDecodable => Codec == ScdCodec.MsAdpcm;
}
