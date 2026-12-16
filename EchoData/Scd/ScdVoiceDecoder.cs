using System;
using System.IO;

namespace EchoData.Scd;

/// <summary>Result of <see cref="ScdVoiceDecoder.DecodeFirstVoice(IByteSource, int)"/>.</summary>
public sealed class VoiceDecodeResult
{
    internal VoiceDecodeResult(PcmBuffer? voice, int skippedEntries, string? error)
    {
        Voice = voice;
        SkippedEntries = skippedEntries;
        Error = error;
    }

    /// <summary>Mono PCM at the requested rate, or null when no MS-ADPCM entry could be decoded.</summary>
    public PcmBuffer? Voice { get; }

    /// <summary>Entries passed over because they are not MS-ADPCM (OGG, empty, unknown) — for logging.</summary>
    public int SkippedEntries { get; }

    /// <summary>Why decoding failed (malformed SCD/ADPCM); null on success or when there was simply no ADPCM entry.</summary>
    public string? Error { get; }

    /// <summary>True when <see cref="Voice"/> is set.</summary>
    public bool Success => Voice != null;
}

/// <summary>
/// One-call entry point: SCD bytes → first MS-ADPCM entry → mono PCM at the target rate, all in
/// memory. Non-ADPCM entries are counted and skipped without reading their payload.
/// </summary>
public static class ScdVoiceDecoder
{
    /// <inheritdoc cref="DecodeFirstVoice(IByteSource, int)"/>
    public static VoiceDecodeResult DecodeFirstVoice(byte[] scd, int targetRate = PcmResampler.DefaultTargetRate) =>
        DecodeFirstVoice(new ByteArraySource(scd), targetRate);

    /// <summary>
    /// Decodes the first MS-ADPCM entry. Never throws for malformed data; see
    /// <see cref="VoiceDecodeResult.Error"/>.
    /// </summary>
    public static VoiceDecodeResult DecodeFirstVoice(IByteSource scd, int targetRate = PcmResampler.DefaultTargetRate)
    {
        if (scd == null) throw new ArgumentNullException(nameof(scd));
        if (targetRate <= 0) throw new ArgumentOutOfRangeException(nameof(targetRate));

        var skipped = 0;
        try
        {
            var file = ScdFile.Parse(scd);
            foreach (var entry in file.Entries)
            {
                if (!entry.IsDecodable)
                {
                    skipped++;
                    continue;
                }

                var pcm = MsAdpcmDecoder.Decode(file.ReadAdpcm(entry));
                return new VoiceDecodeResult(PcmResampler.ToMono(pcm, targetRate), skipped, null);
            }
            return new VoiceDecodeResult(null, skipped, null);
        }
        catch (InvalidDataException ex)
        {
            return new VoiceDecodeResult(null, skipped, ex.Message);
        }
    }
}
