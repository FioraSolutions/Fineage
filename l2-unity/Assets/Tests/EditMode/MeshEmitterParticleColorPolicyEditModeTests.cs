using NUnit.Framework;

/// <summary>
/// Quest arrow regression: e_u088_a's MeshEmitter12/14/15/16/17/18 author
/// ColorMultiplierRange=0.2 and leave UseMeshBlendMode unset. UE2's
/// UMeshEmitter::RenderParticles only pushes the emitter DrawStyle into
/// UParticleMaterial.ParticleBlending when UseMeshBlendMode bit0 is clear, so those meshes
/// render with their own authored material and the 0.2 particle colour must not dim them.
/// Applying it unconditionally turned the overhead quest arrow near-black while radar and
/// retail show the bright metallic texture. Every other tinted mesh emitter in the UC corpus
/// sets UseMeshBlendMode=false or UseParticleColor=true and keeps its tint.
/// </summary>
public sealed class MeshEmitterParticleColorPolicyEditModeTests
{
    [Test]
    public void GateClosesWhenBothFlagsTakeTheUe2Defaults()
    {
        // MeshEmitter.uc: UseMeshBlendMode=true in defaultproperties, UseParticleColor absent.
        Assert.IsFalse(MeshEmitterParticleColorPolicy.AppliesParticleColor(
            useMeshBlendMode: true, useParticleColor: false));
    }

    [Test]
    public void ExplicitMeshBlendModeFalseAppliesParticleColor()
    {
        // e_u088_a MeshEmitter8 (etc_spawn00 beam) authors UseMeshBlendMode=False.
        Assert.IsTrue(MeshEmitterParticleColorPolicy.AppliesParticleColor(
            useMeshBlendMode: false, useParticleColor: false));
    }

    [Test]
    public void UseParticleColorOptsBackInUnderMeshBlendMode()
    {
        Assert.IsTrue(MeshEmitterParticleColorPolicy.AppliesParticleColor(
            useMeshBlendMode: true, useParticleColor: true));
    }

    [Test]
    public void BothFlagsApplyParticleColor()
    {
        Assert.IsTrue(MeshEmitterParticleColorPolicy.AppliesParticleColor(
            useMeshBlendMode: false, useParticleColor: true));
    }
}
