# echodata

Shared FFXIV game data library (net10.0, AGPL-3.0) of the echotools plugins, formerly echoscd.
Dalamud-free; plugins pass in what Dalamud gives them (bytes, Lumina `ExcelModule` or `GameData`).
- `EchoData.Scd`: turns an FFXIV `.scd` voice file **in memory** into mono 16-bit PCM for a zero-shot
  TTS reference (Echokraut). Plan and legal framing: `../echokraut/docs/plans/game-voice-reference.md`
  (§2.3, §5.4, F6). Byte layout: SaintCoinach's `ScdFile` (summarised in the `ScdFile` doc comment).
- `EchoData.Dialogue`: NPC dialogue line lookup, ENpcBase row id -> raw sheet lines with
  language-independent row keys (Echosync); cutscene text lookup, displayed Talk text (or one Talk
  page) -> row keys over the `cut_scene/*` and `quest/*` Talk rows, with displayed and key speaker.
- `EchoData.Sharing`: Dalamud-free protocol to build an object once and share it between plugins
  through Dalamud's data share (BCL-only shared object, own reference counter, cancellation).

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
  Details: `EchoData/Scd/CLAUDE.md`.
- `EchoData/Dialogue/` – NPC dialogue line lookup (`INpcDialogueLookup`/`NpcDialogueLookup`,
  `DialogueRowKeys`); resolution logic works against the internal `IDialogueSheets` seam,
  `LuminaDialogueSheets` reads the game sheets. Plan: `docs/plans/archive/2026-12-16-echodata-dialogue-lookup.md`.
  `Text/` – sheet text evaluation (gender forms, `<pc>`, speaker prefix) and `DialogueText.Normalize`;
  `Cutscene/` – cutscene text index (`CutsceneTextShare.Acquire`/`Build`, `ICutsceneTextLookup`,
  `CutsceneRowKeys`). Plan: `docs/plans/archive/2026-12-20-cutscene-text-lookup.md`.
- `EchoData/Sharing/` – `IDataShare` (plugins adapt Dalamud's `GetOrCreateData`/`RelinquishData`),
  `SharedBuildRegistry` (inject one per plugin), `SharedBuildHandle`.
- `EchoData.Tests/Scd/` – xUnit, **synthetic SCD buffers only, never real game data**.
  `Support/ScdTestBuilder` (builds SCDs, exposes entry body ranges), `AdpcmTestEncoder` (round-trip),
  `GuardedByteSource`.
- `EchoData.Tests/Dialogue/` – synthetic sheet tests; `EchoData.Tests/Sharing/` – share protocol
  against a Dalamud-faithful fake host; `EchoData.Tests/Integration/` – optional tests
  against a local game install (skipped unless `ECHODATA_SQPACK` points to a `sqpack` folder; no game
  files or local paths in the repo).

## Area files (read before working there)
| Area | File |
|---|---|
| SCD voice reader, signal metrics, text filters, voice actor splits | `EchoData/Scd/CLAUDE.md` |
| Dialogue lookup: API, resolution rules, intermediate sheets, Lumina quirks, integration tests; cutscene text lookup (evaluator, index, page lookup, speakers, measurements) | `EchoData/Dialogue/CLAUDE.md` |
| Sharing protocol: data share semantics, adapter snippet, failure modes | `EchoData/Sharing/CLAUDE.md` |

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

## CI and GitHub mirror
ci-verify: full
- `.gitlab-ci.yml`: `verify` (`node .claude/verify.js`, every branch and tag) -> `privacy-gate` (history mode,
  main and tags) -> `mirror-to-github`, both from the shared templates of `private/claude`
  (`rules/github-mirror.md`); the repo keys set only `needs:` (verify first). Full-history mirror of main to
  `RenNagasaki/EchoData` (`repository` of `.github/about.json`), fast-forward only; tag pipelines push new
  tags, never moved. Not listed on the website (`# site-check: not-listed`). `MIRROR_FORCE=1` forces once.
- `.github/about.json` holds the GitHub description and topics, applied by the included `github-about` job;
  run `github-about.js check` before changing it or the mirror job.
- Echosync and Echokraut use the mirror URL `https://github.com/RenNagasaki/EchoData.git` as submodule URL
  and pin their pointer to a main commit; commit ids are the same on GitLab and GitHub. Never rewrite main.
- No game files and no local paths in the repo: the mirrored tree is public.

## Origin
Decoder/resampler/header parsing were ported from Echokraut commit `485eb43^`
(`Helper/Functional/MsAdpcmDecoder.cs`, `WavResampler.cs`, `Scd/ScdFile.cs`); the OGG entry,
crypt type and WAV writer were deliberately not taken over. The RIFF round trip of the old code
is gone: blocks are decoded straight from the SCD.
