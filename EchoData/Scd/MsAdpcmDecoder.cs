using System;
using System.IO;

namespace EchoData.Scd;

/// <summary>
/// Microsoft ADPCM → 16-bit PCM, in memory. Uses the seven standard coefficient pairs: FFXIV's SCD
/// entries carry a bare 16-byte WAVEFORMATEX without the ADPCMWAVEFORMAT coefficient table (which
/// is also what ffmpeg's <c>adpcm_ms</c> assumes). A trailing partial block is ignored.
/// </summary>
public static class MsAdpcmDecoder
{
    private static readonly int[] Coef1 = { 256, 512, 0, 192, 240, 460, 392 };
    private static readonly int[] Coef2 = { 0, -256, 0, 64, 0, -208, -232 };

    internal static readonly int[] AdaptationTable =
    {
        230, 230, 230, 230, 307, 409, 512, 614,
        768, 614, 512, 409, 307, 230, 230, 230,
    };

    /// <summary>Coefficient pair for a (clamped) predictor index; shared with the test encoder.</summary>
    internal static (int c1, int c2) Coefficients(int predictor) =>
        (Coef1[Math.Min(predictor, 6)], Coef2[Math.Min(predictor, 6)]);

    /// <summary>Number of frames each full block decodes to.</summary>
    public static int FramesPerBlock(int blockAlign, int channels) =>
        (blockAlign - 7 * channels) * 2 / channels + 2;

    /// <summary>
    /// Decodes <paramref name="clip"/> to interleaved PCM. Throws <see cref="InvalidDataException"/>
    /// for formats that are not valid MS-ADPCM (bits ≠ 4, channels ∉ {1,2}, block too small).
    /// </summary>
    public static PcmBuffer Decode(AdpcmClip clip)
    {
        if (clip == null) throw new ArgumentNullException(nameof(clip));
        var channels = clip.Channels;
        var blockAlign = clip.BlockAlign;
        if (channels < 1 || channels > 2) throw new InvalidDataException($"MS-ADPCM channel count {channels}.");
        if (clip.BitsPerSample != 4) throw new InvalidDataException($"MS-ADPCM bits per sample {clip.BitsPerSample}.");
        if (blockAlign <= 7 * channels) throw new InvalidDataException($"MS-ADPCM block align {blockAlign}.");
        if (clip.SampleRate <= 0) throw new InvalidDataException($"MS-ADPCM sample rate {clip.SampleRate}.");

        var data = clip.Data;
        var framesPerBlock = FramesPerBlock(blockAlign, channels);
        var blockCount = data.Length / blockAlign;
        var output = new short[blockCount * framesPerBlock * channels];
        var o = 0;

        var c1 = new int[2];
        var c2 = new int[2];
        var delta = new int[2];
        var s1 = new int[2];
        var s2 = new int[2];

        for (var b = 0; b < blockCount; b++)
        {
            var p = b * blockAlign;
            for (var c = 0; c < channels; c++)
            {
                var (k1, k2) = Coefficients(data[p++]);
                c1[c] = k1;
                c2[c] = k2;
            }
            for (var c = 0; c < channels; c++) { delta[c] = ReadInt16Le(data, p); p += 2; }
            for (var c = 0; c < channels; c++) { s1[c] = ReadInt16Le(data, p); p += 2; }
            for (var c = 0; c < channels; c++) { s2[c] = ReadInt16Le(data, p); p += 2; }

            // Preamble in playback order: the older sample first.
            for (var c = 0; c < channels; c++) output[o++] = (short)s2[c];
            for (var c = 0; c < channels; c++) output[o++] = (short)s1[c];

            var end = (b + 1) * blockAlign;
            if (channels == 1)
            {
                // Mono: high nibble first, then low nibble.
                for (; p < end; p++)
                {
                    output[o++] = DecodeNibble(data[p] >> 4, 0, c1, c2, delta, s1, s2);
                    output[o++] = DecodeNibble(data[p] & 0x0F, 0, c1, c2, delta, s1, s2);
                }
            }
            else
            {
                // Stereo: high nibble = left, low nibble = right of the same frame.
                for (; p < end; p++)
                {
                    output[o++] = DecodeNibble(data[p] >> 4, 0, c1, c2, delta, s1, s2);
                    output[o++] = DecodeNibble(data[p] & 0x0F, 1, c1, c2, delta, s1, s2);
                }
            }
        }

        return new PcmBuffer(output, clip.SampleRate, channels);
    }

    private static short DecodeNibble(int nibble, int c, int[] c1, int[] c2, int[] delta, int[] s1, int[] s2)
    {
        var predictor = (s1[c] * c1[c] + s2[c] * c2[c]) >> 8;
        var signed = (nibble & 0x08) != 0 ? nibble - 16 : nibble;
        var sample = Clamp16(predictor + signed * delta[c]);

        delta[c] = (delta[c] * AdaptationTable[nibble]) >> 8;
        if (delta[c] < 16) delta[c] = 16;

        s2[c] = s1[c];
        s1[c] = sample;
        return (short)sample;
    }

    internal static int Clamp16(int v) => v > short.MaxValue ? short.MaxValue : v < short.MinValue ? short.MinValue : v;

    private static int ReadInt16Le(byte[] b, int o) => (short)(b[o] | (b[o + 1] << 8));
}
