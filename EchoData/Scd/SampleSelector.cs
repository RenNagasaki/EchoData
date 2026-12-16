using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoData.Scd;

/// <summary>Picks reference clips. Ported from Echokraut <c>VoiceExtractSampleSelector</c> (commit 5f876ee).</summary>
public static class SampleSelector
{
    /// <summary>
    /// Picks up to <paramref name="n"/> clips spread over the duration range so 2–3 references
    /// cover short, medium and long lines (varied prosody). Deterministic: sorts by duration and
    /// takes evenly spaced picks including shortest and longest; for <c>n == 1</c> the median clip.
    /// With <c>clips.Count &lt;= n</c> all clips are returned, sorted by duration.
    /// </summary>
    public static List<T> PickDiverse<T>(IReadOnlyList<T> clips, int n, Func<T, double> lengthSec)
    {
        if (clips == null) throw new ArgumentNullException(nameof(clips));
        if (lengthSec == null) throw new ArgumentNullException(nameof(lengthSec));
        if (n <= 0 || clips.Count == 0) return new List<T>();

        var sorted = clips.OrderBy(lengthSec).ToList();
        if (sorted.Count <= n) return sorted;
        if (n == 1) return new List<T> { sorted[sorted.Count / 2] };

        var result = new List<T>(n);
        for (var i = 0; i < n; i++)
        {
            var idx = (int)Math.Round(i * (sorted.Count - 1) / (double)(n - 1));
            result.Add(sorted[idx]);
        }
        return result;
    }
}
