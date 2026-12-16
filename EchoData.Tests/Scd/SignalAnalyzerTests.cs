using EchoData.Scd;

namespace EchoData.Tests.Scd;

/// <summary>Synthetic signals only (sine, seeded noise, silence).</summary>
public class SignalAnalyzerTests
{
    private const int Sr = 24000;

    private static float[] Sine(double hz, double amp, double seconds, int sr = Sr) =>
        Enumerable.Range(0, (int)(seconds * sr)).Select(i => (float)(amp * Math.Sin(2 * Math.PI * hz * i / sr))).ToArray();

    private static float[] Noise(double amp, double seconds, int seed = 1, int sr = Sr)
    {
        var rng = new Random(seed);
        return Enumerable.Range(0, (int)(seconds * sr)).Select(_ => (float)(amp * (rng.NextDouble() * 2 - 1))).ToArray();
    }

    // Pink-ish "voice-like" spectrum: harmonics of 150 Hz with 1/k amplitude.
    private static float[] Harmonics(double seconds, int sr = Sr)
    {
        var n = (int)(seconds * sr);
        var x = new float[n];
        for (var k = 1; k * 150 < sr / 2; k++)
            for (var i = 0; i < n; i++)
                x[i] += (float)(0.3 / k * Math.Sin(2 * Math.PI * 150 * k * i / sr + k));
        return x;
    }

    [Fact]
    public void Fft_MatchesNaiveDft()
    {
        var rng = new Random(7);
        var re = Enumerable.Range(0, 16).Select(_ => rng.NextDouble()).ToArray();
        var im = new double[16];
        var src = (double[])re.Clone();
        SignalAnalyzer.Fft(re, im);
        for (var k = 0; k < 16; k++)
        {
            double r = 0, j = 0;
            for (var t = 0; t < 16; t++)
            {
                r += src[t] * Math.Cos(-2 * Math.PI * k * t / 16);
                j += src[t] * Math.Sin(-2 * Math.PI * k * t / 16);
            }
            Assert.Equal(r, re[k], 9);
            Assert.Equal(j, im[k], 9);
        }
    }

    [Fact]
    public void Sine_Rms_IsMinus3dBBelowAmplitude()
    {
        var m = SignalAnalyzer.Analyze(Sine(440, 0.5, 1), Sr);
        Assert.Equal(20 * Math.Log10(0.5 / Math.Sqrt(2)), m.RmsDbfs, 1);
        Assert.Equal(0.5, m.PeakAbs, 2);
        Assert.Equal(0, m.ClippingRatio);
        Assert.Equal(1.0, m.DurationSeconds, 6);
    }

    [Fact]
    public void Sine_SpectralCentroidAndRolloff_NearTone()
    {
        var m = SignalAnalyzer.Analyze(Sine(1000, 0.5, 1), Sr);
        Assert.InRange(m.SpectralCentroidHz, 950, 1050);
        Assert.InRange(m.SpectralRolloff85Hz, 950, 1050);
        Assert.Equal(0, m.HighBandEnergyRatio, 3);
        Assert.True(m.SpectralFlatness < 0.1, $"flatness {m.SpectralFlatness}");
    }

    [Fact]
    public void WhiteNoise_IsFlat_AndHasLargeHighBandShare()
    {
        var m = SignalAnalyzer.Analyze(Noise(0.5, 1), Sr);
        Assert.True(m.SpectralFlatness > 0.7, $"flatness {m.SpectralFlatness}");
        // 6 kHz..12 kHz of a 12 kHz band ≈ 50 %.
        Assert.InRange(m.HighBandEnergyRatio, 0.45, 0.55);
        Assert.InRange(m.SpectralSlopeDbPerDecade, -3, 3);
    }

    [Fact]
    public void Harmonics_HaveFallingSlope()
    {
        var m = SignalAnalyzer.Analyze(Harmonics(1), Sr);
        Assert.True(m.SpectralSlopeDbPerDecade < -10, $"slope {m.SpectralSlopeDbPerDecade}");
    }

    [Fact]
    public void Clipping_CountsSamplesAtFullScale()
    {
        var x = Sine(200, 1.5, 1).Select(v => Math.Max(-1f, Math.Min(1f, v))).ToArray();
        var m = SignalAnalyzer.Analyze(x, Sr);
        Assert.True(m.ClippingRatio > 0.3, $"clip {m.ClippingRatio}");
        Assert.Equal(1.0, m.PeakAbs, 6);
    }

    [Fact]
    public void SilenceRatio_HalfSilentClip()
    {
        var x = new float[Sr].Concat(Sine(300, 0.5, 1)).ToArray();
        var m = SignalAnalyzer.Analyze(x, Sr);
        Assert.InRange(m.SilenceRatio, 0.48, 0.52);
        // Loudness is measured on the trimmed region, so leading silence does not lower it.
        Assert.Equal(20 * Math.Log10(0.5 / Math.Sqrt(2)), m.RmsDbfs, 1);
    }

    [Fact]
    public void DigitalSilence_YieldsZeroMetrics_NoException()
    {
        var m = SignalAnalyzer.Analyze(new float[Sr], Sr);
        Assert.Equal(double.NegativeInfinity, m.RmsDbfs);
        Assert.Equal(1.0, m.SilenceRatio);
        Assert.Equal(0, m.SpectralFlatness);
        Assert.Equal(0, m.HighBandEnergyRatio);
    }

    [Fact]
    public void Empty_DoesNotThrow()
    {
        var m = SignalAnalyzer.Analyze(Array.Empty<float>(), Sr);
        Assert.Equal(0, m.DurationSeconds);
        Assert.Equal(0, m.SilenceRatio);
    }

    [Fact]
    public void ShortAndPcmBufferOverloads_MatchFloat()
    {
        var f = Sine(500, 0.25, 0.5);
        var s = f.Select(v => (short)Math.Round(v * 32768)).ToArray();
        var a = SignalAnalyzer.Analyze(SignalAnalyzer.ToFloat(s), Sr);
        var b = SignalAnalyzer.Analyze(s, Sr);
        var stereo = s.SelectMany(v => new[] { v, v }).ToArray();
        var c = SignalAnalyzer.Analyze(new PcmBuffer(stereo, Sr, 2));
        Assert.Equal(a.RmsDbfs, b.RmsDbfs, 9);
        Assert.Equal(a.SpectralCentroidHz, c.SpectralCentroidHz, 3);
    }

    [Fact]
    public void ScaleIndependent_SpectralMetrics()
    {
        var loud = SignalAnalyzer.Analyze(Harmonics(1), Sr);
        var quiet = SignalAnalyzer.Analyze(Harmonics(1).Select(v => v * 0.25f).ToArray(), Sr);
        Assert.Equal(loud.SpectralFlatness, quiet.SpectralFlatness, 6);
        Assert.Equal(loud.HighBandEnergyRatio, quiet.HighBandEnergyRatio, 6);
        Assert.Equal(loud.SpectralSlopeDbPerDecade, quiet.SpectralSlopeDbPerDecade, 3);
    }

    [Fact]
    public void ExtractActiveRegion_TrimsSilenceAndKeepsMinimum()
    {
        var x = new float[1000];
        x[500] = 0.5f;
        var act = SignalAnalyzer.ExtractActiveRegion(x, 0.01, 256);
        Assert.Equal(256, act.Length);
        Assert.Equal(0.5f, act[0]);
        // Too close to the end for the minimum length → untouched input.
        x[500] = 0; x[900] = 0.5f;
        Assert.Same(x, SignalAnalyzer.ExtractActiveRegion(x, 0.01, 256));
    }

    [Fact]
    public void Check_DefaultThresholds_AreTheDocumentedStartValues()
    {
        var cfg = new SignalGateConfig();
        Assert.Equal(6000.0, cfg.HighBandHz);
        Assert.Equal(0.02, cfg.HighBandMin);
        Assert.Equal(0.40, cfg.HighBandMax);
        Assert.Equal(0.30, cfg.FlatnessMin);
        Assert.Equal(0.60, cfg.FlatnessMax);
        Assert.Equal(-10.0, cfg.SlopeMaxDbPerDecade);
        Assert.Equal(0.01, cfg.TrimThresholdAbs);
        Assert.Equal(256, cfg.MinActiveSamples);
    }

    [Fact]
    public void Evaluate_WhiteNoise_FailsFlatSlopeAndHighBand()
    {
        var r = SignalAnalyzer.Evaluate(Noise(0.5, 1), Sr);
        Assert.False(r.Pass);
        Assert.Contains(r.Violations, v => v.StartsWith("High-band too high"));
        Assert.Contains(r.Violations, v => v.StartsWith("Flatness too high"));
        Assert.Contains(r.Violations, v => v.StartsWith("Slope too flat"));
    }

    [Fact]
    public void Evaluate_PureSine_FailsLowHighBandAndLowFlatness()
    {
        var r = SignalAnalyzer.Evaluate(new PcmBuffer(Sine(1000, 0.5, 1).Select(v => (short)(v * 32767)).ToArray(), Sr, 1));
        Assert.Contains(r.Violations, v => v.StartsWith("High-band too low"));
        Assert.Contains(r.Violations, v => v.StartsWith("Flatness too low"));
    }

    [Fact]
    public void Check_DisabledFlatnessMax_IsNotReported()
    {
        var m = SignalAnalyzer.Analyze(Noise(0.5, 1), Sr);
        var r = SignalAnalyzer.Check(m, new SignalGateConfig { FlatnessMax = null });
        Assert.DoesNotContain(r.Violations, v => v.StartsWith("Flatness too high"));
    }

    [Fact]
    public void Check_AllWithinLimits_Passes()
    {
        var m = SignalAnalyzer.Analyze(Harmonics(1), Sr);
        var cfg = new SignalGateConfig
        {
            HighBandMin = 0, HighBandMax = 1, FlatnessMin = 0, FlatnessMax = 1, SlopeMaxDbPerDecade = 100,
        };
        var r = SignalAnalyzer.Check(m, cfg);
        Assert.True(r.Pass);
        Assert.Empty(r.Violations);
        Assert.Same(m, r.Metrics);
    }
}
