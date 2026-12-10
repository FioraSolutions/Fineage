# UE2 world material ops gap

Source: committed `*.props.txt` under `l2-unity/Assets/Resources/Data/Textures`.
Shared path: `L2Ue2MaterialChain` executes Shader slots (Diffuse, Opacity, Specular,
SpecularityMask, SelfIllumination, SelfIlluminationMask, Detail), Combiner, FinalBlend,
TexPanner, TexOscillator, TexEnvMap, and TexScaler.

A referenced op with no props file is not given a guessed PanRate or combine mode.
The runtime logs `[Ue2Material] material <name> op <class> '<object>' missing props`.

## Modifier references whose property dump is missing

| Op | Object | References |
|---|---|---:|
| `TexPanner` | `evil_fallwater01_pan` | 3 |
| `TexPanner` | `statue_pan` | 3 |
| `TexPanner` | `TexPanner1` | 2 |
| `Combiner` | `de_fire_glow_s` | 1 |
| `Combiner` | `reflection` | 1 |
| `TexEnvMap` | `HighlightEnv01` | 1 |
| `TexEnvMap` | `spenv` | 1 |
| `TexEnvMap` | `statue_sp` | 1 |
| `TexOscillator` | `ssq_water_01_tex` | 1 |
| `TexPanner` | `DE_panner_01` | 1 |
| `TexPanner` | `FX_E_under_pan04` | 1 |
| `TexPanner` | `Orc_Dgn_light002_pan` | 1 |
| `TexPanner` | `elf_water_01` | 1 |
| `TexPanner` | `evil_fallwater02_pan` | 1 |
| `TexPanner` | `pagrio_fx_01_sh` | 1 |
| `TexPanner` | `sp2f_fire_pan` | 1 |

Missing objects: **16**. References by op (including ones that resolve): Combiner 2, TexEnvMap 3, TexOscillator 1, TexPanner 15.

TexScaler and FinalBlend are part of the same evaluator. Committed world props do not
reference them yet; a chain that does is executed when its props are present.

The original `.utx` packages are not in this tree, so this pass cannot extend the
catalog with PanRate / PanDirection / CombineOperation / EnvMapType / oscillation
fields. Those fields have to be dumped losslessly from the packages before the
referenced ops can move.

Some short shader names exist in more than one package with different slot text
(`z_water01` in `interior_aa_t` and `interior_B_t`, plus other `z_*` / grass pairs).
The runtime keys props by that short name. When the two bodies differ ignoring case
it logs `[Ue2Material] material <name> props ambiguous` and does not pick one.

## UE2 mesh particle-colour gate

`MeshEmitter` / `VertMeshEmitter` (`Engine.u`) declare two flags that decide whether the
per-particle colour reaches the mesh material:

```
var(Mesh) bool UseMeshBlendMode;
var(Mesh) bool UseParticleColor;
defaultproperties { UseMeshBlendMode=true }
```

`UseParticleColor` has no `defaultproperties` line, so it defaults to `false`.
Engine rule (`UMeshEmitter::RenderParticles`, `Engine.u`): the emitter DrawStyle is pushed
into `UParticleMaterial.ParticleBlending` only when `UseMeshBlendMode` bit0 is 0. With
`UseMeshBlendMode=true` the mesh renders with its own authored material, so
`ColorMultiplierRange` is not applied to it; `UseParticleColor=true` is the opt-in that
re-enables particle colour on the mesh.

```
particle color applies to a mesh emitter
  IFF  UseMeshBlendMode == false  OR  UseParticleColor == true
  absent UseMeshBlendMode => true    (UE2 default)
  absent UseParticleColor  => false  (UE2 default)
```

Cross-tab of the committed `.uc` corpus `Assets/Resources/Data/Effects/**/*.uc` (mesh
emitters grouped by `(UseMeshBlendMode, UseParticleColor)`):

| `(UseMeshBlendMode, UseParticleColor)` | Emitters | Tinted (`ColorMultiplierRange` != 1) | Tint kept |
|---|---:|---:|---|
| `('false', absent)` | 1095 | 562 | yes |
| `(absent, absent)` | 33 | 6 | **no — gate closes** |
| `('false', 'true')` | 7 | 2 | yes |
| `(absent, 'true')` | 2 | 1 | yes |

The 6 gate-closing emitters are exactly `e_u088_a` MeshEmitter12, 14, 15, 16, 17, 18 — the
quest-guide arrow (`ColorMultiplierRange` 0.2). Their retail mesh material is
`Diffuse=Texture'Etc.fx_m_t0140'` (bright metallic), so the authored 0.2 particle colour
would have made the overhead arrow near-black.

Fineage now gates this in one place, `MeshEmitterParticleColorPolicy.AppliesParticleColor`,
consumed by `L2EffectGeneratorMaterialConfigurator.SetColorMultiplier` (white min/max written
when the gate closes, with a `[L2EffectGenerator]` line naming the emitter). Affected: 6
emitters (the quest arrow). Unaffected: the 562 + 2 + 1 = 565 tinted emitters in the other
three rows (they author `UseMeshBlendMode=False` or `UseParticleColor=True` and keep their
authored tint), plus the untinted remainder of each row.

### Known gaps left unimplemented

| Gap | Scope | Current behaviour |
|---|---|---|
| `Shader.Specular=TexEnvMap'Etc.GoldCubeFX'` env-map specular on mesh materials | Every retail mesh material that authors `Specular`; Fineage's effect pipeline resolves `Diffuse` / `SelfIllumination` / `Opacity` / `Specular` only to find leaf textures (`L2EffectMeshMaterialResolver.ShaderColorProps`, `WalkShaderInputs`) and never evaluates the `TexEnvMap` into a specular pass | Not applied — mesh materials render without the env-map specular highlight. The bright metallic read now comes from the authored diffuse at multiplier 1, not from the env-map. |
| `Shader.ZWrite=false` on the retail mesh material | Retail mesh material property (see `QuestGuide00.props.txt`); Fineage ignores it and derives ZWrite from the emitter DrawStyle in `L2EffectGeneratorMaterialConfigurator.ConfigureRenderState` | Not consulted — the UC DrawStyle wins over the authored material's ZWrite. |
