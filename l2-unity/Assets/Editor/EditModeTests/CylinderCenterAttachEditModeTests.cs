using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Cylinder-relative skill effects (bRelativeToCylinder, e.g. Wind Strike ca at (0,0,-1)) are measured from the
/// center of the pawn's collision cylinder. The anchor must be the CharacterController center itself: a stubby
/// player capsule under a full-height mesh used to anchor at the mesh center, so the "feet" ring floated at the hips.
/// </summary>
public sealed class CylinderCenterAttachEditModeTests
{
    GameObject _pawn;

    [TearDown]
    public void Destroy()
    {
        if (_pawn != null)
            Object.DestroyImmediate(_pawn);
    }

    [Test]
    public void Caster_cylinder_center_is_the_character_controller_center_in_world_space()
    {
        _pawn = new GameObject("pawn");
        _pawn.transform.position = new Vector3(10f, 2f, -3f);
        CharacterController cc = _pawn.AddComponent<CharacterController>();
        cc.height = 0.85f;
        cc.radius = 0.2f;
        cc.center = new Vector3(0f, 0.5f, 0f);

        var context = new EffectResolveContext { CasterTransform = _pawn.transform };
        var resolver = new DefaultEffectAttachmentResolver();

        Assert.IsTrue(resolver.Resolve(EffectAttachmentPoint.CasterCylinderCenter, context, out Transform follow, out Vector3 world));
        Assert.AreSame(_pawn.transform, follow);
        Assert.AreEqual(2.5f, world.y, 0.0001f);
        Assert.AreEqual(10f, world.x, 0.0001f);
        Assert.AreEqual(-3f, world.z, 0.0001f);
    }

    [Test]
    public void A_pawn_without_a_character_controller_fails_loudly()
    {
        _pawn = new GameObject("no-cylinder-pawn");
        var context = new EffectResolveContext { CasterTransform = _pawn.transform };
        var resolver = new DefaultEffectAttachmentResolver();

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("cylinder-relative effect needs a CharacterController: pawn=no-cylinder-pawn"));
        Assert.IsFalse(resolver.Resolve(EffectAttachmentPoint.CasterCylinderCenter, context, out _, out _));
    }
}
