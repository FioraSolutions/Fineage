using NUnit.Framework;
using UnityEngine;

/// <summary>
/// bRelativeToCylinder skill offsets start at the cylinder center, but CasterCenter/TargetCenter resolve to the
/// body (mesh bounds) center when the capsule sits low (player capsules: h~0.85 under a full-height mesh). The shared
/// resolver exposes the anchor -> retail cylinder-center delta so SkillVisualPlayback.ResolveOffset lands (0,0,-1) on the floor.
/// </summary>
public sealed class CylinderCenterDeltaEditModeTests
{
    GameObject _pawn;

    [TearDown]
    public void Destroy()
    {
        if (_pawn != null)
            Object.DestroyImmediate(_pawn);
    }

    // The cylinder center comes from the retail cylinder (Appearance, meters for an NPC), not from the controller.
    static GameObject MakePawn(float ccCenterY, float meshHeight, float retailHalfHeightM = -1f)
    {
        var pawn = new GameObject("pawn");
        MonsterEntity entity = pawn.AddComponent<MonsterEntity>();
        entity.Identity = new EntityIdentity { EntityType = EntityType.Monster };
        float half = retailHalfHeightM > 0f ? retailHalfHeightM : ccCenterY;
        entity.Appearance = new Appearance { CollisionRadius = 0.2f, CollisionHeight = half };
        CharacterController cc = pawn.AddComponent<CharacterController>();
        cc.height = 0.85f;
        cc.radius = 0.2f;
        cc.center = new Vector3(0f, ccCenterY, 0f);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.transform.SetParent(pawn.transform, false);
        body.transform.localScale = new Vector3(0.5f, meshHeight, 0.5f);
        body.transform.localPosition = new Vector3(0f, meshHeight * 0.5f, 0f);
        return pawn;
    }

    [Test]
    public void Low_capsule_under_a_tall_mesh_gives_the_delta_from_body_center_to_cylinder_center()
    {
        _pawn = MakePawn(0.5f, 1.8f); // capsule center at 28% of the mesh -> resolver anchors on the mesh center 0.9

        Assert.IsTrue(DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(null, _pawn.transform, EffectAttachmentPoint.CasterCenter, out Vector3 delta));
        Assert.AreEqual(-0.4f, delta.y, 0.001f);
        Assert.AreEqual(0f, delta.x, 0.001f);
        Assert.AreEqual(0f, delta.z, 0.001f);
    }

    [Test]
    public void Capsule_at_mid_height_is_already_the_anchor()
    {
        _pawn = MakePawn(0.9f, 1.8f, 0.9f);

        Assert.IsTrue(DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(null, _pawn.transform, EffectAttachmentPoint.CasterCenter, out Vector3 delta));
        Assert.AreEqual(0f, delta.magnitude, 0.001f);
    }

    [Test]
    public void Pawn_without_a_controller_reports_no_delta()
    {
        _pawn = new GameObject("no-cc");

        Assert.IsFalse(DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(null, _pawn.transform, EffectAttachmentPoint.CasterCenter, out _));
    }

    [Test]
    public void Root_anchor_is_the_feet_so_the_delta_is_the_cylinder_center_height()
    {
        _pawn = MakePawn(0.5f, 1.8f);

        Assert.IsTrue(DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
            null, _pawn.transform, EffectAttachmentPoint.CasterRoot, out Vector3 delta));
        Assert.AreEqual(0.5f, delta.y, 0.001f);
    }

    [Test]
    public void Attachment_without_a_cylinder_origin_reports_no_delta()
    {
        _pawn = MakePawn(0.5f, 1.8f);

        Assert.IsFalse(DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
            null, _pawn.transform, EffectAttachmentPoint.WeaponSocket, out _));
    }
}
