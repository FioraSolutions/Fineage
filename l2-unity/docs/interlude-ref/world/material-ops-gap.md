# UE2 world material ops gap

<!-- material-ops-gap:auto:begin -->

Source: committed `*.props.txt` under `l2-unity/Assets/Resources/Data/Textures`.
Shared path: `L2Ue2MaterialChain` executes Shader slots (Diffuse, Opacity, Specular,
SpecularityMask, SelfIllumination, SelfIlluminationMask, Detail), Combiner, FinalBlend,
TexPanner, TexOscillator, TexEnvMap, and TexScaler.

A referenced op with no props file is not given a guessed PanRate or combine mode.
The runtime logs `[Ue2Material] material <name> op <class> '<object>' missing props`.

## Modifier references whose property dump is missing

| Op | Object | References |
|---|---|---:|
| `TexEnvMap` | `adena_sp` | 9 |
| `TexPanner` | `godard_church_fire_pan` | 2 |
| `Combiner` | `WaterCComb2` | 1 |
| `Combiner` | `WaterCComb3` | 1 |
| `Combiner` | `WaterCcomb` | 1 |

Missing objects: **5**. References by op (including ones that resolve): Combiner 25, FinalBlend 1, TexEnvMap 27, TexOscillator 8, TexPanner 84.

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

<!-- material-ops-gap:auto:end -->

See [UE2 mesh particle-colour gate](material-ops-gap-mesh-particle-colour.md) for
`MeshEmitterParticleColorPolicy`, the committed `.uc` cross-tab, and known effect-pipeline gaps.