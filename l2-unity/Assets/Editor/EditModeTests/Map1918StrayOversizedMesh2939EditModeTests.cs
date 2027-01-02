using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2939: no single StaticMesh instance on 19_18 may span an absurd world size (stray giant field mesh).
/// SSQ catacomb entrance mesh is underground and must stay within retail-scale local bounds.
/// </summary>
public sealed class Map1918StrayOversizedMesh2939EditModeTests
{
    const string TileId = "19_18";
    const string PrefabPath = "Assets/Resources/Data/Maps/19_18/StaticMeshes.prefab";
    const string SsqEntMesh = "SSQ_dungeon_S.SSQ_Entrance.SSQ_ent";
    const string SsqEntFbx = "Assets/Resources/Data/StaticMeshes/SSQ_dungeon_S/SSQ_ent.fbx";

    /// <summary>Max axis-aligned world span for any static mesh child on this tile (meters).</summary>
    const float MaxWorldSpanMeters = 95f;

    /// <summary>SSQ_ent local mesh extent after 0.019 import (meters); retail shell is dungeon-scale, not field-scale.</summary>
    const float MaxSsqEntLocalExtentMeters = 42f;

    [Test]
    public void No_static_mesh_actor_on_19_18_exceeds_retail_world_span_cap()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab, PrefabPath);

        var outliers = new List<string>();
        float worst = 0f;
        foreach (Transform child in prefab.transform)
        {
            if (child.GetComponent<L2InterludeStaticMeshActorCollision>() == null)
                continue;

            MeshFilter mf = child.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
                continue;

            Bounds world = TransformBounds(child, mf.sharedMesh.bounds);
            float span = Mathf.Max(world.size.x, Mathf.Max(world.size.y, world.size.z));
            if (span > worst)
                worst = span;
            if (span > MaxWorldSpanMeters)
            {
                outliers.Add(
                    $"{L2StaticMeshActorRef.GetMeshRef(child.gameObject)} @ local {child.localPosition} span={span:F1}m");
            }
        }

        if (outliers.Count > 0)
        {
            Assert.Fail(
                $"Tile {TileId} has {outliers.Count} oversized static mesh span(s) > {MaxWorldSpanMeters}m; worst={worst:F1}m:\n"
                + string.Join("\n", outliers));
        }
    }

    [Test]
    public void SSQ_ent_mesh_import_bounds_and_prefab_pose_stay_underground()
    {
        GameObject meshGo = AssetDatabase.LoadAssetAtPath<GameObject>(SsqEntFbx);
        Assert.IsNotNull(meshGo, SsqEntFbx);
        Mesh mesh = meshGo.GetComponentInChildren<MeshFilter>()?.sharedMesh;
        Assert.IsNotNull(mesh, SsqEntFbx + " mesh");
        Vector3 ext = mesh.bounds.extents;
        float maxLocal = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
        Assert.LessOrEqual(
            maxLocal,
            MaxSsqEntLocalExtentMeters,
            $"SSQ_ent import bounds too large — likely stray geometry or wrong scale ({maxLocal:F2}m > {MaxSsqEntLocalExtentMeters}m)");

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab, PrefabPath);
        Transform ssq = null;
        foreach (Transform child in prefab.transform)
        {
            if (string.Equals(L2StaticMeshActorRef.GetMeshRef(child.gameObject), SsqEntMesh,
                    System.StringComparison.OrdinalIgnoreCase))
            {
                ssq = child;
                break;
            }
        }

        Assert.IsNotNull(ssq, "SSQ_ent actor missing from StaticMeshes.prefab");
        Assert.Less(
            ssq.localPosition.z,
            -350f,
            "SSQ_ent must remain below field surface (retail Z=-2654 UU underground gate)");

        Bounds world = TransformBounds(ssq, mesh.bounds);
        Assert.Less(
            world.max.y,
            5f,
            "SSQ_ent world bounds must not protrude into the open field (max.y=" + world.max.y + ")");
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
}