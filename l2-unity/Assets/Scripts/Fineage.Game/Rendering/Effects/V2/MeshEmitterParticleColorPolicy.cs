/// <summary>
/// UE2 mesh particle-colour gate, as MeshEmitter / VertMeshEmitter use it in Interlude.
///
/// One question decides whether a mesh emitter tints its mesh by the per-particle colour
/// (ColorMultiplierRange / ColorMulMin / ColorMulMax): is the emitter letting the mesh
/// render with the mesh's own authored material, or is it pushing its DrawStyle into
/// UParticleMaterial.ParticleBlending?
/// <list type="bullet">
/// <item>UseMeshBlendMode=true (the UE2 default when the UC omits it) means UMeshEmitter
/// pushes no DrawStyle, so the mesh keeps its own material and the particle colour is not
/// applied to it. UseParticleColor=true is the explicit opt-in that re-enables the tint.</item>
/// <item>UseMeshBlendMode=false means the DrawStyle decides the blend and the particle colour
/// is applied as usual, whatever UseParticleColor says.</item>
/// </list>
/// Engine: UMeshEmitter::RenderParticles reads UseMeshBlendMode bit0 to decide whether to set
/// UParticleMaterial.ParticleBlending. Consequence: a mesh that authors a dim
/// ColorMultiplierRange but leaves UseMeshBlendMode unset renders at its authored material
/// brightness, not dimmed. e_u088_a's quest-guide arrow emitters are exactly that case
/// (ColorMultiplierRange 0.2, no UseMeshBlendMode) — applying 0.2 makes the arrow near-black.
/// </summary>
public static class MeshEmitterParticleColorPolicy
{
    /// <summary>UE2: a mesh emitter ignores particle color while it uses the mesh's own blend mode.</summary>
    public static bool AppliesParticleColor(bool useMeshBlendMode, bool useParticleColor) =>
        !useMeshBlendMode || useParticleColor;
}
