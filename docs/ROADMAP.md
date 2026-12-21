# Echodata Roadmap

## M0: SCD voice reader
- [x] MS-ADPCM SCD decoding in memory, Ogg-coded entries never read
- [x] Signal metrics, speech text filter, sample selection, voice actor splits

## M1: Shared game data library
- [x] Rename echoscd to echodata and add the NPC dialogue line lookup (ENpcBase -> candidate rows with row keys)
- [x] GitLab CI (verify, privacy gate) and GitHub snapshot mirror RenNagasaki/EchoData
- [x] Close dialogue lookup gaps from Echosync test T10 (unlinked intermediate values unresolved, guildleve assignment Talk)
- [ ] Echosync uses the dialogue line lookup (submodule echodata)
- [x] Echokraut moved to the echodata submodule and namespaces
- [x] Cutscene text lookup: cut_scene and quest Talk rows indexed per language (normalized text -> row keys), shared between plugins through the Dalamud data share

## Backlog
- Shared developer placeholder filter for dialogue lines (Echokraut's `HarvestTextFilter` list plus `\u7a7a\u30e9\u30d9\u30eb` "empty label", found in `quest/003/SubWil028_00389` row 54 in DE/FR/JA), usable by Echosync and Echokraut.
- Evaluate the remaining text macros for the cutscene text lookup (DeNoun/FrNoun/EnNoun, Sheet names, class, race, Grand Company and time conditions): such rows are left out of the index today (measured 2026-12-20: about 1k Talk rows in EN, 5-9k in DE/FR/JA).
