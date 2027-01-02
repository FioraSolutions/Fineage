# Interlude extract

One-shot catalog of the official Interlude client: DAT tables, Unreal package indexes, PE packer notes, and skill-visual resolution.

```bash
python3 tools/interlude-extract/extract_all.py \
  --client "$HOME/Downloads/L2_Interlude_Client/Lineage II" \
  --extract-root "$HOME/Projects/Fineage-ref-extracted" \
  --docs l2-unity/Docs/interlude-ref
```

Committed output is text only (`l2-unity/Docs/interlude-ref`). Decrypted packages, PNG, and WAV stay under `--extract-root` (outside git).

| Script | Role |
|--------|------|
| `extract_all.py` | Entry point: DAT decrypt/parse, package decrypt/index, PE inspect, skill visuals, README |
| `export_skill_effects.sh` | Dump Interlude `skill.usk` skill-effect table via Cruma 1.2.0 `listVisuals()` |
| `ExportSkillEffects.java` | Helper used by that script; the script compiles it into a temp dir against Cruma, no `.class` in git |
| `ddf_parser.py` | l2asm DDF reader (ASCF/CNTR, UNICODE, MTX/MAT, ENBBY) |
| `decrypt.py` | Lineage2Ver413 DAT via l2encdec; Ver111/121 XOR packages |
| `package_index.py` | UE2 name/import/export index |
| `inspect_binaries.py` | PE section/entropy packer ID and string dump |
| `UScriptDump` | UELib decompiler for `.u` scripts (Interface, Engine, …) |
| `ddf/Interlude/*.ddf` | Community DAT schemas (two Interlude corrections: huntingzone `ASCF extra`, logongrp floats) |

`l2encdec` is not committed; use the Darwin binary already under `tools/interlude-dat/l2encdec-bin/`.

| `export_package_properties.sh` | Lossless JSON dump of every property on every object in `skill.usk` plus `lineageeffect.u` |
| `build_skill_effect_placement.py` | Placement TSV/JSON, skill-effect-sounds TSV/JSON, gap report, and sharded dump parts from that JSON |
| `build_vfx_anchor_catalog.py` | #3569 bundle: anim-notify FX, npcgrp body FX, IL empty-desc H5 evidence, skill resolution index, Fineage mismatch report (`docs/interlude-ref/vfx-anchors/`) |
| `write_lineageeffect_uc.py` | Writes complete LineageEffect `.uc` defaultproperties (including `Begin Object` emitter blocks) from the lossless JSON dump. UScriptDump drops the Emitters arrays; the generator still parses `.uc`, so this is the single path that keeps emitters lossless. |
| `build_skill_visual_runtime.py` | StreamingAssets skill-visual tables plus the missing-assets TSV (leftovers only). |
| `effect_prefab_resolver.py` | Interlude-backed `effect-prefabs.txt` path selection when duplicate prefab stems exist. |
| `build_skill_effect_sounds.py` | Derived sound table used by the placement gap report. |

| `MeshAnimationNotifyReader.java` | Reads every AnimNotify binding (time + object) from MeshAnimation sequences. Cruma keeps only AttackShot/PreShot/Channeling times; this reader is what the ukx dump and `anim-sequence-notifies` table use. |
| `ExtractUaxWaves.java` | Writes official Sound wave payloads from a `.uax` to WAV/OGG under an extract-root, grouped by the export outer (no package binary). |
| `import_official_item_mon_chr_waves.py` | Copies extracted item/monster/character waves into Resources and writes `official-waves.tsv`. |
| `export_client_packages.sh` | Lossless JSON dump of named packages (maps `.unr`, sounds `.uax`, animations `.ukx`, env/UI `.u`). Uses Cruma `UObjectLoader.exportProperties` so map actors (Emitter, Light, MusicVolume, ZoneInfo, …) keep every property. Model/Polys exports and volume actors (MusicVolume, WaterVolume, PhysicsVolume, BlockingVolume, AmbientVolume, Volume, DefaultPhysicsVolume) also dump official brush bounds, polys/vertices, PrePivot, and scale. Lightmap payloads are omitted. |
| `build_world_sound_gap.py` | Derived world/sound tables and `docs/interlude-ref/world/gap-report.md` from those dumps vs the Fineage tree. |

## World map emitters (#1677)

`write_official_world_emitters.py` reads official `.unr` dumps and writes:

- `l2-unity/Assets/StreamingAssets/Data/Meta/Effects/official-world-emitters.json.gz`
- `l2-unity/Assets/Resources/Data/Effects/world/we_<hash>/we_<hash>.uc`

Generate prefabs (when the Unity Editor is not already running):

```
Unity -batchmode -nographics -quit -projectPath l2-unity \
  -executeMethod L2EffectGeneratorWindow.GenerateWorldMapEmittersCli \
  -logFile /tmp/world-emitters-1677.log
```

Prefabs are written next to each `.uc`. `OfficialWorldEmitterPlayback` instances them at official Location/Rotation/DrawScale. Missing prefabs or `SpawnSound` waves are logged and not replaced.

## Dump array repair and height-source check (M1 login lobby)

| Script | Role |
|--------|------|
| `ue2_props.py` | UE2 v123 tagged-property reader over a decrypted package (export/import refs, RF_HasStack frame, raw array payloads). |
| `repair_dump_arrays.py` | Fills the array elements the Cruma dumper drops (`array_size` only): object arrays → `object_array`, `array<int>` → `int_array`, struct arrays → `"array_elements": "undecoded"` + `array_inner_type`. Element type comes from the committed `.uc` declaration. Cruma-filled arrays must re-decode equal. Keeps the dumper's JSON text byte-for-byte outside the touched arrays. `--check` exits 1 when a dump is not repaired. Run after `export_client_packages.sh`. |
| `test_repair_dump_arrays.py` | Golden: Lobby `SceneManager0.Actions == [ActionWarp0]`, `ActionWarp0.IntPoint == InterpolationPoint5`, Emitters arrays unchanged, no non-empty array without elements or an `undecoded` marker. |
| `terrain_map_ref.py verify` | Compares a committed `Height.*.bmp` texel by texel with the level-owned source (`ExportLevelHeight.java` owner.json; G16 mip order, or the TerrainInfo vertex grid when present) and records the source sha256 in `l2-unity/docs/interlude-ref/world/height-sources.tsv`. |
| `terrain_map_ref.py check-manifest` | CI (no client): every committed `Height.*.bmp` hashes to its recorded source. |

Regenerate a height BMP: `java -cp L2TerrainExtractor-all.jar tools/interlude/ExportLevelHeight.java "$CLIENT" "$CLIENT/maps/<map>.unr" <out>` then `terrain_map_ref.py apply --owner <out>/owner.json --bmp <Height.bmp>` and `verify --manifest`.


## Sources of truth (one per kind of data)

| Data | Single source | Single reader/writer | Check |
|------|---------------|----------------------|-------|
| `*.props.txt` (material props) | original packages, as umodel/Cruma print them | never edited by hand | `check_props_corpus.py --src <umodel export>` (every committed file against its original, field by field; 757/757 equal at #2023) |
| Package properties as JSON | Cruma | `ExportPackageProperties.java` | `export_package_properties.sh` |
| Texture PNG | original `.utx` | `tools/interlude/ExportNamedTextures.java` via `TextureDecoder` (the only mip lookup is `TextureUtils.findMip`) | `TextureTailSelfTest` in `scripts/check-interlude-javac.sh` |
| Package decrypt (Python) | l2encdec / XOR | `decrypt.py` | `extract_all.py` |
| UE2 indexes | the committed tree | `Data/Meta/Materials/ue2-*.tsv` | `test_ue2_indexes.py` (rows exist, kind folder matches, no duplicates) |

Umodel export layout for the props check: `<export>/<pkg>/<Class>/<Name>.props.txt` (Class = Shader, Texture, FinalBlend, ...). The corpus keeps `Materials/` for many of the same files, so the check matches by package and name. The check covers `Data/Textures`; StaticMesh and SysTextures props are not covered yet.

Known leftovers: Primitive_FieldOBJ_T has 60 assets committed both as `.png` and `.tga` (the indexes list them once now); `Materials/` vs `Shader/` placement of props is decided by the writer rewrite, not here.
