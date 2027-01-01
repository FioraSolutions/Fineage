using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3281 — read-only audit: Grand Master Bitz (npc 30026) retail spawn on Talking Island tile
/// <c>17_25</c> vs official static mesh / brush geometry. Backend spawn (-83326, 242964, -3720) matches
/// aCis Interlude C6 (#1721); this fixture locks client-side overlap findings from <c>Meta/17_25.t3d</c>.
/// </summary>
public sealed class Bitz3281TalkingIslandGeometryEditModeTests
{
    const string Tile = "17_25";
    const string ColumnActor = "StaticMeshActor147";
    const string ColumnMeshRef = "interior_B_S.interior_B_111";

    // Retail / aCis spawn for npc 30026 (Bitz), tile 17_25.
    const float BitzSpawnX = -83326f;
    const float BitzSpawnY = 242964f;
    const float BitzSpawnZ = -3720f;

    // Official <c>interior_B_111</c> local vertex AABB from Meta/StaticMeshVertices.json (17_25 dump).
    static readonly Vector3 ColumnMeshLocalMin = new Vector3(-25.89f, -53.04f, -72.61f);
    static readonly Vector3 ColumnMeshLocalMax = new Vector3(49.82f, 45.62f, 81.94f);

    [Test]
    public void T3d_StaticMeshActor147_is_interior_B_111_at_retail_pivot()
    {
        L2StaticMeshActor dump = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(Tile);
        L2StaticMesh actor = FindActor(dump, ColumnActor);
        Assert.IsNotNull(actor, ColumnActor + " missing from " + Tile + " t3d");
        Assert.AreEqual(ColumnMeshRef, actor.staticMesh);

        Assert.AreEqual(-83317.48f, actor.x, 0.05f, "official UE X");
        Assert.AreEqual(243030.22f, actor.y, 0.05f, "official UE Y");
        Assert.AreEqual(-3678.20f, actor.z, 0.05f, "official UE Z");
    }

    [Test]
    public void Retail_Bitz_spawn_lies_inside_interior_B_111_world_Z_extent()
    {
        L2StaticMesh actor = FindActor(L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(Tile), ColumnActor);
        Assert.IsNotNull(actor);

        float worldMinZ = actor.z + ColumnMeshLocalMin.z;
        float worldMaxZ = actor.z + ColumnMeshLocalMax.z;
        Assert.LessOrEqual(worldMinZ, BitzSpawnZ);
        Assert.GreaterOrEqual(worldMaxZ, BitzSpawnZ,
            "retail spawn Z sits inside the official column mesh height (tight retail layout, not a bake offset)");

        float horiz = HorizontalDistanceUu(actor.x, actor.y, BitzSpawnX, BitzSpawnY);
        Assert.Less(horiz, 100f, "spawn is within one column width of the pillar pivot in XY");
    }

    [Test]
    public void Baked_StaticMeshes_prefab_exposes_the_same_column_actor()
    {
        string prefabPath = L2InterludeMapPaths.StaticMeshesPrefabAssetPath(Tile);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, "missing " + prefabPath);

        Transform column = prefab.transform.Find(ColumnActor);
        if (column == null)
            column = FindDeepChild(prefab.transform, ColumnActor);
        Assert.IsNotNull(column, ColumnActor + " missing from baked StaticMeshes.prefab");

        Assert.AreEqual(ColumnMeshRef, L2StaticMeshActorRef.GetMeshRef(column.gameObject));
    }

    [Test]
    public void Nearest_static_mesh_to_Bitz_spawn_is_the_interior_column_not_distant_geometry()
    {
        L2StaticMeshActor dump = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(Tile);
        L2StaticMesh closest = null;
        float best = float.MaxValue;
        for (int i = 0; i < dump.staticMeshes.Count; i++)
        {
            L2StaticMesh candidate = dump.staticMeshes[i];
            if (string.IsNullOrEmpty(candidate.staticMesh) || candidate.staticMesh == "None")
                continue;
            float d = HorizontalDistanceUu(candidate.x, candidate.y, BitzSpawnX, BitzSpawnY);
            if (d < best)
            {
                best = d;
                closest = candidate;
            }
        }

        Assert.IsNotNull(closest);
        Assert.AreEqual(ColumnActor, closest.actorName, "nearest SMA pivot to retail Bitz spawn");
        Assert.AreEqual(ColumnMeshRef, closest.staticMesh);
        Assert.Less(best, 80f);
    }

    static L2StaticMesh FindActor(L2StaticMeshActor dump, string actorName)
    {
        for (int i = 0; i < dump.staticMeshes.Count; i++)
        {
            if (dump.staticMeshes[i].actorName == actorName)
                return dump.staticMeshes[i];
        }

        return null;
    }

    static float HorizontalDistanceUu(float ax, float ay, float bx, float by)
    {
        float dx = ax - bx;
        float dy = ay - by;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    static Transform FindDeepChild(Transform root, string name)
    {
        if (root.name == name)
            return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform hit = FindDeepChild(root.GetChild(i), name);
            if (hit != null)
                return hit;
        }

        return null;
    }
}