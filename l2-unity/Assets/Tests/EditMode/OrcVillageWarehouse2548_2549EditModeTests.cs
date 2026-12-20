using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2548 / #2549: Orc Village warehouse (tile 18_14) static mesh placement parity with Meta/18_14.t3d.
/// Duplicate baked shells (e.g. extra Orc_Bank) sat on top of the official building mesh and read as
/// a duplicated doorway pillar; they also thickened walls and clipped props such as Orc_Obj_wine.
/// </summary>
public sealed class OrcVillageWarehouse2548_2549EditModeTests
{
    const string TileId = "18_14";
    const string PrefabPath = "Assets/Resources/Data/Maps/18_14/StaticMeshes.prefab";

    const string OrcBank = "Rion_Orc_Village_S.Orc_Bank";
    const string OrcBs = "Rion_Orc_Village_S.Orc_BS";
    const string WhIn04 = "interior_B_orc_S.Orc_WH_in_04";
    const string WineMesh = "V_Obj_Orc_S.Orc_Obj_wine";

    // StaticMeshActor915 in Meta/18_14.t3d (warehouse interior wine barrel).
    static readonly Vector3 WarehouseWineUu = new Vector3(-43446.8594f, -114028.4609f, -212.2915f);

    static int CountMesh(GameObject root, string meshRef)
    {
        int n = 0;
        foreach (Transform child in root.transform)
        {
            if (string.Equals(L2StaticMeshActorRef.GetMeshRef(child.gameObject), meshRef,
                    System.StringComparison.OrdinalIgnoreCase))
                n++;
        }
        return n;
    }

    static Transform FindNearestMesh(GameObject root, string meshRef, Vector3 unityLocal, float maxDistance)
    {
        Transform best = null;
        float bestD = maxDistance;
        foreach (Transform child in root.transform)
        {
            if (!string.Equals(L2StaticMeshActorRef.GetMeshRef(child.gameObject), meshRef,
                    System.StringComparison.OrdinalIgnoreCase))
                continue;
            float d = Vector3.Distance(child.localPosition, unityLocal);
            if (d <= bestD)
            {
                bestD = d;
                best = child;
            }
        }
        return best;
    }

    [Test]
    public void Static_mesh_prefab_matches_t3d_actor_count_and_warehouse_shells()
    {
        string t3dPath = $"Assets/Resources/Data/Maps/{TileId}/Meta/{TileId}.t3d";
        string t3dText = System.IO.File.ReadAllText(t3dPath);
        int t3dActors = 0;
        int i = 0;
        while ((i = t3dText.IndexOf("Begin Actor Class=StaticMeshActor", i, System.StringComparison.Ordinal)) >= 0)
        {
            t3dActors++;
            i++;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab, PrefabPath);
        int prefabMeshes = 0;
        foreach (Transform child in prefab.transform)
        {
            if (child.GetComponent<L2InterludeStaticMeshActorCollision>() != null)
                prefabMeshes++;
        }

        Assert.AreEqual(t3dActors, prefabMeshes,
            "Each StaticMeshActor in t3d must have exactly one child under StaticMeshes.prefab");

        Assert.AreEqual(1, CountMesh(prefab, OrcBank),
            "Orc Village bank shell must not be duplicated (extra copy caused warehouse doorway z-fighting #2548)");
        Assert.AreEqual(1, CountMesh(prefab, OrcBs));
        Assert.AreEqual(2, CountMesh(prefab, WhIn04),
            "Retail places two Orc_WH_in_04 actors at the warehouse doorway (mirrored lintel pieces)");
        Assert.AreEqual(3, CountMesh(prefab, WineMesh));
    }

    [Test]
    public void Warehouse_wine_barrel_matches_StaticMeshActor915_placement()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab, PrefabPath);
        Vector3 expected = VectorUtils.ConvertPosToUnity(WarehouseWineUu);
        Transform wine = FindNearestMesh(prefab, WineMesh, expected, 0.08f);
        Assert.IsNotNull(wine, "warehouse wine at " + expected + " (StaticMeshActor915)");
        Assert.That(Vector3.Distance(wine.localPosition, expected), Is.LessThan(0.05f),
            "local position vs t3d Location");
    }
}