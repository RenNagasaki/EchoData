using System;

namespace EchoData.Scd;

/// <summary>Interleaved 16-bit signed PCM in memory.</summary>
public sealed class PcmBuffer
{
    /// <summary>Creates a buffer; <paramref name="samples"/> is interleaved by channel.</summary>
    public PcmBuffer(short[] samples, int sampleRate, int channels)
    {
        if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        if (channels <= 0) throw new ArgumentOutOfRangeException(nameof(channels));
        Samples = samples ?? throw new ArgumentNullException(nameof(samples));
        SampleRate = sampleRate;
        Channels = channels;
    }

    /// <summary>Interleaved samples.</summary>
    public short[] Samples { get; }

    /// <summary>Sample rate in Hz.</summary>
    public int SampleRate { get; }

    /// <summary>Channel count.</summary>
    public int Channels { get; }

    /// <summary>Number of frames (one sample per channel).</summary>
    public int FrameCount => Samples.Length / Channels;

    /// <summary>Duration in seconds.</summary>
    public double Seconds => (double)FrameCount / SampleRate;
}
