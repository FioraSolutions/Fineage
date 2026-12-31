using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Guards production spawn paths that must call <see cref="MotionGraphAvatar.EnsureForBarePawn"/>.
/// EditMode cast fixtures use <see cref="EditModeMotionPipelineHarness"/> instead — this test ensures
/// production never regresses.
/// </summary>
public sealed class EditModeMotionPipelineSpawnPathEditModeTests
{
    const string GremlinPrefab =
        "Assets/Resources/Data/Animations/LineageMonsters/gremlin_m00/gremlin_m00.prefab";

    static void AssertBarePawnRigRecorded(GameObject pawnRoot, string pathLabel)
    {
        Assert.IsNotNull(pawnRoot, pathLabel + ": spawn returned null");
        Animator animator = pawnRoot.GetComponentInChildren<Animator>(true);
        Assert.IsNotNull(animator, pathLabel + ": no Animator on spawned pawn");
        Assert.IsTrue(
            MotionGraphAvatar.HasRecordedRig(animator),
            pathLabel + ": spawn must call MotionGraphAvatar.EnsureForBarePawn (recorded rig missing)");
        Assert.IsNotNull(
            animator.GetComponent<MotionGraphAvatar>(),
            pathLabel + ": MotionGraphAvatar host component missing after EnsureForBarePawn");
    }

    [Test]
    public void Production_bare_pawn_spawn_paths_record_motion_graph_rig()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GremlinPrefab);
        Assert.IsNotNull(prefab, GremlinPrefab);

        var identity = new EntityIdentity
        {
            Id = 9303095,
            NpcId = 20001,
            EntityType = EntityType.Monster,
        };
        identity.SetPosX(100f);
        identity.SetPosY(0f);
        identity.SetPosZ(100f);
        identity.RememberServerPosition();

        GameObject nonPool = EntitySpawnShared.AcquireNpcGameObject(null, prefab, identity);
        try
        {
            AssertBarePawnRigRecorded(nonPool, "EntitySpawnShared.AcquireNpcGameObject (non-pool)");
        }
        finally
        {
            Object.DestroyImmediate(nonPool);
        }

        ModelTable savedModels = TablePacketServices.Models;
        ModelTable models = new ModelTable();
        models.InitializeCharacterSpawnTables();
        TablePacketServices.Bind(models: models);

        GameObject poolHost = new GameObject("spawn-path-pool-host");
        try
        {
            ObjectPoolManager pool = poolHost.AddComponent<ObjectPoolManager>();
            pool.pools = new List<ObjectPoolManager.Pool>();
            AssignPoolParent(pool, poolHost.transform);
            // InitializePoolDictionaries → PrewarmUserContainers reads ObjectPoolPacketServices.Models
            // (same as production pool Start and PooledMonsterDeath2124EditModeTests).
            pool.InitializePoolDictionaries();
            pool.AddPrefabToPool(ObjectType.Monster, prefab, 1);
            GameObject pooled = pool.SpawnFromPool(ObjectType.Monster, prefab);
            try
            {
                AssertBarePawnRigRecorded(pooled, "AbstractPoolManager.CopyObject (pooled monster)");
            }
            finally
            {
                if (pooled != null)
                    Object.DestroyImmediate(pooled);
            }
        }
        finally
        {
            Object.DestroyImmediate(poolHost);
            TablePacketServices.RestoreModelsBinding(savedModels);
        }
    }

    static void AssignPoolParent(ObjectPoolManager pool, Transform parent)
    {
        var serialized = new SerializedObject(pool);
        SerializedProperty poolParent = serialized.FindProperty("poolParent");
        Assert.IsNotNull(poolParent, "ObjectPoolManager.poolParent serialized field missing");
        poolParent.objectReferenceValue = parent;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}