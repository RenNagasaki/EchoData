# Rename to echodata and add the NPC dialogue line lookup

Implementation plan: [2026-12-16-echodata-dialogue-lookup](../plans/2026-12-16-echodata-dialogue-lookup.md)

## Goal

Turn echoscd into `echodata`, the shared FFXIV game data library of the echotools plugins, and add its
first game data module: given an ENpcBase row id, return every dialogue line that NPC can speak as raw
sheet rows with language-independent row keys.

Why: measured 2026-12-16 in the Echosync M4 tests (XIV on Mac, Dalamud API 15), every event source is
empty during Talk (EventFramework.EventState1/2 ids, SceneGameObjectId, GameObject.EventId and
GameObject.EventHandler of the targeted NPC and of the player). Only the targeted NPC's base id is
reliable. Echosync therefore gets no row key, and gender, name or language dependent text splits sync
groups (release test plan cases T6 and T10 failed). The lookup from the NPC replaces the lookup from the
event id.

## Starting point

- echoscd: one netstandard2.0 library `EchoScd` (namespace `EchoScd`, SCD voice reader plus text
  helpers), test project `EchoScd.Tests` (xUnit, net10.0), `EchoScd.sln`, `.claude/verify.js` with a
  source grep that forbids Ogg-coded entry and decryption code. No dependencies.
- Echosync `Echosync/Game/LineCandidateSource.cs` resolves candidates from an event id
  (handler types 0x0001 quest, 0x0009 DefaultTalk, 0x000B CustomTalk) and evaluates macros with
  Dalamud's `ISeStringEvaluator`. Row key formats used there, which must stay unchanged:
  - script sheets: `quest/<NNN>/<Quest.Id>/<row>` and `custom/<NNN>/<CustomTalk.Name>/<row>`,
    `NNN` = three-digit directory (quest: `(questRowId - 0x10000) / 100`, custom:
    `(customTalkRowId & 0xFFFF) / 100`), text in column 1;
  - DefaultTalk: `DefaultTalk/<row>/<column>`, one key per non-empty Text column. Real data (2026-12-16):
    DefaultTalk row ids are the full values (0x90000..), so Echosync's masked lookup (`& 0xFFFF`) never
    found a row; the library uses the full row id in lookup and key (developer decision).
- Echokraut's harvest (`Echokraut/Services/DialogHarvestService.cs`) links ENpcData values to
  DefaultTalk over intermediate sheets: GilShop columns 3,4; Warp 2,3,4; FateShop 3..12;
  SpecialShop 2043,2044; TripleTriad 20..24; PreHandler 4,5; SwitchTalkVariation sub-rows column 3.
  The intermediate row id is the full ENpcData value. Corrected against real data: FateShop 3..11,
  GilShop/SpecialShop columns are Int32, Warp column 2 also links SwitchTalkVariation (0x001F).
- Dalamud API 15 ships Lumina 7.7.0 and Lumina.Excel 7.5.1 (both net10.0); plugins reference them with
  `Private=false`. NuGet has Lumina 7.7.0 and Lumina.Excel up to 7.5.0.
- Measured ENpcData (type:entry): 1017072 Lehrmeister -> 000B:327; 1001678 Kekezani -> 0009:390,
  0001:389, 0001:238; 1001794 Eustace -> 0006:6, 0001:687; 1001353 Momodi -> many quests, 0023:9,
  000B:157.

## Scope

- Rename (developer decision 2026-12-16): repo `echodata`, `EchoData.sln`, projects `EchoData` and
  `EchoData.Tests`, root namespace `EchoData`. Existing SCD types move to namespace and folder
  `EchoData.Scd` (`EchoData/Scd/`), tests to `EchoData.Tests/Scd/`. The developer renames the GitLab
  project; nothing here depends on it.
- Retarget `EchoData` to net10.0 (one project, developer decision) with the new dependencies
  **Lumina 7.7.0** and **Lumina.Excel 7.5.0** (NuGet, `PrivateAssets="all"` so the plugin build keeps
  using Dalamud's copies and never ships its own Lumina). The library stays Dalamud-free.
- New module `EchoData.Dialogue`: `INpcDialogueLookup` / `NpcDialogueLookup` (from a Lumina
  `ExcelModule`), result `NpcDialogue` with `DialogueLine(RowKey, Text, SourceRef)`, the row key
  helpers `DialogueRowKeys`, and an internal sheet abstraction so the resolution logic is tested with
  synthetic rows.
- Resolution: direct handlers quest 0x0001, DefaultTalk 0x0009, CustomTalk 0x000B, plus the
  multi-hop sheets of Echokraut's harvest -> DefaultTalk. Texts are returned raw (`ReadOnlySeString`),
  macro evaluation stays in the plugin.
- Optional integration test against a local game install (developer decision): path from the
  environment variable `ECHODATA_SQPACK`, skipped when unset; checks the measured NPCs. No game data
  is committed.
- `CLAUDE.md`, `.claude/verify.js`, `docs/ROADMAP.md` updated for the new name and module.

## Out of scope

- Any change in Echosync or Echokraut (listed as post-merge checks for their own sessions).
- The Echosync M4 release, Echokraut's harvest itself, caching policy of the plugins.
- Macro evaluation (player name, gender): needs Dalamud's `ISeStringEvaluator`, stays in the plugin.
- Further dialogue sources not reachable from ENpcData (Balloon, BattleTalk, NpcYell, cutscene text).
- Any change to the SCD constraints (MS-ADPCM only, Ogg-coded payload never read, nothing written to disk).
- Handlers outside the table: TopicSelect, InclusionShop, PreHandler target chains, nested CustomTalk handlers, and handler 0x0006 as seen on Eustace. They are reported in `UnresolvedRefs`, not resolved. Which NPCs the release cases T6/T10 used is not recorded; they are rerun in Echosync after the switch.

## Acceptance criteria

- [x] No tracked file, project or namespace names `EchoScd`/`echoscd` any more: `git grep -n -i echoscd -- . ':!docs/plans' ':!docs/workpackages'` lists only `CLAUDE.md` (origin note) and `docs/ROADMAP.md` (M1 task text).
- [x] `EchoData.sln` builds `EchoData` (net10.0, warnings as errors, Lumina 7.7.0 and Lumina.Excel 7.5.0 with `PrivateAssets="all"`) and `EchoData.Tests`; all former SCD tests pass, changed only in namespaces and usings; `dotnet test --filter FullyQualifiedName~EchoData.Tests.Scd` runs exactly as many tests as the whole suite before the move.
- [x] SCD types live in `EchoData.Scd`, the lookup in `EchoData.Dialogue`; the `OggNeverReadTests` reflection checks and the verify.js source grep (exit 4) still run over the whole library.
- [x] `NpcDialogueLookup.GetLines(enpcBaseId, language)` returns, for synthetic sheets, exactly the keys of the formats in "Starting point": quest refs (0x0001xxxx) -> `quest/<NNN>/<Quest.Id>/<row>` per non-empty column-1 row, CustomTalk refs (0x000Bxxxx) -> `custom/<NNN>/<Name>/<row>`, DefaultTalk values (0x0009xxxx) -> `DefaultTalk/<value>/<column>` per non-empty Text column.
- [x] ENpcData values of other handler types resolve through GilShop, Warp, FateShop, SpecialShop, TripleTriad, PreHandler and SwitchTalkVariation (sub-rows) with the corrected column table (one further hop for 0x001F SwitchTalkVariation links) to `DefaultTalk/<row>/<column>` keys; a DefaultTalk reachable twice yields each key once.
- [x] Every non-zero ENpcData value is either resolved (per the resolution rules of the plan, "Design > Resolution") or listed once in `NpcDialogue.UnresolvedRefs`. Missing NPC rows, missing rows or sheets, unsupported languages, row/sub-row variant mismatches, column hash mismatches and wrongly typed or out-of-range columns never throw. They are reported through `NpcFound`, `UnresolvedRefs` and `Diagnostics`, which carry the kind prefixes of the plan.
  - Synthetic tests (T2) prove the lookup side.
  - Adapter tests with real data (T3) prove missing sheet, sub-row variant mismatch, unsupported language, out-of-range column and wrongly typed column.
  - The column hash mismatch cannot be produced with real data. It is covered by the catch list in the adapter and the hash comparison test, which turns red on drift.
- [x] `DialogueRowKeys` exposes the constants (same names, types and values as Echosync's `LineCandidateSource`) and the sheet name and key builders. Tests compare them with literal expected strings derived from `LineCandidateSource`'s formulas: quest 65536+389 -> `quest/003/...`, custom 0x000B0000+327 -> `custom/003/...`.
- [x] With `ECHODATA_SQPACK` set to a game sqpack folder, the integration tests pass: adapter tests per intermediate sheet (column type and id format) and lookup tests for 1017072, 1001678, 1001794 and 1001353 with the expectations in the plan. Without the variable they are reported as skipped, not passed.
- [x] `CLAUDE.md` describes the new name, structure, dependency, module and integration test; `docs/ROADMAP.md` task ticked.
- [x] `VERIFY_LEVEL=quick node .claude/verify.js` green on the final plan tree.

## Post-merge checks

- GitLab: developer renamed the project echotools/echoscd to echotools/echodata; `git remote -v` in this repo points to `echodata.git` (update with `git remote set-url` after the rename).
- Echokraut (own session, do not edit here): `.gitmodules` url `../echodata.git` and path `echodata` (`git mv echoscd echodata`, `git submodule sync`), pointer on the merge commit, `Echokraut.sln` and `Echokraut/Echokraut.csproj` reference `echodata/EchoData/EchoData.csproj`, `.claude/verify.js` project list, `using EchoScd;` -> `using EchoData.Scd;` (GameVoiceRanking.cs, GameVoiceReferenceService.cs, GameVoiceDataSource.cs, IGameVoiceDataSource.cs), `using EchoScd;` in Echokraut.Tests (GameVoiceRankingTests.cs, GameVoiceReferenceServiceTests.cs), regenerate `Echokraut/packages.lock.json` and `Echokraut.Tests/packages.lock.json`, solution folder name in `Echokraut.sln`, doc comments naming `EchoScd` types (GameVoiceEpochs.cs, GameVoiceCharacterFile.cs), `docs/claude/services/*.md`, CLAUDE.md; plugin output and release zip contain no `Lumina*.dll`.
- Echosync (own session, do not edit here): add submodule `echodata` (`../echodata.git`), reference `EchoData.csproj`, replace the event-id path of `LineCandidateSource` by `NpcDialogueLookup.GetLines(targeted ENpcBase id, client language)` plus its own evaluation (drop lines that evaluate to empty, as today) and cache, log `Diagnostics`/`UnresolvedRefs`; plugin output contains no `Lumina*.dll`; rerun release test cases T6 and T10.

## Open questions

None. Decided 2026-12-16 by the developer: name `echodata`; one net10.0 project with Lumina; namespaces `EchoData.Scd` / `EchoData.Dialogue`; optional integration test with real game data; roadmap and portal profile created for this repo.
