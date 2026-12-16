# EchoData.Scd

SCD voice reader and voice sample helpers. Hard constraints: root `CLAUDE.md` > Hard constraints.

## Types
  - `IByteSource` / `ByteArraySource` – every read goes through here (bounds-checked → `InvalidDataException`).
  - `ScdFile.Parse` – headers + entry table only → `ScdEntryInfo` list. `ReadAdpcm(entry)` reads
    WAVEFORMATEX (always LE) + blocks and throws `InvalidOperationException` for non-ADPCM entries
    *before* any payload read. Container ints may be LE or BE (detected via version 2/3).
  - `MsAdpcmDecoder.Decode(AdpcmClip)` – 7 default coefficient pairs, trailing partial block ignored.
  - `PcmResampler` – Hann-windowed sinc resample, downmix, `ToMono(pcm, 24000)`.
  - `ScdVoiceDecoder.DecodeFirstVoice` – one call: first ADPCM entry → mono 24 kHz; never throws on
    malformed data (`Error`), counts skipped entries (`SkippedEntries`) for logging.
  - `SignalAnalyzer` – signal metrics on `float[]`/`short[]`/`PcmBuffer` (own radix-2 FFT, no NAudio):
    RMS dBFS (trimmed region), peak, clipping ratio (≥ 0.99), silence ratio (20 ms frames), high-band
    share, flatness, slope, centroid, rolloff. `Check` applies the library's own start thresholds (`SignalGateConfig`
    defaults, still to be tuned; loudness/clipping/silence have no thresholds yet, score input only).
  - `SpeechTextFilter.IsSpeech(text, "EN|DE|FR|JA")` – port of 5f876ee; also rejects whole-line `(…)` cues.
  - `SampleSelector.PickDiverse` – duration-spread pick (5f876ee).
  - `VoiceActorSplits` + `VoiceActorSplitsFile` (schema v2, key **NPC name + language**). No JSON in
    the library: callers deserialize (embedded + local override is their job) and call `Build`.
    `LatestEpoch`/`IsLatestEpoch` implement plan F4 (always newest epoch).
  - Why text/JSON code lives here and not in the plugin: it is pure, dependency-free logic that is
    tested here without Dalamud, next to the decoder it filters clips for.
