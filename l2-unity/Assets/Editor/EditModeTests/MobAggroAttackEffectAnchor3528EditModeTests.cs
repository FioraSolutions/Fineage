using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #3528: npcgrp attack_effect (aggro puff) and p_u002_a skill shot anchor above the pawn, not capsule center.
/// </summary>
public sealed class MobAggroAttackEffectAnchor3528EditModeTests
{
    static readonly DefaultEffectAttachmentResolver Resolver = new DefaultEffectAttachmentResolver();

    [TearDown]
    public void TearDown() => L2OverheadAnchor.ClearAll();

    [Test]
    public void Npcgrp_attack_effect_parses_to_p_u002_a_class()
    {
        Assert.IsTrue(
            NpcgrpAttackEffectPresentationRules.TryParseLineageEffectClass(
                "LineageEffect.p_u002_a",
                out string shortClass));
        Assert.AreEqual("p_u002_a", shortClass);
    }

    [Test]
    public void Aggro_puff_uses_target_overhead_attachment_point()
    {
        Assert.AreEqual(EffectAttachmentPoint.TargetOverHead, NpcgrpAttackEffectPresentationRules.AttachmentPoint);
    }

    [Test]
    public void Overhead_anchor_sits_above_capsule_center_for_short_and_tall_mobs()
    {
        AssertOverheadAboveCenter(collisionHeightUu: 9f);
        AssertOverheadAboveCenter(collisionHeightUu: 52f);
    }

    [Test]
    public void TryPlayOnEnterCombat_reuses_shared_aggro_lifetime_settings()
    {
        EffectParticle[] before = Resources.FindObjectsOfTypeAll<EffectParticle>();
        int beforeCount = before.Length;

        var root = new GameObject("mob-aggro-lifetime");
        try
        {
            MonsterEntity mob = root.AddComponent<MonsterEntity>();
            mob.Identity = new EntityIdentity { Id = 0 };
            mob.Appearance = new Appearance { CollisionHeight = 25f / L2WorldUnits.UuPerMeter };
            var grp = new Npcgrp { AttackEffect = "LineageEffect.p_u002_a" };
            mob.NpcData = new NpcData(new NpcName { Name = "gremlin" }, grp);

            NpcAttackEffectPresentation.TryPlayOnEnterCombat(mob);
            Assert.AreEqual(1, root.transform.childCount, "aggro puff instance");

            foreach (Transform child in root.transform)
                Object.DestroyImmediate(child.gameObject);

            NpcAttackEffectPresentation.TryPlayOnEnterCombat(mob);
            Assert.AreEqual(1, root.transform.childCount);

            EffectParticle[] after = Resources.FindObjectsOfTypeAll<EffectParticle>();
            Assert.AreEqual(
                beforeCount + 1,
                after.Length,
                "two aggro plays must allocate one shared EffectParticle lifetime settings object");
        }
        finally
        {
            Object.DestroyImmediate(root);
            L2OverheadAnchor.ClearAll();
        }
    }

    static void AssertOverheadAboveCenter(float collisionHeightUu)
    {
        float chMeters = collisionHeightUu / L2WorldUnits.UuPerMeter;
        var root = new GameObject("mob-ch-" + collisionHeightUu);
        try
        {
            var entity = root.AddComponent<MonsterEntity>();
            entity.Appearance = new Appearance { CollisionHeight = chMeters };

            var ctx = new EffectResolveContext
            {
                TargetEntity = entity,
                TargetTransform = root.transform,
                CasterEntity = entity,
                CasterTransform = root.transform,
            };

            Assert.IsTrue(
                Resolver.Resolve(EffectAttachmentPoint.TargetOverHead, ctx, out _, out Vector3 overhead));
            Assert.IsTrue(
                Resolver.Resolve(EffectAttachmentPoint.TargetCenter, ctx, out _, out Vector3 center));

            float minGap = L2OverheadAnchor.NameOffsetMeters * 0.25f;
            Assert.Greater(overhead.y - center.y, minGap,
                "overhead must clear the retail cylinder center for collisionHeightUu=" + collisionHeightUu);

            Vector3 expected = L2OverheadAnchor.GetWorldPos(entity, root.transform);
            Assert.AreEqual(expected.y, overhead.y, 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}