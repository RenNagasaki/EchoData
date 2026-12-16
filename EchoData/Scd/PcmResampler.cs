using System;

namespace EchoData.Scd;

/// <summary>
/// Sample-rate conversion and downmix for 16-bit PCM, in memory. Hann-windowed sinc kernel
/// (default 16 taps per side); on downsampling the cutoff drops to the destination Nyquist so
/// content above it is filtered out before decimation.
/// </summary>
public static class PcmResampler
{
    /// <summary>Default target for zero-shot references (EchokrauTTS expects 24 kHz mono).</summary>
    public const int DefaultTargetRate = 24000;

    /// <summary>
    /// Resamples mono <paramref name="src"/> from <paramref name="srcRate"/> to
    /// <paramref name="dstRate"/>. Returns a copy when the rates match.
    /// </summary>
    public static short[] Resample(short[] src, int srcRate, int dstRate, int taps = 16)
    {
        if (src == null) throw new ArgumentNullException(nameof(src));
        if (srcRate <= 0) throw new ArgumentOutOfRangeException(nameof(srcRate));
        if (dstRate <= 0) throw new ArgumentOutOfRangeException(nameof(dstRate));
        if (taps < 1) throw new ArgumentOutOfRangeException(nameof(taps));
        if (src.Length == 0) return new short[0];
        if (srcRate == dstRate) return (short[])src.Clone();

        var dstLen = (int)((long)src.Length * dstRate / srcRate);
        var dst = new short[dstLen];

        var cutoff = Math.Min(0.5, 0.5 * dstRate / srcRate);
        var twoPiCutoff = 2.0 * Math.PI * cutoff;
        var piOverTaps = Math.PI / taps;

        for (var i = 0; i < dstLen; i++)
        {
            var srcPos = (double)i * srcRate / dstRate;
            var center = (int)Math.Floor(srcPos);
            var frac = srcPos - center;

            double sum = 0, norm = 0;
            for (var j = -taps + 1; j <= taps; j++)
            {
                var idx = center + j;
                if (idx < 0 || idx >= src.Length) continue;
                var x = j - frac;
                if (Math.Abs(x) > taps) continue;
                var sinc = Math.Abs(x) < 1e-9 ? 2.0 * cutoff : Math.Sin(twoPiCutoff * x) / (Math.PI * x);
                var k = sinc * 0.5 * (1.0 + Math.Cos(piOverTaps * x));
                sum += src[idx] * k;
                norm += k;
            }

            var v = norm > 1e-9 ? sum / norm : sum;
            dst[i] = (short)MsAdpcmDecoder.Clamp16((int)Math.Round(v));
        }

        return dst;
    }

    /// <summary>Averages interleaved channels to mono; returns the input when already mono.</summary>
    public static short[] DownmixToMono(short[] interleaved, int channels)
    {
        if (interleaved == null) throw new ArgumentNullException(nameof(interleaved));
        if (channels <= 0) throw new ArgumentOutOfRangeException(nameof(channels));
        if (channels == 1) return interleaved;
        var frames = interleaved.Length / channels;
        var mono = new short[frames];
        for (var f = 0; f < frames; f++)
        {
            var sum = 0;
            for (var c = 0; c < channels; c++) sum += interleaved[f * channels + c];
            mono[f] = (short)(sum / channels);
        }
        return mono;
    }

    /// <summary>Downmixes <paramref name="pcm"/> to mono and resamples it to <paramref name="dstRate"/>.</summary>
    public static PcmBuffer ToMono(PcmBuffer pcm, int dstRate = DefaultTargetRate)
    {
        if (pcm == null) throw new ArgumentNullException(nameof(pcm));
        var mono = DownmixToMono(pcm.Samples, pcm.Channels);
        return new PcmBuffer(Resample(mono, pcm.SampleRate, dstRate), dstRate, 1);
    }
}
