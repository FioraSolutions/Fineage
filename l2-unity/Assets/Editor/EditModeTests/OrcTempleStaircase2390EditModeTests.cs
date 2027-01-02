using System;
using System.Collections.Generic;
using System.IO;
using Fineage.TerrainBsp;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2390 Orc Pagrio temple exit staircase (tile <c>18_14</c>, west wall seam by
/// compiled <c>Brush13</c> ramp + <c>Brush14</c> / <c>Brush8</c> walls): bright
/// directional-light leak along the left wall / step junction.
///
/// Root cause on <c>dev</c> before #1855 PR 2: single-sided BSP brush windings left
/// backfaces culled on retail walls and on <c>PF_TwoSided</c> / props-TwoSided
/// floor03 ramp polygons, so sun could shine through coplanar retail seams (~1 UU)
/// between compiled Model30 brushes.
///
/// Fix mechanism (already on <c>dev</c>): shared <see cref="L2BrushBspWindingPolicy"/>
/// + <see cref="L2BrushBspFaceEmitter"/> second fans (#2447, #1855), then full-tile
/// rebake including <c>18_14</c> in commit <c>128eb5df9f</c> (#3410). Compiled
/// Model30 dump landed in #2337 (#21f5c6de35).
/// </summary>
public sealed class OrcTempleStaircase2390EditModeTests
{
    const string TileId = "18_14";
    const string TileAssetFolder = "Assets/Resources/Data/Maps/18_14";
    const string BrushesPrefabPath = TileAssetFolder + "/Brushes.prefab";

    static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
    static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    static string DataRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "Resources", "Data"));

    static string PlacementT3dPath()
    {
        L2MetaDump placementDump = L2MetaDumpResolver.Resolve(RepoRoot, TileId);
        return L2MetaDumpResolver.RequireT3dPath(placementDump);
    }

    static List<L2BspBrush> LoadBrushes()
    {
        string t3d = PlacementT3dPath();
        Assert.IsTrue(File.Exists(t3d), "missing " + t3d);
        return L2T3DBrushParser.ParseFile(t3d);
    }

    static Mesh LoadBakedMesh()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrushesPrefabPath);
        Assert.IsNotNull(prefab, "missing " + BrushesPrefabPath);
        var mf = prefab.GetComponentInChildren<MeshFilter>(true);
        Assert.IsNotNull(mf, "Brushes.prefab has no MeshFilter");
        Assert.IsNotNull(mf.sharedMesh, "Brushes.prefab has no mesh");
        return mf.sharedMesh;
    }

    [Test]
    public void Face_audit_reports_no_culled_two_sided_materials_on_18_14()
    {
        List<L2TileFaceAudit.Record> audit = L2TileFaceAudit.AuditTile(DataRoot, TileId);
        List<L2TileFaceAudit.Record> culled = audit.FindAll(r => r.kind == "culled-two-sided");
        Assert.AreEqual(0, culled.Count,
            TileId + " still has culled TwoSided materials: "
            + string.Join(", ", culled.ConvertAll(r => r.subject)));
    }

    [Test]
    public void Committed_18_14_brush_bake_matches_winding_emitter_stamp()
    {
        var brushes = LoadBrushes();
        string stale = L2BspBrushBakeStamp.StaleReason(TileAssetFolder, brushes, ProjectRoot);
        Assert.IsNull(stale,
            TileId + " Brushes_Mesh bake must match stamp after #3410 (#1855 PR 2): " + stale);
        Assert.AreEqual(1, L2BspBrushBakeStamp.WindingEmitterVersion,
            "update regression copy when winding emitter version bumps");
    }

    [Test]
    public void West_stair_seam_exterior_to_interior_rays_hit_baked_bsp_wall()
    {
        Mesh mesh = LoadBakedMesh();
        // Outside west of Brush13/14 wall plane (UE X below -46500), into hall along the stair Y band.
        // Samples span the floor03 ramp Z (-51..133 UU) and the left seam Y band.
        float[] sampleY = { -112980f, -112960f, -112940f, -112920f };
        float[] sampleZ = { -20f, 30f, 80f, 120f };
        int hits = 0;
        for (int yi = 0; yi < sampleY.Length; yi++)
        {
            for (int zi = 0; zi < sampleZ.Length; zi++)
            {
                Vector3 outsideUe = new Vector3(-46720f, sampleY[yi], sampleZ[zi]);
                Vector3 insideUe = new Vector3(-45980f, sampleY[yi], sampleZ[zi]);
                string hit = FindFirstBakedMeshSegmentHit(mesh, UeToUnity(outsideUe), UeToUnity(insideUe));
                if (hit != null)
                    hits++;
            }
        }

        Assert.Greater(hits, sampleY.Length + sampleZ.Length,
            "baked Brushes_Mesh must block exterior sun rays across the #2390 west stair seam "
            + "(only " + hits + " of " + (sampleY.Length * sampleZ.Length) + " samples hit)");
    }

    [Test]
    public void Exit_stair_static_meshes_and_bsp_ramp_present_in_meta_dump()
    {
        var brushes = LoadBrushes();
        Assert.IsNotNull(FindBrush(brushes, "Brush13"), "compiled exit stair BSP ramp");
        Assert.IsNotNull(FindBrush(brushes, "Brush14"), "compiled exit hall shell");

        L2StaticMeshActor dump = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(TileId);
        Assert.IsTrue(ContainsMesh(dump, "interior_B_orc_S.Orc_KH_Religious_in_04"),
            "religious stair shell beside Brush13");
        Assert.IsTrue(ContainsMesh(dump, "interior_B_orc_S.Orc_KH_Religious_in_06"),
            "religious stair shell beside Brush13");
        Assert.IsTrue(ContainsMesh(dump, "Rion_Pagrio_Temple_s.pagrio_deco02"),
            "Pagrio temple stair static mesh");
    }

    [Test]
    public void Mirrored_pagrio_deco02_DrawScale3D_maps_to_non_degenerate_unity_scale()
    {
        L2StaticMeshActor dump = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(TileId);
        L2StaticMesh mirror = null;
        for (int i = 0; i < dump.staticMeshes.Count; i++)
        {
            L2StaticMesh sm = dump.staticMeshes[i];
            if (!sm.hasDrawScale3D || !string.Equals(sm.staticMesh, "Rion_Pagrio_Temple_s.pagrio_deco02",
                    StringComparison.Ordinal))
                continue;
            if (Mathf.Abs(sm.drawScale3D.y + 1f) < 0.0001f)
            {
                mirror = sm;
                break;
            }
        }

        Assert.IsNotNull(mirror, TileId + " must carry Y-mirrored pagrio_deco02 (retail paired flights)");
        L2Ue2ActorXform.Pose pose = L2Ue2ActorXform.Evaluate(
            new Vector3(mirror.x, mirror.y, mirror.z),
            mirror.eulerAngles,
            mirror.prePivot,
            mirror.sawDrawScale ? mirror.scaleX : L2StaticMesh.Ue2DefaultDrawScale,
            mirror.drawScale3D,
            mirror.hasDrawScale3D,
            L2MapStaticMeshBuilder.InterludeMeshLocalYawFixDegrees,
            Quaternion.identity,
            Vector3.one,
            mirror.actorName);
        Assert.Greater(Mathf.Abs(pose.localScale.x), 0.001f);
        Assert.Greater(Mathf.Abs(pose.localScale.y), 0.001f);
        Assert.Greater(Mathf.Abs(pose.localScale.z), 0.001f);
    }

    static bool ContainsMesh(L2StaticMeshActor dump, string meshRef)
    {
        for (int i = 0; i < dump.staticMeshes.Count; i++)
        {
            if (string.Equals(dump.staticMeshes[i].staticMesh, meshRef, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    static L2BspBrush FindBrush(List<L2BspBrush> brushes, string name)
    {
        for (int i = 0; i < brushes.Count; i++)
        {
            if (string.Equals(brushes[i].name, name, StringComparison.Ordinal))
                return brushes[i];
        }
        return null;
    }

    static Vector3 UeToUnity(Vector3 ue)
    {
        float uu = L2WorldUnits.UuToUnity;
        return new Vector3(ue.y * uu, ue.z * uu, ue.x * uu);
    }

    static string FindFirstBakedMeshSegmentHit(Mesh mesh, Vector3 startUnity, Vector3 endUnity)
    {
        Vector3 dir = endUnity - startUnity;
        float segLen = dir.magnitude;
        if (segLen <= 1e-4f)
            return null;
        Vector3 rayDir = dir / segLen;
        Vector3[] verts = mesh.vertices;
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            int[] tris = mesh.GetTriangles(sub);
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                if (SegmentIntersectsTriangle(rayDir, segLen, startUnity,
                        verts[tris[i]], verts[tris[i + 1]], verts[tris[i + 2]], out _))
                    return "submesh " + sub;
            }
        }
        return null;
    }

    static bool SegmentIntersectsTriangle(
        Vector3 dir, float maxDist, Vector3 origin,
        Vector3 v0, Vector3 v1, Vector3 v2, out float t)
    {
        t = 0f;
        const float eps = 1e-6f;
        Vector3 e1 = v1 - v0;
        Vector3 e2 = v2 - v0;
        Vector3 p = Vector3.Cross(dir, e2);
        float det = Vector3.Dot(e1, p);
        if (Mathf.Abs(det) < eps)
            return false;
        float invDet = 1f / det;
        Vector3 tv = origin - v0;
        float u = Vector3.Dot(tv, p) * invDet;
        if (u < 0f || u > 1f)
            return false;
        Vector3 q = Vector3.Cross(tv, e1);
        float v = Vector3.Dot(dir, q) * invDet;
        if (v < 0f || u + v > 1f)
            return false;
        float tt = Vector3.Dot(e2, q) * invDet;
        if (tt < eps || tt > maxDist)
            return false;
        t = tt;
        return true;
    }
}