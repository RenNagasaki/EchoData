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
