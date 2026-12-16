# echodata

Shared FFXIV game data library (net10.0, AGPL-3.0) of the echotools plugins, formerly echoscd.
Dalamud-free; plugins pass in what Dalamud gives them (bytes, Lumina `ExcelModule`).
- `EchoData.Scd`: turns an FFXIV `.scd` voice file **in memory** into mono 16-bit PCM for a zero-shot
  TTS reference (Echokraut). Plan and legal framing: `../echokraut/docs/plans/game-voice-reference.md`
  (§2.3, §5.4, F6). Byte layout: SaintCoinach's `ScdFile` (summarised in the `ScdFile` doc comment).
- `EchoData.Dialogue`: NPC dialogue line lookup, ENpcBase row id -> raw sheet lines with
  language-independent row keys (Echosync).

Consumers include it as a git submodule (`echodata/`; Echokraut still uses the old path `echoscd/` until its own move).
Project portal profile: `docs/project.yml`, roadmap `docs/ROADMAP.md`.

## Hard constraints
- **MS-ADPCM only.** OGG entries are recognised from their 32-byte entry header and skipped; their
  payload is never read. **No decryption code of any kind** (no `ScdOggEntry`, no XOR, no crypt types).
- **Nothing is written to disk.** No WAV writer, no file output — callers get `PcmBuffer` objects.
- Enforced by tests (`OggNeverReadTests`: a byte source that throws when an OGG body is touched,
  plus reflection checks for forbidden type/member names) and by a source grep in `verify.js`
  (exit 4). The grep also hits comments — describe OGG as "Ogg-coded", don't name the codec family.
- The guards cover the **whole** `EchoData` assembly and source tree, Dialogue included. The type
  name check matches substrings: no type name may contain "ogg" (e.g. no `DialogueLogger`, `Toggle...`).

## Structure
- `EchoData/Scd/` – SCD and voice sample code, no DI (pure functions + small value types).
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
- `EchoData/Dialogue/` – NPC dialogue line lookup (`INpcDialogueLookup`/`NpcDialogueLookup`,
  `DialogueRowKeys`); resolution logic works against the internal `IDialogueSheets` seam,
  `LuminaDialogueSheets` reads the game sheets. Plan: `docs/plans/archive/2026-12-16-echodata-dialogue-lookup.md`.
- `EchoData.Tests/Scd/` – xUnit, **synthetic SCD buffers only, never real game data**.
  `Support/ScdTestBuilder` (builds SCDs, exposes entry body ranges), `AdpcmTestEncoder` (round-trip),
  `GuardedByteSource`.
- `EchoData.Tests/Dialogue/` – synthetic sheet tests; `EchoData.Tests/Integration/` – optional tests
  against a local game install (skipped unless `ECHODATA_SQPACK` points to a `sqpack` folder; no game
  files or local paths in the repo).

## Dialogue lookup (`EchoData.Dialogue`)
- `new NpcDialogueLookup(excel).GetLines(enpcBaseId, language)` -> `NpcDialogue`: `Lines`
  (`RowKey`, raw `ReadOnlySeString` text, `SourceRef` = ENpcData value), `UnresolvedRefs`,
  `Diagnostics` (prefixes `sheet:`, `column:`, `link:`; ids as 8-digit hex), `NpcFound`. Never throws
  for game data problems; stateless, no cache (callers cache per NPC and language).
- Callers evaluate macros (Dalamud `ISeStringEvaluator`) and drop lines that evaluate to empty or are
  developer placeholders (e.g. `\u7a7a\u30e9\u30d9\u30eb` in DE/FR/JA where EN is empty). Non-empty here = raw bytes.
- A language without data (empty sheet) leaves every affected value in `UnresolvedRefs`, direct or via an
  intermediate sheet; a linked DefaultTalk row that simply does not exist is skipped.
- Row keys (`DialogueRowKeys`, same as Echosync): `quest/<NNN>/<Quest.Id>/<row>`,
  `custom/<NNN>/<CustomTalk.Name>/<row>` (script sheets, text column 1), `DefaultTalk/<row>/<column>`.
- Resolution per ENpcData value `v` (by `v >> 16`): 0x0001 quest script sheet, 0x000B CustomTalk
  script sheet, 0x0009 DefaultTalk row `v`. **DefaultTalk row ids are the full values (0x90000..)**,
  never masked. Anything else: probe every `IntermediateSheets.All` sheet with row `v`; linked 0x0009
  values are DefaultTalk rows, linked 0x001F values get one hop through SwitchTalkVariation sub-rows.
- `IntermediateSheets` (checked against game data 2026-12-16): GilShop 3,4 (Int32), Warp 2,3,4,
  FateShop 3..11, SpecialShop 2043,2044 (Int32), TripleTriad 20..24, PreHandler 4,5,
  SwitchTalkVariation 3 (sub-rows). The adapter checks type (UInt32/Int32) and range per call and
  reports drift as `column:` diagnostics.
- Not covered (reported in `UnresolvedRefs`): TopicSelect, InclusionShop, PreHandler target chains,
  nested CustomTalk handlers, handler 0x0006.
- Lumina quirks: `GetSheet` never returns null; it throws `SheetNotFoundException`,
  `UnsupportedLanguageException`, `MismatchedColumnHashException`, `NotSupportedException` (row/sub-row
  variant). A language without data (Korean on a global install) yields an **empty** sheet, treated as
  no data.
- Integration tests: `ECHODATA_SQPACK=<game>/sqpack node .claude/verify.js` runs
  `EchoData.Tests/Integration` (measured NPCs 1017072, 1001678, 1001794, 1001353; column table and id
  format per sheet; column hash of the typed sheets vs `.exh`). They assume a global (non-Korean) install.

## Dependencies
- **Lumina 7.7.0 and Lumina.Excel 7.5.0** (NuGet, `PrivateAssets="all"` in the library). Dalamud API 15
  ships Lumina 7.7.0 / Lumina.Excel 7.5.1 (not on NuGet); all have assembly version 7.0.0.0, so plugins
  compile and run against Dalamud's copies and never ship their own `Lumina*.dll`. A Lumina major bump
  in Dalamud requires bumping these packages in the same change. The test project references both
  packages directly (it needs the run-time DLLs).

## Build & verify
- `node .claude/verify.js` – source grep, `dotnet build EchoData.sln` (warnings = errors in the
  library), `dotnet test --no-build`. Build and test use 80 % of the cores divided by `VERIFY_AGENTS`
  (set it to the number of parallel verify runs, e.g. `VERIFY_AGENTS=2` for two agent worktrees).
- The library targeted netstandard2.0 until the rename; the SCD code still uses plain arrays and
  constructors, new code may use net10 features.

## Origin
Decoder/resampler/header parsing were ported from Echokraut commit `485eb43^`
(`Helper/Functional/MsAdpcmDecoder.cs`, `WavResampler.cs`, `Scd/ScdFile.cs`); the OGG entry,
crypt type and WAV writer were deliberately not taken over. The RIFF round trip of the old code
is gone: blocks are decoded straight from the SCD.
