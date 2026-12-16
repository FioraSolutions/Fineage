using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2309: WaterVolume sheets under StaticMeshes.prefab are tagged with
/// <see cref="L2WaterVolumeSurface"/> and must never receive t3d collision or MeshColliders.
/// </summary>
public sealed class L2WaterVolumeColliderExcludeEditModeTests
{
    const string Tile17_25Prefab = "Assets/Resources/Data/Maps/17_25/StaticMeshes.prefab";

    [Test]
    public void Tile_17_25_water_has_marker_no_mesh_collider_sync_and_bake_succeed()
    {
        GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(Tile17_25Prefab);
        Assert.IsNotNull(prefabRoot, Tile17_25Prefab);

        var marker = prefabRoot.GetComponentInChildren<L2WaterVolumeSurface>(true);
        Assert.IsNotNull(marker, "run L2InterludeWaterVolumes to rebuild water with L2WaterVolumeSurface");

        foreach (MeshFilter mf in prefabRoot.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || !L2WaterVolumeSurface.IsInWaterVolumeSubtree(mf.gameObject))
                continue;
            Assert.IsNull(mf.GetComponent<MeshCollider>(),
                mf.gameObject.name + " must not have MeshCollider (water sheet)");
        }

        GameObject root = PrefabUtility.LoadPrefabContents(Tile17_25Prefab);
        try
        {
            Assert.DoesNotThrow(() => L2InterludeStaticMeshActorCollisionSync.SyncPrefab(root, "17_25"));
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null)
                    continue;
                Assert.IsFalse(
                    L2WaterVolumeSurface.IsInWaterVolumeSubtree(mf.gameObject)
                    && mf.GetComponent<L2InterludeStaticMeshActorCollision>() != null,
                    "water sheets must not get t3d StaticMeshActor collision flags");
                if (!L2WaterVolumeSurface.IsInWaterVolumeSubtree(mf.gameObject))
                    continue;
                Assert.IsNull(mf.GetComponent<MeshCollider>(), "water must not get MeshCollider during bake");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}