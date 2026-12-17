using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2309: every <see cref="MeshFilter"/> under <see cref="L2WaterVolumeSurface"/> in a tile
/// <c>StaticMeshes.prefab</c> must not carry a <see cref="MeshCollider"/>.
/// </summary>
public sealed class L2WaterVolumeColliderExcludeEditModeTests
{
    [Test]
    public void Every_water_volume_surface_subtree_has_no_mesh_collider()
    {
        string mapsAbs = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        Assert.IsTrue(Directory.Exists(mapsAbs), mapsAbs);
        int markerCount = 0;
        foreach (string tileDir in Directory.GetDirectories(mapsAbs))
        {
            string tileId = Path.GetFileName(tileDir);
            string prefabPath = L2InterludeMapPaths.StaticMeshesPrefabAssetPath(tileId);
            if (!File.Exists(prefabPath))
                continue;

            GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefabRoot, prefabPath);

            foreach (L2WaterVolumeSurface marker in prefabRoot.GetComponentsInChildren<L2WaterVolumeSurface>(true))
            {
                markerCount++;
                foreach (MeshFilter mf in marker.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null)
                    {
                        throw new System.InvalidOperationException(
                            tileId + ": water MeshFilter on '" + mf.gameObject.name + "' in " + prefabPath
                            + " has null sharedMesh");
                    }

                    Assert.IsNull(
                        mf.GetComponent<MeshCollider>(),
                        tileId + ": water must not have MeshCollider (" + prefabPath + " / "
                        + mf.gameObject.name + ")");
                }
            }
        }

        Assert.Greater(markerCount, 0,
            "expected at least one " + nameof(L2WaterVolumeSurface) + " under "
            + L2InterludeMapPaths.MapsAssetRoot);
    }
}