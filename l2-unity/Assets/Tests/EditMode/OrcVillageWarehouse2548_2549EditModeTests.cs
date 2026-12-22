using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2548 / #2549: Orc Village warehouse (tile 18_14) static mesh placement parity with Meta/18_14.t3d
/// and original Interlude 18_14.unr.
/// In 18_14.unr, StaticMeshActor35 (Rion_Orc_Village_S.Orc_Bank at -43289.01, -113644.0, -29.0) has
/// bDeleteMe=True while StaticMeshActor117 (-43282.86, -113589.08, -29.005) is the only live shell.
/// Stacking both produced a duplicated doorway pillar (#2548); keeping only the shifted copy pushed
/// the west outer wall through V_Obj_Orc_S.Orc_Obj_wine (#2549).
/// </summary>
public sealed class OrcVillageWarehouse2548_2549EditModeTests
{
    const string TileId = "18_14";
    const string PrefabPath = "Assets/Resources/Data/Maps/18_14/StaticMeshes.prefab";

    const string OrcBank = "Rion_Orc_Village_S.Orc_Bank";
    const string OrcBs = "Rion_Orc_Village_S.Orc_BS";
    const string WhIn04 = "interior_B_orc_S.Orc_WH_in_04";
    const string WineMesh = "V_Obj_Orc_S.Orc_Obj_wine";

    // Live StaticMeshActor117 in 18_14.unr / Meta/18_14.t3d (Orc Village Warehouse shell).
    static readonly Vector3 LiveWarehouseBankUu = new Vector3(-43282.8633f, -113589.0781f, -29.0050f);
    // Deleted StaticMeshActor35 (bDeleteMe=True in 18_14.unr) shifted 1.053m away from StaticMeshActor117.
    static readonly Vector3 DeletedWarehouseBankUu = new Vector3(-43289.0078f, -113644.0f, -29.0f);
    // Live StaticMeshActor915 in Meta/18_14.t3d (wine barrel outside warehouse west wall).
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

    static Bounds TransformBounds(Transform tr, Bounds localBounds)
    {
        Matrix4x4 m = Matrix4x4.TRS(tr.localPosition, tr.localRotation, tr.localScale);
        Vector3 min = localBounds.min;
        Vector3 max = localBounds.max;
        Bounds b = new Bounds(m.MultiplyPoint3x4(min), Vector3.zero);
        b.Encapsulate(m.MultiplyPoint3x4(new Vector3(min.x, min.y, max.z)));
        b.Encapsulate(m.MultiplyPoint3x4(new Vector3(min.x, max.y, min.z)));
        b.Encapsulate(m.MultiplyPoint3x4(new Vector3(min.x, max.y, max.z)));
        b.Encapsulate(m.MultiplyPoint3x4(new Vector3(max.x, min.y, min.z)));
        b.Encapsulate(m.MultiplyPoint3x4(new Vector3(max.x, min.y, max.z)));
        b.Encapsulate(m.MultiplyPoint3x4(new Vector3(max.x, max.y, min.z)));
        b.Encapsulate(m.MultiplyPoint3x4(max));
        return b;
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
            "Orc Village bank shell must not be duplicated (extra copy caused warehouse doorway pillar duplicate #2548)");
        Assert.AreEqual(1, CountMesh(prefab, OrcBs));
        Assert.AreEqual(2, CountMesh(prefab, WhIn04),
            "Retail places two Orc_WH_in_04 actors inside the warehouse");
        Assert.AreEqual(3, CountMesh(prefab, WineMesh));
    }

    [Test]
    public void Warehouse_bank_shell_matches_live_StaticMeshActor117_not_deleted_StaticMeshActor35()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab, PrefabPath);
        Vector3 expectedLive = VectorUtils.ConvertPosToUnity(LiveWarehouseBankUu);
        Vector3 deletedGhost = VectorUtils.ConvertPosToUnity(DeletedWarehouseBankUu);

        Transform bank = FindNearestMesh(prefab, OrcBank, expectedLive, 5f);
        Assert.IsNotNull(bank, "Rion_Orc_Village_S.Orc_Bank not found near " + expectedLive);
        Assert.That(Vector3.Distance(bank.localPosition, expectedLive), Is.LessThan(0.05f),
            "Orc_Bank must sit at live StaticMeshActor117 position, not shifted by bDeleteMe StaticMeshActor35");
        Assert.That(Vector3.Distance(bank.localPosition, deletedGhost), Is.GreaterThan(1.0f),
            "Orc_Bank must not be stuck at deleted StaticMeshActor35 coordinates (#2549)");
    }

    [Test]
    public void Warehouse_wine_barrel_matches_StaticMeshActor915_and_clears_west_wall()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab, PrefabPath);
        Vector3 expectedWine = VectorUtils.ConvertPosToUnity(WarehouseWineUu);
        Transform wine = FindNearestMesh(prefab, WineMesh, expectedWine, 0.08f);
        Assert.IsNotNull(wine, "warehouse wine at " + expectedWine + " (StaticMeshActor915)");
        Assert.That(Vector3.Distance(wine.localPosition, expectedWine), Is.LessThan(0.05f),
            "local position vs t3d Location");

        Vector3 expectedBank = VectorUtils.ConvertPosToUnity(LiveWarehouseBankUu);
        Transform bank = FindNearestMesh(prefab, OrcBank, expectedBank, 0.1f);
        Assert.IsNotNull(bank, "Orc_Bank shell missing");

        MeshFilter bankMf = bank.GetComponent<MeshFilter>();
        Assert.IsNotNull(bankMf);
        Assert.IsNotNull(bankMf.sharedMesh);

        // SharedMesh.bounds works with isReadable=false. At live StaticMeshActor117 (-2163.60),
        // Orc_Bank bounds min.x is -2171.30 while Orc_Obj_wine center is -2171.97 (outside the west wall).
        // At deleted StaticMeshActor35 (-2164.65), min.x shifted to -2172.35 and swallowed the barrel (#2549).
        Bounds bankBounds = TransformBounds(bank, bankMf.sharedMesh.bounds);
        Assert.That(wine.localPosition.x, Is.LessThan(bankBounds.min.x - 0.5f),
            "Orc_Obj_wine center must sit strictly outside Orc_Bank west wall (#2549), not embedded in it");
    }

    [Test]
    public void Warehouse_doorway_center_is_clear_of_interior_props_and_duplicate_shells()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab, PrefabPath);
        Assert.AreEqual(1, CountMesh(prefab, OrcBank),
            "Only one Orc_Bank shell may exist so no shifted doorway pillar blocks the entrance (#2548)");

        // Clear doorway opening of live StaticMeshActor117 spans X in [-2164.35, -2162.85], Z in [-832.5, -829.0].
        Bounds doorwayOpening = new Bounds(new Vector3(-2163.60f, -3.75f, -830.75f), new Vector3(1.50f, 2.50f, 3.50f));
        foreach (Transform child in prefab.transform)
        {
            string meshRef = L2StaticMeshActorRef.GetMeshRef(child.gameObject);
            if (!string.Equals(meshRef, WhIn04, System.StringComparison.OrdinalIgnoreCase))
                continue;
            MeshFilter mf = child.GetComponent<MeshFilter>();
            Assert.IsNotNull(mf);
            Assert.IsNotNull(mf.sharedMesh);
            Bounds b = TransformBounds(child, mf.sharedMesh.bounds);
            Assert.IsFalse(b.Intersects(doorwayOpening),
                "Orc_WH_in_04 must not intrude into the Warehouse doorway opening (#2548)");
        }
    }
}
