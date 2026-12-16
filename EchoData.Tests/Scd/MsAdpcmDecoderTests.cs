using System.IO;
using EchoData.Scd;
using EchoData.Tests.Support;

namespace EchoData.Tests.Scd;

public class MsAdpcmDecoderTests
{
    /// <summary>One mono block: predictor, delta, sample1, sample2, then nibble bytes.</summary>
    private static byte[] MonoBlock(byte predictor, short delta, short s1, short s2, params byte[] nibbles)
    {
        var b = new List<byte> { predictor };
        b.AddRange(ScdTestBuilder.Int16(delta, true));
        b.AddRange(ScdTestBuilder.Int16(s1, true));
        b.AddRange(ScdTestBuilder.Int16(s2, true));
        b.AddRange(nibbles);
        return b.ToArray();
    }

    private static PcmBuffer DecodeMono(byte[] block, int sampleRate = 22050) =>
        MsAdpcmDecoder.Decode(new AdpcmClip(1, sampleRate, block.Length, 4, block));

    [Fact]
    public void Preamble_IsEmittedOlderSampleFirst()
    {
        var pcm = DecodeMono(MonoBlock(0, 16, s1: 100, s2: 50, 0x00));
        Assert.Equal(new short[] { 50, 100, 100, 100 }, pcm.Samples);
    }

    [Fact]
    public void ZeroNibbles_WithPredictor0_HoldTheLastSample()
    {
        var pcm = DecodeMono(MonoBlock(0, 64, s1: -300, s2: 0, 0x00, 0x00));
        Assert.All(pcm.Samples.Skip(1), s => Assert.Equal(-300, s));
    }

    [Fact]
    public void PositiveNibble_StepsByDelta_AndDeltaNeverDropsBelow16()
    {
        // nibble 1 → +delta; delta*230>>8 = 14 → clamped to 16, so each step adds 16.
        var pcm = DecodeMono(MonoBlock(0, 16, s1: 0, s2: 0, 0x11, 0x11));
        Assert.Equal(new short[] { 0, 0, 16, 32, 48, 64 }, pcm.Samples);
    }

    [Fact]
    public void NegativeNibble_IsTwosComplement()
    {
        // nibble 0xF = -1 → -delta (delta 32, then 32*230>>8 = 28).
        var pcm = DecodeMono(MonoBlock(0, 32, s1: 1000, s2: 0, 0xF0));
        Assert.Equal(new short[] { 0, 1000, 968, 968 }, pcm.Samples);
    }

    [Fact]
    public void Output_IsClampedToInt16()
    {
        var pcm = DecodeMono(MonoBlock(0, 30000, s1: 30000, s2: 0, 0x77));
        Assert.Equal(short.MaxValue, pcm.Samples[2]);
        Assert.Equal(short.MaxValue, pcm.Samples[3]);
    }

    [Fact]
    public void PredictorIndexAbove6_IsClamped()
    {
        var clamped = DecodeMono(MonoBlock(200, 16, s1: 500, s2: 400, 0x12, 0x34));
        var six = DecodeMono(MonoBlock(6, 16, s1: 500, s2: 400, 0x12, 0x34));
        Assert.Equal(six.Samples, clamped.Samples);
    }

    [Fact]
    public void Stereo_HighNibbleIsLeft_LowNibbleIsRight()
    {
        var block = new List<byte> { 0, 0 };                                    // predictors L, R
        block.AddRange(ScdTestBuilder.Int16(16, true)); block.AddRange(ScdTestBuilder.Int16(16, true));     // delta
        block.AddRange(ScdTestBuilder.Int16(10, true)); block.AddRange(ScdTestBuilder.Int16(-10, true));    // sample1
        block.AddRange(ScdTestBuilder.Int16(5, true)); block.AddRange(ScdTestBuilder.Int16(-5, true));      // sample2
        block.Add(0x1F);                                                         // L +16, R -16
        var bytes = block.ToArray();

        var pcm = MsAdpcmDecoder.Decode(new AdpcmClip(2, 44100, bytes.Length, 4, bytes));

        Assert.Equal(2, pcm.Channels);
        Assert.Equal(new short[] { 5, -5, 10, -10, 26, -26 }, pcm.Samples);
    }

    [Fact]
    public void TrailingPartialBlock_IsIgnored()
    {
        var block = MonoBlock(0, 16, 1, 1, 0x00, 0x00);
        var data = block.Concat(new byte[] { 0, 1, 2 }).ToArray();
        var pcm = MsAdpcmDecoder.Decode(new AdpcmClip(1, 22050, block.Length, 4, data));
        Assert.Equal(MsAdpcmDecoder.FramesPerBlock(block.Length, 1), pcm.FrameCount);
    }

    [Theory]
    [InlineData(3, 4, 36)]   // channels
    [InlineData(0, 4, 36)]
    [InlineData(1, 16, 36)]  // bits per sample
    [InlineData(1, 4, 7)]    // block align ≤ preamble
    [InlineData(2, 4, 14)]
    public void InvalidFormat_Throws(int channels, int bits, int blockAlign)
    {
        Assert.Throws<InvalidDataException>(() =>
            MsAdpcmDecoder.Decode(new AdpcmClip(channels, 22050, blockAlign, bits, new byte[blockAlign * 2])));
    }

    [Fact]
    public void FramesPerBlock_MatchesFfxivBlockSizes()
    {
        Assert.Equal(1012, MsAdpcmDecoder.FramesPerBlock(512, 1));
        Assert.Equal(500, MsAdpcmDecoder.FramesPerBlock(512, 2));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    public void RoundTrip_Sine_StaysCloseToOriginal(int predictor)
    {
        var original = AdpcmTestEncoder.Sine(22050, 440, 0.5);
        var encoded = AdpcmTestEncoder.EncodeMono(original, 256, predictor);

        var pcm = MsAdpcmDecoder.Decode(new AdpcmClip(1, 22050, 256, 4, encoded));

        Assert.True(pcm.FrameCount >= original.Length);
        double err = 0, sig = 0;
        for (var i = 0; i < original.Length; i++)
        {
            err += Math.Pow(pcm.Samples[i] - original[i], 2);
            sig += Math.Pow(original[i], 2);
        }
        var snrDb = 10 * Math.Log10(sig / err);
        Assert.True(snrDb > 20, $"SNR {snrDb:F1} dB");
    }
}
