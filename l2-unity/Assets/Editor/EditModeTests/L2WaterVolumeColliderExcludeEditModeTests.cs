using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2309: every official <c>&lt;tile&gt;_Water.asset</c> sheet in StaticMeshes.prefab is tagged with
/// <see cref="L2WaterVolumeSurface"/> and must not carry a <see cref="MeshCollider"/>.
/// </summary>
public sealed class L2WaterVolumeColliderExcludeEditModeTests
{
    const string MapsRoot = "Assets/Resources/Data/Maps";

    [Test]
    public void Every_official_water_sheet_has_marker_and_no_mesh_collider()
    {
        string mapsAbs = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        Assert.IsTrue(Directory.Exists(mapsAbs), mapsAbs);
        int tilesChecked = 0;
        foreach (string tileDir in Directory.GetDirectories(mapsAbs))
        {
            string tileId = Path.GetFileName(tileDir);
            string waterAsset = MapsRoot + "/" + tileId + "/" + tileId + "_Water.asset";
            if (!File.Exists(Path.Combine(Application.dataPath, "Resources/Data/Maps", tileId, tileId + "_Water.asset")))
                continue;
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Mesh>(waterAsset), waterAsset);

            string prefabPath = MapsRoot + "/" + tileId + "/StaticMeshes.prefab";
            GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefabRoot, prefabPath);

            foreach (MeshFilter mf in prefabRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null)
                    continue;
                string meshPath = AssetDatabase.GetAssetPath(mf.sharedMesh).Replace('\\', '/');
                if (!meshPath.EndsWith("/" + tileId + "_Water.asset", System.StringComparison.OrdinalIgnoreCase))
                    continue;

                Assert.IsNotNull(
                    mf.GetComponentInParent<L2WaterVolumeSurface>(true),
                    tileId + ": water MeshFilter on '" + mf.gameObject.name + "' in " + prefabPath
                    + " missing " + nameof(L2WaterVolumeSurface));
                Assert.IsNull(
                    mf.GetComponent<MeshCollider>(),
                    tileId + ": water must not have MeshCollider (" + prefabPath + ")");
            }

            tilesChecked++;
        }

        Assert.Greater(tilesChecked, 0, "expected at least one map with " + MapsRoot + "/*/*_Water.asset");
    }
}