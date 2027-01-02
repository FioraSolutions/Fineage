using NUnit.Framework;
using UnityEngine;

/// <summary>Refs #3275 — stuck bow arrow visibility after impact and cleanup on pawn pool reuse.</summary>
public sealed class BowStuckArrow3275EditModeTests
{
    [Test]
    public void ProjectileImpactTeardown_keeps_ArrowStick_prefab_visible_after_manager_removal()
    {
        Assert.IsFalse(ProjectileImpactTeardown.ShouldHideVisualsOnRemoval(ProjectileImpactType.ArrowStick));
        Assert.IsFalse(ProjectileImpactTeardown.ShouldDestroyPrefabOnRemoval(ProjectileImpactType.ArrowStick));
        Assert.IsTrue(ProjectileImpactTeardown.ShouldHideVisualsOnRemoval(ProjectileImpactType.EffectOnly));
        Assert.IsTrue(ProjectileImpactTeardown.ShouldDestroyPrefabOnRemoval(ProjectileImpactType.EffectOnly));
    }

    [Test]
    public void StuckArrowAttach_orients_local_plus_X_along_hit_direction_and_parents_on_bone()
    {
        var bone = new GameObject("hit_bone").transform;
        bone.position = new Vector3(2f, 1f, 0f);

        var arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
        arrow.name = Gear.etcName + "17";
        Object.DestroyImmediate(arrow.GetComponent<Collider>());
        arrow.transform.localScale = new Vector3(0.8f, 0.05f, 0.05f);

        Vector3 hitPoint = new Vector3(2.2f, 1.1f, 0.15f);
        Vector3 hitDir = (hitPoint - new Vector3(0f, 1f, 0f)).normalized;

        StuckArrowAttach.ParentOnBone(arrow, bone, hitPoint, hitDir);

        Assert.AreEqual(bone, arrow.transform.parent);
        Assert.IsTrue(arrow.GetComponent<Renderer>().enabled, "stuck arrow renderers must stay visible");

        Vector3 localXWorld = arrow.transform.TransformDirection(Vector3.right);
        Assert.Less(Vector3.Angle(localXWorld, hitDir), 5f, "mesh +X should align with hit direction");

        Object.DestroyImmediate(arrow);
        Object.DestroyImmediate(bone.gameObject);
    }

    [Test]
    public void EntityPawnStuckArrowCleanup_returns_pooled_arrow_children_to_pool_parent()
    {
        var pawn = new GameObject("mob");
        var bone = new GameObject("bone").transform;
        bone.SetParent(pawn.transform, false);

        var poolRoot = new GameObject("_PoolSlot_Arrow");
        poolRoot.SetActive(false);

        var arrow = new GameObject(Gear.etcName + "1345");
        var pooled = arrow.AddComponent<PooledInstance>();
        pooled.Type = ObjectType.Arrow;
        arrow.transform.SetParent(bone, false);

        EntityPawnStuckArrowCleanup.ClearUnderPawn(pawn.transform);

        Assert.IsNull(arrow.transform.parent, "arrow must detach from the mob skeleton");
        Assert.IsFalse(arrow.activeSelf);
        Assert.AreEqual(0, pawn.GetComponentsInChildren<PooledInstance>(true).Length);

        Object.DestroyImmediate(arrow);
        Object.DestroyImmediate(poolRoot);
        Object.DestroyImmediate(pawn);
    }

    [Test]
    public void ResetNpcRuntimeForSpawn_clears_stuck_arrows_under_pawn()
    {
        var mobGo = new GameObject("gremlin_stub");
        var entity = mobGo.AddComponent<MonsterEntity>();

        var arrow = new GameObject(Gear.etcName + "17");
        arrow.AddComponent<PooledInstance>().Type = ObjectType.Arrow;
        arrow.transform.SetParent(mobGo.transform, false);

        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);

        Assert.AreEqual(0, mobGo.GetComponentsInChildren<PooledInstance>(true).Length);
        Object.DestroyImmediate(arrow);
        Object.DestroyImmediate(mobGo);
    }
}