# LineageWeaponsTex committed shield slot materials (`*_sh`)

Retail source: Interlude `LineageWeaponsTex.utx` (export in `/tmp/fineage-2844-utx-dump/LineageWeaponsTex.json` during #2844 / PR #2962).

Authoritative class resolution (same as `ue2-weapon-twosided.tsv`): **FinalBlend → Shader → Texture** export with the material stem name.

| material | class | TwoSided | bMasked | AlphaTest | AlphaRef |
|---|---|---:|---:|---:|---:|
| Mon_monk_warrior_shield_t00_sh | Texture | false | false | false | — |
| aspis_t00_sh | Texture | false | false | false | — |
| avadon_shield_t00_sh | Texture | false | false | false | — |
| bone_shield_t00_sh | Texture | false | false | false | — |
| bronze_shield_t00_sh | Texture | false | false | false | — |
| buckler_t00_sh | Texture | false | false | false | — |
| buckler_t01_sh | Texture | false | false | false | — |
| chain_shield_t00_sh | Texture | false | false | false | — |
| dark_crystal_shield_t00_sh | Shader | true | false | false | — |
| dark_dragon_shield_t00_sh | Texture | false | false | false | — |
| doom_shield_t00_sh | Texture | true | false | false | — |
| duskk_shield_t00_sh | Texture | true | true | true | 127 |
| dwarven_chain_shield_t00_sh | Texture | false | false | false | — |
| eldarake_t00_sh | Texture | false | false | false | — |
| full_plate_shield_t00_sh | Texture | true | true | true | 127 |
| glorious_shield_t00_sh | Texture | true | true | true | 127 |
| hoplon_t00_sh | Texture | false | false | false | — |
| imperial_crusader_shield_t00_sh | FinalBlend | true | false | true | 160 |
| imperial_crusader_shield_t01_sh | Texture | false | false | false | — |
| implosion_shield_t00_sh | Texture | false | false | false | — |
| kite_shield_t00_sh | Texture | false | false | false | — |
| knight_shield_t00_sh | Texture | false | false | false | — |
| leather_shield_t00_sh | Texture | false | false | false | — |
| masterpiece_shield_t00_sh | Texture | false | false | false | — |
| plate_shield_t00_sh | Texture | false | false | false | — |
| pledge_shield_t00_sh | Texture | false | false | false | — |
| round_shield_t00_sh | Texture | false | false | false | — |
| round_shield_t01_sh | Texture | false | false | false | — |
| sages_shield_t00_sh | Texture | true | true | true | 127 |
| shield_of_assistance_t00_sh | Texture | false | false | false | — |
| shield_of_barkasilenos_t00_sh | Texture | false | false | false | — |
| shield_of_grace_t00_sh | Texture | false | false | false | — |
| shield_of_imperial_warlord_zombie_t00_sh | Shader | false | false | false | — |
| shield_of_ketraorc_t00_sh | Texture | false | false | false | — |
| shield_of_nightmare_t00_sh | FinalBlend | true | false | true | 120 |
| shield_of_pledge_t00_sh | Texture | false | false | false | — |
| shield_of_sola_eclipse_t00_sh | Texture | false | false | false | — |
| shield_of_victory_t00_sh | Texture | false | true | true | 127 |
| shrnoens_shield_t00_sh | Texture | true | false | false | — |
| skeleton_buckler_t00_sh | Texture | true | true | true | 127 |
| small_shield_t00_sh | Texture | false | false | false | — |
| small_shield_t01_sh | Texture | false | false | false | — |
| square_shield_t00_sh | Texture | false | false | false | — |
| tower_shield_t00_sh | Texture | false | false | false | — |

## PR #2962 reviewer notes

- **shield_of_victory_t00_sh** — retail `Texture.bMasked` only (no `bTwoSided`): **cutout 127**, **one-sided**. Enchant glow uses `buckler_t01_sh`, not a second FinalBlend on this stem.
- **imperial_crusader_shield_t01_sh** — retail plain `Texture` (no mask, no two-sided). **t00** is `FinalBlend` TwoSided + AlphaTest 160; **t01** does not inherit t00 flags in UTX.

Shader default: `L2/World/ActorModulate2X` already declares `_AlphaClip` default **0** in `L2ActorModulate2X.shader` (no PR shader change required).