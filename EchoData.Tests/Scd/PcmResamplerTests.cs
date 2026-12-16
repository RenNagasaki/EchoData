using EchoData.Scd;
using EchoData.Tests.Support;

namespace EchoData.Tests.Scd;

public class PcmResamplerTests
{
    private static double Rms(short[] s, int skip = 64) =>
        Math.Sqrt(s.Skip(skip).Take(s.Length - 2 * skip).Select(v => (double)v * v).Average());

    private static int ZeroCrossings(short[] s) =>
        Enumerable.Range(1, s.Length - 1).Count(i => (s[i - 1] < 0) != (s[i] < 0));

    [Fact]
    public void SameRate_ReturnsCopy()
    {
        var src = new short[] { 1, 2, 3 };
        var dst = PcmResampler.Resample(src, 24000, 24000);
        Assert.Equal(src, dst);
        Assert.NotSame(src, dst);
    }

    [Fact]
    public void Empty_ReturnsEmpty()
    {
        Assert.Empty(PcmResampler.Resample(Array.Empty<short>(), 44100, 24000));
    }

    [Theory]
    [InlineData(44100, 24000)]
    [InlineData(22050, 24000)]
    [InlineData(48000, 24000)]
    public void Length_ScalesWithRateRatio(int from, int to)
    {
        var src = new short[from];
        Assert.Equal(to, PcmResampler.Resample(src, from, to).Length);
    }

    [Fact]
    public void DcLevel_IsPreserved()
    {
        var src = Enumerable.Repeat((short)1234, 4410).ToArray();
        var dst = PcmResampler.Resample(src, 44100, 24000);
        Assert.All(dst.Skip(20).Take(dst.Length - 40), v => Assert.InRange(v, 1230, 1238));
    }

    [Theory]
    [InlineData(44100, 24000)]
    [InlineData(22050, 24000)]
    public void InBandTone_KeepsFrequencyAndLevel(int from, int to)
    {
        var src = AdpcmTestEncoder.Sine(from, 500, 1.0);
        var dst = PcmResampler.Resample(src, from, to);

        Assert.InRange(ZeroCrossings(dst), 995, 1005);          // 500 Hz → ~1000 crossings per second
        Assert.InRange(Rms(dst) / Rms(src), 0.95, 1.05);
    }

    [Fact]
    public void ToneAboveNewNyquist_IsAttenuated()
    {
        var src = AdpcmTestEncoder.Sine(44100, 10000, 0.5);
        var dst = PcmResampler.Resample(src, 44100, 16000);      // Nyquist 8 kHz
        Assert.True(Rms(dst) < 0.1 * Rms(src), $"ratio {Rms(dst) / Rms(src):F3}");
    }

    [Fact]
    public void DownmixToMono_AveragesChannels()
    {
        Assert.Equal(new short[] { 0, 150 }, PcmResampler.DownmixToMono(new short[] { 100, -100, 100, 200 }, 2));
    }

    [Fact]
    public void DownmixToMono_PassesMonoThrough()
    {
        var mono = new short[] { 1, 2 };
        Assert.Same(mono, PcmResampler.DownmixToMono(mono, 1));
    }

    [Fact]
    public void ToMono_ProducesMonoAtTargetRate()
    {
        var stereo = new PcmBuffer(new short[44100 * 2], 44100, 2);
        var mono = PcmResampler.ToMono(stereo);
        Assert.Equal(1, mono.Channels);
        Assert.Equal(24000, mono.SampleRate);
        Assert.Equal(24000, mono.FrameCount);
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => PcmResampler.Resample(null!, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PcmResampler.Resample(new short[1], 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PcmResampler.Resample(new short[1], 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PcmResampler.Resample(new short[1], 1, 2, taps: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PcmResampler.DownmixToMono(new short[1], 0));
    }
}
