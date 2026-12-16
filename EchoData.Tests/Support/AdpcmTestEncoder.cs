using EchoData.Scd;

namespace EchoData.Tests.Support;

/// <summary>
/// Minimal MS-ADPCM encoder for tests (mono, fixed predictor, greedy nibble choice). It mirrors the
/// decoder's state update, so encode → decode reproduces the signal up to quantisation error.
/// </summary>
internal static class AdpcmTestEncoder
{
    public static byte[] EncodeMono(short[] pcm, int blockAlign, int predictor = 0)
    {
        var framesPerBlock = MsAdpcmDecoder.FramesPerBlock(blockAlign, 1);
        var blocks = (pcm.Length + framesPerBlock - 1) / framesPerBlock;
        var output = new byte[blocks * blockAlign];
        var (c1, c2) = MsAdpcmDecoder.Coefficients(predictor);

        for (var b = 0; b < blocks; b++)
        {
            short At(int i) => i < pcm.Length ? pcm[i] : (short)0;
            var basis = b * framesPerBlock;
            int s2 = At(basis), s1 = At(basis + 1), delta = 16;
            var p = b * blockAlign;
            output[p++] = (byte)predictor;
            WriteInt16(output, ref p, (short)delta);
            WriteInt16(output, ref p, (short)s1);
            WriteInt16(output, ref p, (short)s2);

            var frame = basis + 2;
            for (; p < (b + 1) * blockAlign; p++)
            {
                var hi = EncodeNibble(At(frame++), c1, c2, ref delta, ref s1, ref s2);
                var lo = EncodeNibble(At(frame++), c1, c2, ref delta, ref s1, ref s2);
                output[p] = (byte)((hi << 4) | lo);
            }
        }
        return output;
    }

    private static int EncodeNibble(short target, int c1, int c2, ref int delta, ref int s1, ref int s2)
    {
        var predictor = (s1 * c1 + s2 * c2) >> 8;
        var q = (int)Math.Round((double)(target - predictor) / delta);
        q = Math.Clamp(q, -8, 7);
        var nibble = q & 0x0F;

        var sample = MsAdpcmDecoder.Clamp16(predictor + q * delta);
        delta = Math.Max(16, (delta * MsAdpcmDecoder.AdaptationTable[nibble]) >> 8);
        s2 = s1;
        s1 = sample;
        return nibble;
    }

    private static void WriteInt16(byte[] buf, ref int p, short v)
    {
        buf[p++] = (byte)v;
        buf[p++] = (byte)(v >> 8);
    }

    public static short[] Sine(int sampleRate, double hz, double seconds, double amplitude = 8000)
    {
        var n = (int)(sampleRate * seconds);
        var s = new short[n];
        for (var i = 0; i < n; i++) s[i] = (short)Math.Round(amplitude * Math.Sin(2 * Math.PI * hz * i / sampleRate));
        return s;
    }
}
