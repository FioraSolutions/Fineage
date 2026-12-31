using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #3095 PR B: TargetCenter / impact anchors use the retail cylinder center (mid-body), not pawn feet.
/// </summary>
public sealed class SkillCastTargetCenter3095EditModeTests
{
    [Test]
    public void TargetCenter_world_position_is_retail_cylinder_center_not_feet()
    {
        var pawn = new GameObject("target-center-3095");
        try
        {
            MonsterEntity entity = pawn.AddComponent<MonsterEntity>();
            entity.Appearance = new Appearance { CollisionRadius = 0.3f, CollisionHeight = 1.2f };
            pawn.transform.position = new Vector3(4f, 2f, -3f);

            var resolver = new DefaultEffectAttachmentResolver();
            var context = new EffectResolveContext
            {
                TargetEntity = entity,
                TargetTransform = pawn.transform,
            };
            Assert.IsTrue(
                resolver.Resolve(EffectAttachmentPoint.TargetCenter, context, out _, out Vector3 world),
                "TargetCenter must resolve with retail collision on the pawn");

            Vector3 expected = RetailPawnCylinder.CenterWorld(pawn.transform, 1.2f);
            Assert.AreEqual(expected, world, "resolver TargetCenter matches RetailPawnCylinder center");
            Assert.AreEqual(2f, pawn.transform.position.y, 0.001f, "feet Y");
            Assert.AreEqual(3.2f, world.y, 0.001f, "cylinder center Y = feet + half-height (not feet)");

            Assert.IsTrue(
                DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
                    entity, pawn.transform, EffectAttachmentPoint.TargetCenter, out Vector3 delta));
            Assert.AreEqual(0f, delta.magnitude, 0.001f, "offset origin is already the cylinder center");
        }
        finally
        {
            Object.DestroyImmediate(pawn);
        }
    }

    [Test]
    public void Skill_cast_sound_impact_follows_target_center_after_move()
    {
        var targetGo = new GameObject("impact-sound-target");
        try
        {
            var target = targetGo.AddComponent<NpcEntity>();
            target.Identity = new EntityIdentity { Id = 3095002 };
            target.Appearance = new Appearance { CollisionRadius = 0.3f, CollisionHeight = 1.0f };
            Vector3 feet = new Vector3(50f, 1f, -8f);
            targetGo.transform.position = feet;

            Vector3 center = SkillCastSound.ResolveTargetCylinderCenterWorld(target);
            Assert.AreEqual(feet.y + 1.0f, center.y, 0.001f, "mid-body center, not feet");
            Assert.Greater(center.y, feet.y + 0.01f);
        }
        finally
        {
            Object.DestroyImmediate(targetGo);
        }
    }
}