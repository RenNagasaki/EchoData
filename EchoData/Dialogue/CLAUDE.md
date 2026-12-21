# EchoData.Dialogue

NPC dialogue line lookup. Plan: `docs/plans/archive/2026-12-16-echodata-dialogue-lookup.md`.

- `new NpcDialogueLookup(excel).GetLines(enpcBaseId, language)` -> `NpcDialogue`: `Lines`
  (`RowKey`, raw `ReadOnlySeString` text, `SourceRef` = ENpcData value), `UnresolvedRefs`,
  `Diagnostics` (prefixes `sheet:`, `column:`, `link:`; ids as 8-digit hex), `NpcFound`. Never throws
  for game data problems; stateless, no cache (callers cache per NPC and language).
- Callers evaluate macros (Dalamud `ISeStringEvaluator`) and drop lines that evaluate to empty or are
  developer placeholders (e.g. `\u7a7a\u30e9\u30d9\u30eb` in DE/FR/JA where EN is empty). Non-empty here = raw bytes.
- A language without data (empty sheet) leaves every affected value in `UnresolvedRefs`, direct or via an
  intermediate sheet; a linked DefaultTalk row that simply does not exist is skipped.
- An intermediate value counts as resolved only when some row of it links a DefaultTalk (0x0009) or
  SwitchTalk (0x001F) row, even one that does not exist. Rows without links or with only foreign links
  (e.g. inn Warp 0x00020009 of Otopa Pottopa) leave the value in `UnresolvedRefs`.
- Row keys (`DialogueRowKeys`, same as Echosync): `quest/<NNN>/<Quest.Id>/<row>`,
  `custom/<NNN>/<CustomTalk.Name>/<row>` (script sheets, text column 1), `DefaultTalk/<row>/<column>`,
  `GuildleveAssignmentTalk/<row>/<index>` (row = `GuildleveAssignment.AssignmentTalk`, e.g. 7 for
  0x00060006; index into `Talk`). Existing formats never change: Echosync and Echokraut store them.
- Resolution per ENpcData value `v` (by `v >> 16`): 0x0001 quest script sheet, 0x000B CustomTalk
  script sheet, 0x0009 DefaultTalk row `v`, 0x0006 GuildleveAssignment row `v` -> its GuildleveAssignmentTalk
  row (missing assignment or talk row = unresolved). Talk entries that are exactly `"0"` (unused slots,
  same index in every language) are dropped in the lookup; only exception: row 5 index 2 is `"0"` in
  Japanese alone, so that key is missing there. **DefaultTalk row ids are the full values (0x90000..)**,
  never masked. Anything else: probe every `IntermediateSheets.All` sheet with row `v`; linked 0x0009
  values are DefaultTalk rows, linked 0x001F values get one hop through SwitchTalkVariation sub-rows.
- `IntermediateSheets` (checked against game data 2026-12-16): GilShop 3,4 (Int32), Warp 2,3,4,
  FateShop 3..11, SpecialShop 2043,2044 (Int32), TripleTriad 20..24, PreHandler 4,5,
  SwitchTalkVariation 3 (sub-rows). The adapter checks type (UInt32/Int32) and range per call and
  reports drift as `column:` diagnostics.
- Not covered (reported in `UnresolvedRefs`): TopicSelect, InclusionShop, PreHandler target chains,
  nested CustomTalk handlers, Talk started by Warp event scripts. Inn Warps (WarpLogic
  `WarpInn*`) run a CustomTalk (Ul'dah: `RegWilInn_00061`) that no sheet links to Warp, WarpLogic,
  WarpCondition or ENpcBase (checked 2026-12-16).
- Lumina quirks: `GetSheet` never returns null; it throws `SheetNotFoundException`,
  `UnsupportedLanguageException`, `MismatchedColumnHashException`, `NotSupportedException` (row/sub-row
  variant). A language without data (Korean on a global install) yields an **empty** sheet, treated as
  no data.
- Integration tests: `ECHODATA_SQPACK=<game>/sqpack node .claude/verify.js` runs
  `EchoData.Tests/Integration` (measured NPCs 1017072, 1001678, 1001794, 1001353, 1001976; column table and id
  format per sheet; column hash of the typed sheets vs `.exh`). They assume a global (non-Korean) install.

## Cutscene text lookup
Displayed cutscene/quest Talk line -> row keys, independent of the character's gender. Code:
`Dialogue/Text` (normalizer, evaluator), `Dialogue/Cutscene` (index, share). Plan:
`docs/plans/archive/2026-12-20-cutscene-text-lookup.md`. Terms: row key = `<sheet>/<row>`, sheet key = column-0 `TEXT_...`.

### API
- `PlayerName.FromFull(full)`, `DialogueText.Normalize(text, name)` / `Collapse(text)`: identical to
  Echosync's `LocalCharacterName` / `LineIdentity.Normalize` (drop `\r`, `\n`, U+00AD; whitespace runs ->
  one space, trimmed; full, last, first name -> `<pc>` when bounded by a non-ASCII-letter/digit), plus
  one rule Echosync's current copy lacks: a `-` directly before a lone `\r` (no `\n` after it) is dropped
  with it, the game's hyphenation at a soft hyphen (`ver-\rnachlaessigen` -> `vernachlaessigen`).
- `CutsceneTextShare.Acquire(registry, share, gameData, language)` -> `ICutsceneTextLookupHandle`
  (`Ready`: `Task<ICutsceneTextLookup>`, faults/cancels with the build; `Dispose` in the plugin's own
  Dispose). Protocol: `EchoData/Sharing/CLAUDE.md`. `CutsceneTextShare.Build(gameData, language, ct)`
  builds unshared on the calling thread. Pass Dalamud's `IDataManager.GameData`, not `Excel`.
- `ICutsceneTextLookup` (read-only views, never the payload arrays; keys in ordinal sheet name then row
  id order; unknown/empty -> empty list):
  - `FindRowKeys(displayed, name)` = `FindRowKeysNormalized(Normalize(..))`: exact match of a whole text.
  - `FindRowKeysForPage(page, name)` / `FindRowKeysForPageNormalized(page)`: rows whose text equals,
    starts with, ends with or contains the page; outside Japanese the hit must touch the text start or a
    space on the left and the text end or a space on the right (`"Hello world"`: `"world"` hits, `"orld"`
    not; a page starting or ending with `<pc>` also matches where the text glues `<pc>` to punctuation,
    i.e. a full name split over two pages); Japanese any position; empty/whitespace -> empty; no duplicates. Linear scan with ordinal
    `IndexOf` over all texts. Call `FindRowKeys` first, the page lookup only on a miss; short pages give many keys.
  - `DisplayedSpeakers(rowKey)`: distinct speakers from the `(-Name-)` prefix, female form first, player as
    `<pc>`; empty without prefix or for unknown keys. May be `???`.
  - `KeySpeaker(rowKey)`: `CutsceneRowKeys.KeySpeaker(sheetKey)` of an indexed row, else null.
  - `EntryCount`, `Counts` (skip reasons + counters below), `Diagnostics` (`sheet:`/`column:`; a language
    without data gives `sheet: <root>/* no rows for <lang>` once per root).
- `CutsceneRowKeys.KeySpeaker(sheetKey)` (public, pure): strip a trailing `_NONE_VOICE`, split at `_`,
  tokens after the third, empty ones ignored; exactly one neither all ASCII digits nor `SYSTEM`/`SYS` (ordinal)
  -> that token, else null. `TEXT_KINGBA401_04836_RAHOLLJA_000_000` -> `RAHOLLJA`,
  `TEXT_VOICEMAN_05400_000010_ALPHINAUD` -> `ALPHINAUD`, `..._QIB_001_SIDURGU_BATTLETALK_02` -> null.
- Never throws for game data problems.

### Index rules
- Sheets: `cut_scene/*` and `quest/*` (ordinal, ignore case), ordinal name order; cancellation checked
  per sheet. Key column 0, text column 1; row key `DialogueRowKeys.ScriptRowKey(sheet, row)`.
- Row filter on the key's 4th `_` token (fewer than 4 tokens: keep): `SEQ`, `TODO`, `POP` -> `journal`
  (`SYSTEM` rows are indexed: the game shows them in Talk without a speaker); `Q`/`A` + digits -> `choice`; unreadable row -> `unreadable`.
- `SheetTextEvaluator` (internal) renders female and male text, then `Collapse`: text payloads as UTF-8;
  `NewLine` -> `\n` (dropped by collapse); NBSP, Hyphen, SoftHyphen dropped (legacy `SeString.TextValue`);
  Ruby -> base text; formatting macros (colors, edge/shadow, bold, italic, icons, scale, sound, time,
  wait, key) ignored; `PcName`, `String(gstr1)`, `Split(<String(gstr1)>, " ", n)` -> `<pc>`;
  `If(gnum4,f,m)`, `If([gnum4==0],m,f)`, `If([gnum4!=0],f,m)`, `IfPcGender(_,m,f)` -> the gender's branch
  (string recursive, integer as decimal, missing = empty). Any other macro -> row skipped, counted under
  its macro code name (`If` for other conditions).
- Speaker prefix: first top-level payload is text starting with `(-` (after whitespace); the prefix ends at
  the first `-)` in that or a later top-level text payload. Prefix and rest are rendered apart per gender:
  speaker = collapsed prefix (empty -> none), text = collapsed rest (so `(-A-)` alone counts as `empty`).
  Unsupported macro in the rest -> row skipped; only in the prefix -> row indexed without displayed
  speaker (`prefix-unsupported`). No `-)` -> not split (`prefix-unclosed`, text keeps `(-`).
- Both forms empty -> `empty`; otherwise the row key goes under each non-empty form once. Counters over
  indexed rows: `pc-adjacent` (`<pc>` next to an ASCII letter/digit, e.g. DE genitive `<pc>s`),
  `prefixed` (has a displayed speaker), `prefix-unclosed`, `prefix-unsupported`.

### Captured in game (DE, 2026-12-21, temporary `AtkText.Read` log)
- Not seen in game (the capture character could not reach them; accepted as checked offline by the
  developer): an NBSP before an ellipsis (dropping NBSP is still an assumption from Dalamud's
  `TextValue`) and voiced `VoiceMan` lines; the integration tests cover both on real rows.
- ARR cutscene Talk comes from `quest/*`. Word wrap arrives as `NewLine` (`\r\n` in `TextValue`) after the
  space it keeps, so `Normalize` restores the sheet text; colour macros add no text.
- A row longer than four wrapped lines is split over Talk pages at a kept space, no marker in the sheet
  (hence the page lookup). A leading `(-Name-)` is not displayed; the name is shown as the speaker
  (`quest/005/ManWil005_00550/62`: `(-???-)Ah ... Lilira.`, key speaker `THANCRED`).
- Idle NPC talk (`custom/*`, `DefaultTalk`) is not cutscene text and not indexed.
- Second capture (49 lines): genders, player name and two-page rows resolve; a wrap at a soft hyphen
  shows `-` plus a lone `\r` (normalizer rule above); `SYSTEM` notices appear in Talk without speaker.

### Shared object, format v1
- Tag `EchoData.CutsceneText.v1.<Language>` (`CutsceneTextShare.Tag`, `FormatVersion = 1`).
- Payload `Tuple<ReadOnlyDictionary<string, string[]>, ReadOnlyDictionary<string, string[]>,
  ReadOnlyDictionary<string, string>, ReadOnlyDictionary<string, int>, string[]>` = (normalized text ->
  row keys; row key -> displayed speakers, rows with one only; row key -> key speaker, indexed rows with
  one only; counts; diagnostics), ordinal comparers. One row key string instance per row across all three
  dictionaries; speaker strings and one-speaker arrays interned per build. Shared object
  `Tuple<Task<payload>, CancellationTokenSource, StrongBox<int>>` (runtime types only, tested).
- Bump `FormatVersion` when the payload shape, the normalization or the evaluator rules change, but only
  once a format has been released; v1 is unreleased, so changes to it stay v1.

### Memory: private ExcelModule
- Holder (dotnet-dump `gcroot`, 2026-12-21): `GameData.Excel` (`ExcelModule`) ->
  `DefinedSheetCache` (FrozenDictionary) -> `SheetData.LanguageCache` (`Lazy<RawExcelSheet>[]`) ->
  sheet pages. Every sheet read through a module stays cached as long as the module lives; Dalamud's
  module lives until the game closes. Reading all `cut_scene`+`quest` sheets of one language through it
  kept 138-142 MB (EN). `GameData` is additionally rooted by its static `ThreadLocal CurrentContext`.
- The build therefore reads through a private `new ExcelModule(gameData)` (about 40 ms, 32 MB headers
  while alive) that becomes garbage with the build: 0 MB retained in a scratch run, about 1 MB per
  language left in Lumina's weak SqPack file cache entries. Transient peak per build: headers + sheets
  (about 140 MB) + index. The resolver for `_rsv_` strings comes from `GameData.Options`, so a private
  module resolves the same way (no `_rsv_` texts in these sheets anyway).

### Measured (2026-12-21, global install, Debug test run, after the second capture)
| | EN | DE | FR | JA |
|---|---|---|---|---|
| entries | 227,559 | 230,647 | 234,594 | 215,137 |
| empty | 19,267 | 9,169 | 10,686 | 9,001 |
| unsupported | 1,273 | 6,023 | 7,130 | 9,813 |
| prefixed | 6,913 | 6,896 | 7,073 | 7,035 |
| prefix-unclosed / prefix-unsupported | 0 / 10 | 1 / 10 | 0 / 10 | 0 / 12 |
| pc-adjacent | 1 | 26 | 1 | 0 |
| build ms (loaded machine) | 3,368 | 2,761 | 2,256 | 1,759 |
| live heap with index (MB) | 185 | 192 | 197 | 154 |
| live heap before / after release (MB) | 87 / 88 | 88 / 88 | 88 / 89 | 89 / 90 |
| page lookup ms hit / miss | 6.1 / 8.9 | 7.1 / 8.4 | 5.5 / 7.6 | 6.7 / 7.1 |
- All languages: journal 260,390, choice 12,113 of 528,761 rows. Unsupported: EN If 631, Switch 225,
  EnNoun 208, Head 91, Sheet 69; DE DeNoun 4,663, If 414, Head 391, Sheet 272, Switch 244; FR FrNoun
  5,003, If 1,443, Switch 228, Head 212, Sheet 164, Lower 35; JA Sheet 9,307, If 269, Switch 190.
- Key type tokens (top): TODO 130,086, SEQ 129,984, SYSTEM 9,545, fewer than 4 tokens 8,954, ALPHINAUD
  4,330, A1 3,952, ALISAIE 2,764, WUKLAMAT 2,108, YSHTOLA 2,051, Q1 1,931. No diagnostics.
- Page lookup: mean of 5 calls after a warm-up, page = second half of a long quest row (JA quest rows
  stay under 150 characters). The speaker maps add about 9-10 MB per language.
- `GC.GetTotalMemory(true)` reads about 70-115 MB above the live heap while an index is alive; the
  integration test prints both.

### Known limits
- Rows with other macros (nouns, sheets, class, race, time, `lnum` conditions) are not indexed.
- `FindRowKeys` is exact; Echosync's substring fallback is the caller's. The page lookup needs a page
  break at a kept space: a break at a sheet newline, after a literal hyphen or at a soft hyphen (not
  seen yet) does not match.
- Unclosed prefixes stay in the text; a prefix split takes the first `-)`. A prefix produced by a macro
  (e.g. inside an `If` branch) is not detected.
- `pc-adjacent` rows (DE genitive `<pc>s`) never match: the normalizer leaves a name glued to a letter
  or digit unreplaced. A player name equal to a sheet word is replaced in the displayed line too, so
  that line does not match.
- Row keys unique in one language can be ambiguous in another (4-9k per language).
- `IfPcGender` is assumed to refer to the player.
- Integration tests: `EchoData.Tests/Integration/CutsceneTextGameTests.cs` (concrete DE/EN rows, captured
  DE lines with speakers, a long DE quest row split into two pages, absent SEQ and A3 rows, per-language
  measurement in the test output).
