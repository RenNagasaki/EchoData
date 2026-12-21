# Cutscene text lookup shared through the Dalamud data share

Implementation plan: [2026-12-20-cutscene-text-lookup](../plans/2026-12-20-cutscene-text-lookup.md)

## Goal

A displayed cutscene line gets a language-independent row key without knowing the speaker and
independent of the character's gender. EchoData builds one index per language: normalized text
(player name replaced, both gender forms evaluated) -> row keys of the `cut_scene/*` and `quest/*`
Talk rows. Echosync (Backlog "Cutscene lines with gender-dependent text get no row key") and later
Echokraut use it. Both plugins share one index per language through Dalamud's data share as a
BCL-only object (each plugin loads its own EchoData.dll), built once in the background and cancelled
when the last plugin releases it.

## Starting point

- `EchoData.Dialogue` resolves NPC lines (`NpcDialogueLookup`) and owns the row key formats
  (`DialogueRowKeys.ScriptRowKey(sheet, row)` = `<sheet>/<row>`). No cutscene support.
- Echokraut reads `cut_scene/*` itself (`GameVoiceDataSource.EnumerateCutsceneRows`,
  `LuminaDialogSheetSource`, `GameSheetText.ExtractTextWithPlayerName`); its text extraction keeps
  only one gender branch and works with Echokraut placeholders. Not moved in this plan.
- Echosync's `LineIdentity.Normalize` (displayed text): drops `\r`, `\n` and U+00AD, collapses
  whitespace runs (`char.IsWhiteSpace`) to one space and trims, then replaces the full name, the
  last name and the first name with `<pc>` where the match is bounded by a non-ASCII-letter/digit.
- Measured 2026-12-20 against a global game install (Lumina 7.7.0, EN/DE/FR/JA):
  - `cut_scene/*` = 98 `VoiceMan_*` sheets, 27,141 rows per language (voiced cutscene lines,
    keys `TEXT_VOICEMAN_<nnnnn>_<type>_...`). `quest/*` = 5,532 sheets, 501,620 rows per language
    (keys `TEXT_<QUESTID>_<nnnnn>_<type>_...`). The 4th `_` token is the row type: `SEQ`, `TODO`,
    `SYSTEM`, `POP` are journal/system rows, `Q<n>`/`A<n>` choices, anything else Talk (a speaker in
    quest keys, a line number in VoiceMan keys `TEXT_VOICEMAN_<nnnnn>_<line>_<SPEAKER>`).
  - The sheets contain **no `IfPcGender`**. Gender is `<if(gnum4,female,male)>` (e.g. DE
    `<if(gnum4,deiner persoenlichen Heldin,deinem persoenlichen Helden)>`), in FR also
    `<if([gnum4==0],male,female)>`. Player name: `<string(gstr1)>`, `<split(<string(gstr1)>, ,1|2)>`.
  - Index over both families (all row types): 250k-276k entries per language, build 1.2-2.6 s per
    language (first language includes sheet loading), about 105 MB per language as full strings
    (EN; JA about 50 MB). Gender-dependent rows: EN 4.9k, DE 12.4k, FR 20.9k, JA 1.4k.
  - Rows depending on other game state (DeNoun/FrNoun/EnNoun, Sheet, Head, Switch, class, race,
    Grand Company, time, `lnum` conditions): EN 1.9k, DE 12.8k, FR 13.7k, JA 20.6k rows, of which
    Talk rows EN about 1k, DE 5.3k, FR 6.3k, JA 8.7k.
  - About 9-10k texts per language map to more than one row; 4-9k row keys are unique in one
    language but ambiguous in another.
  - Whether unvoiced cutscenes display `quest/*` rows is only indicated offline (VoiceMan covers
    voiced patch cutscenes only); it is confirmed in game in this plan.
  - Retained memory (measured after the review): reading all `cut_scene` and `quest` sheets of one
    language keeps about 140 MB in Lumina beyond the index (about 102 MB -> 244 MB in a test
    process, EN). A separate `new ExcelModule(gameData)` did not release it, and even a disposed
    `GameData` stayed reachable in that measurement. In a plugin this would stay in the game
    process until it closes. (T3 later found the holder, `GameData.Excel`'s sheet cache, and builds
    over a private module; see `EchoData/Dialogue/CLAUDE.md`.)
- Displayed text: Echosync extracts a Talk line with `SeString.Parse(ptr, len).TextValue` (Dalamud's
  legacy SeString, `Echosync/Game/AtkText.cs`). Payloads without a text provider there (very likely
  NBSP, Hyphen, SoftHyphen) are dropped. Echosync's `LineIdentity.ResolveSingle` tries an exact
  match first and then a substring match (`Contains`) over its candidates; this index offers an
  exact lookup (`FindRowKeys`) and, since 2026-12-21, a page lookup for rows split over Talk pages
  (`FindRowKeysForPage`).
- First in-game capture (DE, 2026-12-21, temporary log in a local Echosync build): ARR cutscene Talk
  comes from `quest/*`; the game's word wrap arrives as `NewLine` payloads (`\r\n` in `TextValue`)
  after the space it keeps, so `Normalize` restores the sheet text; colour macros add no text; a row
  longer than four wrapped lines is split over Talk pages at a kept space, no marker in the sheet; a
  leading `(-Name-)` is not displayed and the name is shown as speaker. Idle NPC talk (`custom/*`,
  `DefaultTalk`) is not cutscene text.
- Terms: "row key" = `<sheet>/<row>` (`DialogueRowKeys.ScriptRowKey`); "sheet key" = the column-0
  string `TEXT_...`.
- Dalamud data share (goatcorp/Dalamud master, read 2026-12-20): `GetOrCreateData<T>` type-checks
  with `is T`; the generator runs inside a `Lazy` per tag (one generator call per tag); a plugin is
  counted once however often it calls; on the last `RelinquishData` the entry is removed and
  disposed only if it is `IDisposable`; a throwing generator leaves the faulted entry in place.

## Scope

- Text evaluation of sheet strings for both genders (female, male) with player name macros as
  `<pc>`; rows with any other content macro are left out and counted per reason.
- Public text normalizer identical to Echosync's `LineIdentity.Normalize`, so plugins normalize
  the displayed line the same way the index does.
- Cutscene text index per language over the Talk rows of `cut_scene/*` and `quest/*`: rows whose
  type token is `SEQ`, `TODO`, `POP` (journal; `SYSTEM` rows indexed since the second capture) or `Q<n>`/`A<n>` (choices) are left out;
  full normalized texts as keys; values = all row keys of that text in a fixed order; skip counts
  and diagnostics.
- Find who retains the sheet memory and build so that it is released afterwards where possible.
- Dalamud-free sharing protocol: `IDataShare` (plugins adapt `GetOrCreateData`/`RelinquishData`),
  a BCL-only shared object with an own reference counter, background build, cancellation when the
  last plugin releases, per-plugin local reference counting, format version in the tag.
- Unit tests (synthetic), integration tests against a local install (`ECHODATA_SQPACK`), API notes.
- Speaker prefix (added 2026-12-21 after the first in-game capture): a leading `(-Name-)` in a row
  text is not displayed (the game shows the name as the speaker); the index stores the text without
  it, keeps the displayed speaker (from the prefix) per row key and, separately, the key speaker
  (parsed from the sheet key), so a `???` speaker never replaces the real one.
- Page lookup (added 2026-12-21): the game splits a row longer than four wrapped lines over several
  Talk pages without a marker in the sheet; the lookup finds rows by a single displayed page.
- In-game confirmation with the developer that displayed cutscene lines (voiced, unvoiced,
  gender-dependent, one with an NBSP ellipsis) captured through Echosync's extraction path
  resolve to row keys.

## Out of scope

- Echosync integration and the echosync submodule pointer move (separate echosync session once
  the commit is on GitHub); Echokraut changes (its own cutscene code stays until a later move).
- Evaluating the remaining macros (Backlog entry "Evaluate the remaining text macros ...").
- The developer placeholder filter (Backlog), `custom/*` and other sheet folders, DefaultTalk.
- Any release, tag or push.

## Acceptance criteria

- [x] `DialogueText.Normalize` and `PlayerName.FromFull` give the same results as Echosync's
      `LineIdentity.Normalize` and `LocalCharacterName`; every case of Echosync's
      `LineIdentityNormalizeTests` passes verbatim, plus NBSP and an empty last name; one documented
      addition (2026-12-21): a `-` directly before a lone CR is dropped with it (game hyphenation).
- [x] The sheet text evaluator returns both gender forms for `If(gnum4,..)`, `If([gnum4==0],..)`,
      `If([gnum4!=0],..)` and `IfPcGender`, nested branches included, renders `PcName`,
      `String(gstr1)` and `Split(String(gstr1), " ", n)` as `<pc>`, renders NBSP, Hyphen, SoftHyphen
      and Ruby as Dalamud's legacy `SeString.TextValue` does (initial assumption: dropped, Ruby =
      base text; a different mapping found in wave 3 is shown to the developer before this
      criterion changes), ignores
      formatting macros, and reports any other content macro as an unsupported reason (tests with
      concrete expected values).
- [x] The index builder leaves out journal and choice rows, rows that are empty after evaluation and
      empty single gender forms, maps both gender forms of a row to its row key, lists every row key
      of a shared text in ordinal sheet-name then row-id order, counts skipped rows per reason, counts
      rows with `<pc>` next to an ASCII letter or digit, and reports an unreadable sheet as a
      diagnostic without failing (fake sheet tests).
- [x] The share protocol builds once for two consumers, cancels the build only after the last
      release, never hands out an object whose counter reached zero (re-creates it), keeps one
      Dalamud reference per plugin however often it acquires (same-plugin release/acquire race
      included), leaves the local count unchanged when the share throws, and surfaces a failed or
      cancelled build through the handle's task.
- [x] The real shared object type of the cutscene lookup (with its payload) consists only of
      types from the .NET runtime directory (recursive reflection test).
- [x] The holder of the retained sheet memory is identified (heap dump) and recorded; the build
      releases it afterwards, or the developer has accepted the documented remainder.
- [x] Integration tests (with `ECHODATA_SQPACK`) resolve the concrete lines listed in the plan,
      confirm a `SEQ` and an `A<n>` row are absent, and write per language: entry count, skip
      counts, `pc-adjacent` count, type-token histogram, build time and memory before, after and
      after release; the values are recorded in `EchoData/Dialogue/CLAUDE.md`.
- [x] In-game check with the developer: lines captured as Echosync's extraction yields them
      (Addon Inspector payload view or a temporary `AtkText.Read` log, see plan wave 3) from a voiced cutscene, an unvoiced cutscene, a gender-dependent line, a line
      with an NBSP ellipsis (DE) and a long line split over Talk pages each resolve to the expected
      row key (single-page lines through `FindRowKeys`, each page of a split line through
      `FindRowKeysForPage`; if no split `quest`/`cut_scene` row is met in play, the developer is
      asked whether the integration substitute of T4 item 5 suffices; lines the developer's character
      cannot reach are accepted as checked offline by the developer's decision); the answers (quest sheets used by cutscenes, payload rendering, page
      split, speaker prefix) are recorded in `EchoData/Dialogue/CLAUDE.md`; the temporary log is
      removed from the local Echosync checkout.
- [x] Speaker prefix: the evaluator splits a leading `(-...-)` (up to the first `-)` on the top-level payloads) off each gender
      form, renders the prefix with the text rules (`<pc>` included), collapses the rest again; a
      form whose rest is empty counts as empty; the index text is without the prefix;
      `DisplayedSpeakers(rowKey)` returns the distinct non-empty displayed speakers, female form
      first (empty without a prefix or for an unknown key); a prefix without `-)` stays in the text
      (`prefix-unclosed`); an unsupported macro only inside the prefix keeps the row indexed without
      a displayed speaker (`prefix-unsupported`). Integration (DE, captured texts):
      `quest/005/ManWil005_00550/62` and `/73` -> displayed `???`, key speaker `THANCRED`; `/60` ->
      displayed `Lilira`, key speaker `LILILA`; `/64` -> no displayed speaker.
- [x] Key speaker: `KeySpeaker(rowKey)` returns the speaker parsed from the row's sheet key: strip a
      trailing `_NONE_VOICE`, split at `_`, take the tokens after the third and ignore empty ones;
      exactly one of them not all ASCII digits and not `SYSTEM` (ordinal, case-sensitive) -> that
      token as in the key, otherwise null (also for
      unknown row keys). Concrete cases: `TEXT_KINGBA401_04836_RAHOLLJA_000_000` -> `RAHOLLJA`,
      `TEXT_VOICEMAN_05400_000010_ALPHINAUD` -> `ALPHINAUD`,
      `TEXT_KINGRA101_04960_000180_METEM_000_117` -> `METEM`,
      `TEXT_VOICEMAN_06101_000040_ENDSINGER_NONE_VOICE` -> `ENDSINGER`,
      `TEXT_VOICEMAN_05400_003330_SYSTEM_NONE_VOICE` -> null,
      `TEXT_JOBDRK580_02063_QIB_001_SIDURGU_BATTLETALK_02` -> null, a 3-token key -> null.
- [x] Page lookup: `FindRowKeysForPage` returns, in ordinal sheet name then row id order without
      duplicates, the row keys of every text that equals the normalized page, starts with it, ends
      with it or contains it; outside Japanese the match must touch the text start or end or a
      space on each side (`"Hello world"`: page `"world"` -> key, page `"orld"` -> none); Japanese
      matches at any position; empty or whitespace input gives an empty list; `FindRowKeys` stays
      exact; tests cover first, middle and last page, a part of a word, an ambiguous short page
      (rows `Ja. Gut.` and `Nein. Ja.`, page `Ja.` -> both) and rows 2 and 10 of one sheet in order;
      the time of one call (hit and miss) over each full language is measured, printed and recorded
      (no budget; the developer reviews the number).
- [x] Second capture follow-ups (2026-12-21): `SYSTEM` rows are indexed (journal = `SEQ`, `TODO`,
      `POP`); `KeySpeaker` treats `SYS` like `SYSTEM`; a page starting or ending with `<pc>` matches
      where the text glues `<pc>` to punctuation; the captured DE lines of the second capture (gender,
      player name, two-page row, soft-hyphen wraps, a `SYSTEM` notice) resolve in an integration test.
- [x] Hard constraints hold: `OggNeverReadTests` and the verify grep are green, no new type name
      contains "ogg", Lumina stays `PrivateAssets="all"`, no new package reference.
- [x] `EchoData/Sharing/CLAUDE.md` (protocol, adapter snippet, failure modes), cutscene section in
      `EchoData/Dialogue/CLAUDE.md`, root `CLAUDE.md` structure and area table, roadmap task ticked.
- [x] `VERIFY_LEVEL=quick node .claude/verify.js` green for the final tree.

## Post-merge checks

- `main` contains one squash commit for this plan with both documents archived; CI pipeline on
  `origin/main` green after the developer's push (ci-verify: full).

## Open questions

None. Decided with the developer on 2026-12-20: Talk rows of `cut_scene` + `quest` only (no
journal, no choice rows); full texts in the index (not hashes); rows with other macros left out
and counted; own BCL reference counter for cancellation; T3 identifies the holder of the retained
sheet memory and asks again if it cannot be released. In-game lines are captured in wave 3 with
the developer's help. Decided on 2026-12-21 after the first capture: split the speaker prefix off
and keep displayed and key speaker apart (key speaker rule: the single non-digit, non-`SYSTEM`
token after the third); an unsupported macro only in the prefix keeps the row; add a page lookup
for rows split over Talk pages, space-bounded except Japanese (any position); format stays v1
(unreleased). After the second capture: normalizer hyphenation rule, `SYSTEM` rows indexed, `SYS`
no key speaker, `<pc>` page boundary.
