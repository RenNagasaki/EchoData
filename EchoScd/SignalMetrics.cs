using System;
using System.Collections.Generic;
using System.Globalization;

namespace EchoScd;

/// <summary>Signal measurements of one mono voice clip. All values are scale-independent ratios or dB.</summary>
public sealed class SignalMetrics
{
    internal SignalMetrics(
        int sampleRate, double durationSeconds, double rmsDbfs, double peakAbs, double clippingRatio,
        double silenceRatio, double highBandEnergyRatio, double spectralFlatness,
        double spectralSlopeDbPerDecade, double spectralCentroidHz, double spectralRolloff85Hz)
    {
        SampleRate = sampleRate;
        DurationSeconds = durationSeconds;
        RmsDbfs = rmsDbfs;
        PeakAbs = peakAbs;
        ClippingRatio = clippingRatio;
        SilenceRatio = silenceRatio;
        HighBandEnergyRatio = highBandEnergyRatio;
        SpectralFlatness = spectralFlatness;
        SpectralSlopeDbPerDecade = spectralSlopeDbPerDecade;
        SpectralCentroidHz = spectralCentroidHz;
        SpectralRolloff85Hz = spectralRolloff85Hz;
    }

    /// <summary>Sample rate of the analysed signal in Hz.</summary>
    public int SampleRate { get; }

    /// <summary>Length of the whole clip (before trimming) in seconds.</summary>
    public double DurationSeconds { get; }

    /// <summary>Loudness as RMS of the active (trimmed) region in dB full scale; <see cref="double.NegativeInfinity"/> for digital silence.</summary>
    public double RmsDbfs { get; }

    /// <summary>Largest absolute sample value (0..1).</summary>
    public double PeakAbs { get; }

    /// <summary>Share of samples with |x| ≥ <see cref="SignalGateConfig.ClipLevel"/> (0..1).</summary>
    public double ClippingRatio { get; }

    /// <summary>Share of analysis frames whose RMS is below <see cref="SignalGateConfig.TrimThresholdAbs"/> (0..1).</summary>
    public double SilenceRatio { get; }

    /// <summary>Spectral energy above <see cref="SignalGateConfig.HighBandHz"/> divided by total energy (0..1).</summary>
    public double HighBandEnergyRatio { get; }

    /// <summary>Geometric / arithmetic mean of the magnitude spectrum (0..1; 1 = white noise).</summary>
    public double SpectralFlatness { get; }

    /// <summary>Least-squares slope of the magnitude spectrum (dB) over log10 frequency, 200–8000 Hz.</summary>
    public double SpectralSlopeDbPerDecade { get; }

    /// <summary>Power-weighted mean frequency in Hz.</summary>
    public double SpectralCentroidHz { get; }

    /// <summary>Frequency below which 85 % of the power lies, in Hz.</summary>
    public double SpectralRolloff85Hz { get; }
}

/// <summary>
/// Thresholds for <see cref="SignalAnalyzer"/>. Defaults are the start values of the old
/// <c>WavEffectGate</c> (echokraut-tools); they still have to be tuned against real clips.
/// </summary>
public sealed class SignalGateConfig
{
    /// <summary>Lower edge of the high band in Hz.</summary>
    public double HighBandHz { get; set; } = 6000.0;

    /// <summary>Minimum high-band share (below: dull / lowpassed).</summary>
    public double HighBandMin { get; set; } = 0.02;

    /// <summary>Maximum high-band share (above: harsh / over-processed).</summary>
    public double HighBandMax { get; set; } = 0.40;

    /// <summary>Minimum spectral flatness.</summary>
    public double FlatnessMin { get; set; } = 0.30;

    /// <summary>Maximum spectral flatness (noisy = effect); <c>null</c> disables the check.</summary>
    public double? FlatnessMax { get; set; } = 0.60;

    /// <summary>The slope must be at most this value (a flatter slope is too bright).</summary>
    public double SlopeMaxDbPerDecade { get; set; } = -10.0;

    /// <summary>Absolute level below which a sample counts as silence (trimming and silence ratio).</summary>
    public double TrimThresholdAbs { get; set; } = 0.01;

    /// <summary>Minimum length of the trimmed region in samples.</summary>
    public int MinActiveSamples { get; set; } = 256;

    /// <summary>Absolute level from which a sample counts as clipped.</summary>
    public double ClipLevel { get; set; } = 0.99;

    /// <summary>Frame length for the silence ratio in milliseconds.</summary>
    public int SilenceFrameMs { get; set; } = 20;
}

/// <summary>Outcome of <see cref="SignalAnalyzer.Evaluate(float[], int, SignalGateConfig)"/>.</summary>
public sealed class SignalGateResult
{
    internal SignalGateResult(SignalMetrics metrics, IReadOnlyList<string> violations)
    {
        Metrics = metrics;
        Violations = violations;
    }

    /// <summary>True when no spectral threshold is violated.</summary>
    public bool Pass => Violations.Count == 0;

    /// <summary>Measured values.</summary>
    public SignalMetrics Metrics { get; }

    /// <summary>One English log line per violated threshold (not user-facing).</summary>
    public IReadOnlyList<string> Violations { get; }
}

/// <summary>
/// Pure signal analysis for voice reference clips, ported from echokraut-tools'
/// <c>WavEffectGate</c> without NAudio and without file access. The spectral part is unchanged
/// (trim → centred window of at most 131072 samples → zero-mean, Hann, radix-2 FFT); loudness,
/// clipping and silence ratio are new.
/// </summary>
public static class SignalAnalyzer
{
    private const int MaxFftSamples = 131072;

    /// <summary>Measures a 16-bit buffer (downmixed to mono first).</summary>
    public static SignalMetrics Analyze(PcmBuffer pcm, SignalGateConfig? config = null)
    {
        if (pcm == null) throw new ArgumentNullException(nameof(pcm));
        var mono = PcmResampler.DownmixToMono(pcm.Samples, pcm.Channels);
        return Analyze(ToFloat(mono), pcm.SampleRate, config);
    }

    /// <summary>Measures mono 16-bit samples.</summary>
    public static SignalMetrics Analyze(short[] mono, int sampleRate, SignalGateConfig? config = null)
    {
        if (mono == null) throw new ArgumentNullException(nameof(mono));
        return Analyze(ToFloat(mono), sampleRate, config);
    }

    /// <summary>Measures mono float samples in the range −1..1.</summary>
    public static SignalMetrics Analyze(float[] mono, int sampleRate, SignalGateConfig? config = null)
    {
        if (mono == null) throw new ArgumentNullException(nameof(mono));
        if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        var cfg = config ?? new SignalGateConfig();

        var active = ExtractActiveRegion(mono, cfg.TrimThresholdAbs, cfg.MinActiveSamples);
        AnalyzeSpectrum(active, sampleRate, cfg.HighBandHz,
            out var highBand, out var flatness, out var slope, out var centroid, out var rolloff);

        double peak = 0;
        var clipped = 0;
        foreach (var s in mono)
        {
            var a = Math.Abs((double)s);
            if (a > peak) peak = a;
            if (a >= cfg.ClipLevel) clipped++;
        }

        return new SignalMetrics(
            sampleRate,
            mono.Length / (double)sampleRate,
            RmsDbfs(active),
            peak,
            mono.Length == 0 ? 0 : clipped / (double)mono.Length,
            SilenceRatio(mono, sampleRate, cfg),
            highBand, flatness, slope, centroid, rolloff);
    }

    /// <summary>Measures and applies the spectral thresholds (any violation fails).</summary>
    public static SignalGateResult Evaluate(float[] mono, int sampleRate, SignalGateConfig? config = null)
    {
        var cfg = config ?? new SignalGateConfig();
        return Check(Analyze(mono, sampleRate, cfg), cfg);
    }

    /// <summary>Measures and applies the spectral thresholds (any violation fails).</summary>
    public static SignalGateResult Evaluate(PcmBuffer pcm, SignalGateConfig? config = null)
    {
        var cfg = config ?? new SignalGateConfig();
        return Check(Analyze(pcm, cfg), cfg);
    }

    /// <summary>Applies the spectral thresholds of <paramref name="config"/> to existing metrics.</summary>
    public static SignalGateResult Check(SignalMetrics metrics, SignalGateConfig? config = null)
    {
        if (metrics == null) throw new ArgumentNullException(nameof(metrics));
        var cfg = config ?? new SignalGateConfig();
        var v = new List<string>();
        var inv = CultureInfo.InvariantCulture;

        if (metrics.HighBandEnergyRatio < cfg.HighBandMin)
            v.Add(string.Format(inv, "High-band too low: >{0:F0}Hz {1:P2} < {2:P2}", cfg.HighBandHz, metrics.HighBandEnergyRatio, cfg.HighBandMin));
        if (metrics.HighBandEnergyRatio > cfg.HighBandMax)
            v.Add(string.Format(inv, "High-band too high: >{0:F0}Hz {1:P2} > {2:P2}", cfg.HighBandHz, metrics.HighBandEnergyRatio, cfg.HighBandMax));
        if (metrics.SpectralFlatness < cfg.FlatnessMin)
            v.Add(string.Format(inv, "Flatness too low: {0:F3} < {1:F3}", metrics.SpectralFlatness, cfg.FlatnessMin));
        if (cfg.FlatnessMax.HasValue && metrics.SpectralFlatness > cfg.FlatnessMax.Value)
            v.Add(string.Format(inv, "Flatness too high: {0:F3} > {1:F3}", metrics.SpectralFlatness, cfg.FlatnessMax.Value));
        if (metrics.SpectralSlopeDbPerDecade > cfg.SlopeMaxDbPerDecade)
            v.Add(string.Format(inv, "Slope too flat/bright: {0:F2} dB/dec > {1:F2} dB/dec", metrics.SpectralSlopeDbPerDecade, cfg.SlopeMaxDbPerDecade));

        return new SignalGateResult(metrics, v);
    }

    // ---------- helpers ----------

    internal static float[] ToFloat(short[] s)
    {
        var f = new float[s.Length];
        for (var i = 0; i < s.Length; i++) f[i] = s[i] / 32768f;
        return f;
    }

    private static double RmsDbfs(float[] x)
    {
        if (x.Length == 0) return double.NegativeInfinity;
        double sum = 0;
        foreach (var s in x) sum += (double)s * s;
        var rms = Math.Sqrt(sum / x.Length);
        return rms > 0 ? 20.0 * Math.Log10(rms) : double.NegativeInfinity;
    }

    private static double SilenceRatio(float[] x, int sr, SignalGateConfig cfg)
    {
        var frame = Math.Max(1, sr * Math.Max(1, cfg.SilenceFrameMs) / 1000);
        var frames = 0;
        var silent = 0;
        for (var start = 0; start < x.Length; start += frame)
        {
            var len = Math.Min(frame, x.Length - start);
            double sum = 0;
            for (var i = 0; i < len; i++) sum += (double)x[start + i] * x[start + i];
            frames++;
            if (Math.Sqrt(sum / len) < cfg.TrimThresholdAbs) silent++;
        }
        return frames == 0 ? 0 : silent / (double)frames;
    }

    /// <summary>Same trimming as <c>WavEffectGate.ExtractActiveRegion</c>.</summary>
    internal static float[] ExtractActiveRegion(float[] x, double thrAbs, int minActive)
    {
        var n = x.Length;
        if (n == 0) return x;
        int first = -1, last = -1;
        for (var i = 0; i < n; i++) if (Math.Abs(x[i]) > thrAbs) { first = i; break; }
        if (first < 0) return x;
        for (var i = n - 1; i >= 0; i--) if (Math.Abs(x[i]) > thrAbs) { last = i; break; }
        var len = Math.Max(minActive, last - first + 1);
        if (len <= 0 || first + len > n) return x;
        var act = new float[len];
        Array.Copy(x, first, act, 0, len);
        return act;
    }

    private static void AnalyzeSpectrum(
        float[] xIn, int sr, double highBandHz,
        out double highBandRatio, out double flatness, out double slopeDbPerDec,
        out double centroidHz, out double rolloff85Hz)
    {
        highBandRatio = 0; flatness = 0; slopeDbPerDec = 0; centroidHz = 0; rolloff85Hz = 0;
        var nSrc = xIn.Length;
        if (nSrc < 2) return;

        var take = Math.Min(MaxFftSamples, nSrc);
        var start = nSrc > take ? (nSrc - take) / 2 : 0;
        var n = 1;
        while (n < take) n <<= 1;
        var copy = Math.Min(n, nSrc - start);

        double mean = 0;
        for (var i = 0; i < copy; i++) mean += xIn[start + i];
        mean /= Math.Max(1, copy);

        var re = new double[n];
        var im = new double[n];
        for (var i = 0; i < n; i++)
        {
            var xi = i < copy ? xIn[start + i] - mean : 0.0;
            var w = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * i / Math.Max(1, n - 1));
            re[i] = xi * w;
        }
        Fft(re, im);

        var bins = n / 2;
        var binHz = sr / (double)n;
        var nyq = sr / 2.0;
        var pow = new double[bins];
        for (var k = 0; k < bins; k++) pow[k] = re[k] * re[k] + im[k] * im[k];

        const int kStart = 1; // ignore DC
        double sumPow = 0;
        for (var k = kStart; k < bins; k++) sumPow += pow[k];
        if (sumPow <= 0) return;

        // flatness on magnitudes
        double sumLog = 0, sumLin = 0;
        var count = bins - kStart;
        for (var k = kStart; k < bins; k++)
        {
            var v = Math.Sqrt(pow[k] + 1e-20) + 1e-20;
            sumLog += Math.Log(v);
            sumLin += v;
        }
        var geo = Math.Exp(sumLog / Math.Max(1, count));
        var arith = sumLin / Math.Max(1, count);
        flatness = arith > 0 ? geo / arith : 0;

        double sumPowFreq = 0;
        for (var k = kStart; k < bins; k++) sumPowFreq += pow[k] * (k * binHz);
        centroidHz = sumPowFreq / sumPow;

        var target = 0.85 * sumPow;
        double acc = 0;
        var rollIdx = kStart;
        for (var k = kStart; k < bins; k++) { acc += pow[k]; if (acc >= target) { rollIdx = k; break; } }
        rolloff85Hz = Math.Max(0.0, Math.Min(nyq, rollIdx * binHz));

        if (nyq > highBandHz)
        {
            var kHigh = (int)Math.Floor(highBandHz / binHz);
            double eHigh = 0;
            for (var k = Math.Max(kStart, kHigh); k < bins; k++) eHigh += pow[k];
            highBandRatio = eHigh / sumPow;
        }

        // slope 200..8000 Hz in dB/decade
        var i0 = Math.Max(kStart, (int)Math.Ceiling(200.0 / binHz));
        var i1 = Math.Min(bins - 1, (int)Math.Floor(8000.0 / binHz));
        var l = Math.Max(0, i1 - i0 + 1);
        if (l > 10)
        {
            double sXX = 0, sXY = 0, sX = 0, sY = 0;
            for (var k = i0; k <= i1; k++)
            {
                var xx = Math.Log10(k * binHz + 1e-6);
                var yy = 20.0 * Math.Log10(Math.Sqrt(pow[k] + 1e-20));
                sXX += xx * xx; sXY += xx * yy; sX += xx; sY += yy;
            }
            var denom = l * sXX - sX * sX;
            slopeDbPerDec = Math.Abs(denom) > 1e-12 ? (l * sXY - sX * sY) / denom : 0.0;
        }
    }

    /// <summary>In-place iterative radix-2 FFT (unscaled; all metrics are scale-independent).</summary>
    internal static void Fft(double[] re, double[] im)
    {
        var n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j |= bit;
            if (i < j)
            {
                var t = re[i]; re[i] = re[j]; re[j] = t;
                t = im[i]; im[i] = im[j]; im[j] = t;
            }
        }
        for (var len = 2; len <= n; len <<= 1)
        {
            var ang = -2.0 * Math.PI / len;
            double wRe = Math.Cos(ang), wIm = Math.Sin(ang);
            for (var i = 0; i < n; i += len)
            {
                double cRe = 1, cIm = 0;
                for (var k = 0; k < len / 2; k++)
                {
                    int a = i + k, b = i + k + len / 2;
                    var tRe = re[b] * cRe - im[b] * cIm;
                    var tIm = re[b] * cIm + im[b] * cRe;
                    re[b] = re[a] - tRe; im[b] = im[a] - tIm;
                    re[a] += tRe; im[a] += tIm;
                    var nRe = cRe * wRe - cIm * wIm;
                    cIm = cRe * wIm + cIm * wRe;
                    cRe = nRe;
                }
            }
        }
    }
}
