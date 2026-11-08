# echoscd

Small netstandard2.0 library (AGPL-3.0) that turns an FFXIV `.scd` voice file **in memory** into
mono 16-bit PCM for a zero-shot TTS reference. Shared by the Echokraut plugin and echokraut-tools
(planned: added there as a git submodule). Plan and legal framing:
`../echokraut/docs/plans/game-voice-reference.md` (§2.3, §5.4, F6). Byte layout:
`../echokraut-tools/docs/AUDIO-EXTRACTION.md`.

## Hard constraints
- **MS-ADPCM only.** OGG entries are recognised from their 32-byte entry header and skipped; their
  payload is never read. **No decryption code of any kind** (no `ScdOggEntry`, no XOR, no crypt types).
- **Nothing is written to disk.** No WAV writer, no file output — callers get `PcmBuffer` objects.
- Enforced by tests (`OggNeverReadTests`: a byte source that throws when an OGG body is touched,
  plus reflection checks for forbidden type/member names) and by a source grep in `verify.js`
  (exit 4). The grep also hits comments — describe OGG as "Ogg-coded", don't name the codec family.

## Structure
- `EchoScd/` – library, no dependencies, no DI (pure functions + small value types).
  - `IByteSource` / `ByteArraySource` – every read goes through here (bounds-checked → `InvalidDataException`).
  - `ScdFile.Parse` – headers + entry table only → `ScdEntryInfo` list. `ReadAdpcm(entry)` reads
    WAVEFORMATEX (always LE) + blocks and throws `InvalidOperationException` for non-ADPCM entries
    *before* any payload read. Container ints may be LE or BE (detected via version 2/3).
  - `MsAdpcmDecoder.Decode(AdpcmClip)` – 7 default coefficient pairs, trailing partial block ignored.
  - `PcmResampler` – Hann-windowed sinc resample, downmix, `ToMono(pcm, 24000)`.
  - `ScdVoiceDecoder.DecodeFirstVoice` – one call: first ADPCM entry → mono 24 kHz; never throws on
    malformed data (`Error`), counts skipped entries (`SkippedEntries`) for logging.
  - `SignalAnalyzer` – `WavEffectGate` port on `float[]`/`short[]`/`PcmBuffer` (own radix-2 FFT, no NAudio):
    RMS dBFS (trimmed region), peak, clipping ratio (≥ 0.99), silence ratio (20 ms frames), high-band
    share, flatness, slope, centroid, rolloff. `Check` applies the old gate thresholds (`SignalGateConfig`
    defaults = WavEffectGate start values; loudness/clipping/silence have no thresholds yet, score input only).
  - `SpeechTextFilter.IsSpeech(text, "EN|DE|FR|JA")` – port of 5f876ee; also rejects whole-line `(…)` cues.
  - `SampleSelector.PickDiverse` – duration-spread pick (5f876ee).
  - `VoiceActorSplits` + `VoiceActorSplitsFile` (schema v2, key **NPC name + language**). No JSON in
    the library: callers deserialize (embedded + local override is their job) and call `Build`.
    `LatestEpoch`/`IsLatestEpoch` implement plan F4 (always newest epoch).
  - Why text/JSON code lives here and not in the plugin: plugin (ranking, §4) and tools (training
    set, §7) need identical filtering/epochs; keeping it here avoids a second copy.
- `EchoScd.Tests/` – xUnit (net10.0), **synthetic SCD buffers only, never real game data**.
  `Support/ScdTestBuilder` (builds SCDs, exposes entry body ranges), `AdpcmTestEncoder` (round-trip),
  `GuardedByteSource`.

## Build & verify
- `node .claude/verify.js` – source grep, `dotnet build EchoScd.sln` (warnings = errors in the
  library), `dotnet test --no-build`.
- netstandard2.0: no `Span`/`init`/`Math.Clamp` in the library; use plain arrays and constructors.

## Origin
Decoder/resampler/header parsing were ported from Echokraut commit `485eb43^`
(`Helper/Functional/MsAdpcmDecoder.cs`, `WavResampler.cs`, `Scd/ScdFile.cs`); the OGG entry,
crypt type and WAV writer were deliberately not taken over. The RIFF round trip of the old code
is gone: blocks are decoded straight from the SCD.
