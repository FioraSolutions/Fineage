# Runtime Classic text tables vs Interlude C6 (#3140)

Authority for string/name tables: `l2-unity/docs/interlude-ref/dats/*.tsv`.

Regenerate this file: `python3 scripts/check_classic_runtime_tables_3140.py --write-report`.

## Legacy `*Classic*` runtime tables (issue scope)

| Legacy Classic file | Runtime replacement | C6 authority | CI guard | Status |
|---------------------|---------------------|--------------|----------|--------|
| `SysString_Classic-eu.txt` | `sysstring-e.tsv` | `dats/sysstring-e.tsv` | `scripts/check_sysstring_c6_parity.py` | **clean** |
| `SystemMsg_Classic-eu.txt` | `systemmsg-e.tsv` | `dats/systemmsg-e.tsv` | `scripts/check_systemmsg_c6_parity.py` | **clean** |
| `NpcName_Classic-eu.txt` | `npcname-e.tsv` | `dats/npcname-e.tsv` | `scripts/check_npcname_c6_parity.py` | **clean** |
| `SkillName_Classic-eu.txt` | `skillname-e.tsv` | `dats/skillname-e.tsv` | `scripts/check_skillname_c6_parity.py` | **clean** |
| `Skillgrp_Classic.txt` | `Skillgrp_Interlude.txt + Skillgrp_Supplement.txt` | `dats/skillgrp.tsv + dats/skillgrp-supplement.txt` | `scripts/check_skillgrp_c6_parity.py` | **clean** |
| `Npcgrp_Classic.txt` | `Npcgrp.txt` | `dats/npcgrp-runtime.txt` | `scripts/check_npcgrp_c6_parity.py` | **clean** |
| `ActionName_Classic-eu.txt` | `(deleted — ActionName-Interlude-eu.txt)` | `dats/actionname-e.tsv` | `scripts/check_sysstring_c6_parity.py` | **clean** |

### Notes

- **SysString_Classic-eu.txt**: Byte-identical to interlude-ref; TradeWnd id 1337 is Confirm (#3150).
- **SystemMsg_Classic-eu.txt**: Byte-identical to interlude-ref (#3171).
- **NpcName_Classic-eu.txt**: Byte-identical to interlude-ref (#3174).
- **SkillName_Classic-eu.txt**: Byte-identical to interlude-ref; Skillname_interlude seed removed (#3175).
- **Skillgrp_Classic.txt**: Supplement holds 14448 Interlude skill level rows for non-visual columns only (#3175).
- **Npcgrp_Classic.txt**: Runtime trimmed to Interlude npc ids; authority npcgrp-runtime.txt (#3176).
- **ActionName_Classic-eu.txt**: Was never loaded; removed with SysString PR (#3150).

## Related Interlude-only tables (never `*Classic*` at runtime, #2043)

| | Runtime | Authority | Verified by | Status |
|--|---------|-----------|-------------|--------|
| | `Armorgrp_interlude.txt` | `dats/armorgrp.tsv` | `InterludeItemTablesSelfSufficientEditModeTests` | **clean** |
| | `Weapongrp_interlude.txt` | `dats/weapongrp.tsv` | `InterludeItemTablesSelfSufficientEditModeTests` | **clean** |
| | `EtcItemgrp_interlude.txt` | `dats/etcitemgrp.tsv` | `InterludeItemTablesSelfSufficientEditModeTests` | **clean** |
| | `Itemname-e_interlude.txt` | `dats/itemname-e.tsv` | `InterludeItemTablesSelfSufficientEditModeTests` | **clean** |

## Stray `*Classic*.txt` under meta paths

None under `StreamingAssets/Data/Meta` or `Resources/Data`.

## Local Interlude C6 re-extract

All issue-scope Classic runtime tables are **clean** on pinned `interlude-ref` in git.
Re-run `tools/interlude-extract/extract_all.py` on a Mac with the official client only when adding new DAT rows or refreshing authority TSVs — not to fix Classic drift.
