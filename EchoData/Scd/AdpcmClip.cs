using System;

namespace EchoData.Scd;

/// <summary>
/// One MS-ADPCM entry as stored in the SCD: the WAVEFORMATEX fields plus the raw ADPCM blocks.
/// Lives only in memory; nothing in this library writes it anywhere.
/// </summary>
public sealed class AdpcmClip
{
    /// <summary>Creates a clip from already-parsed format fields and block data.</summary>
    public AdpcmClip(int channels, int sampleRate, int blockAlign, int bitsPerSample, byte[] data)
    {
        Channels = channels;
        SampleRate = sampleRate;
        BlockAlign = blockAlign;
        BitsPerSample = bitsPerSample;
        Data = data ?? throw new ArgumentNullException(nameof(data));
    }

    /// <summary>Channel count (1 or 2 for valid MS-ADPCM).</summary>
    public int Channels { get; }

    /// <summary>Sample rate in Hz.</summary>
    public int SampleRate { get; }

    /// <summary>Bytes per ADPCM block (all channels).</summary>
    public int BlockAlign { get; }

    /// <summary>Bits per sample; 4 for MS-ADPCM.</summary>
    public int BitsPerSample { get; }

    /// <summary>The raw ADPCM blocks.</summary>
    public byte[] Data { get; }
}
