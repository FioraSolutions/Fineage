using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2630: Interlude StaticMeshes.prefab must apply +90° mesh-local yaw vs UE actor rotation.
/// </summary>
public sealed class InterludeStaticMeshYaw2630EditModeTests
{
    const float ExpectedMeshLocalYawFix = L2MapStaticMeshBuilder.InterludeMeshLocalYawFixDegrees;
    const float RotationToleranceDeg = 1.5f;

    static readonly string[] YawAuditTiles =
    {
        "17_25",
        "20_22", "21_21", "21_22", "21_23", "22_21", "22_22", "22_23",
        "23_21", "23_22", "23_23", "20_23", "23_20",
    };

    static readonly string[] KeyTilesInManifest =
    {
        "20_22", "22_22", "20_23", "23_20",
    };

    [Test]
    public void Audited_tiles_static_mesh_rotation_matches_interlude_mesh_local_yaw_fix()
    {
        var failures = new List<string>();
        int checkedTiles = 0;

        foreach (string tile in YawAuditTiles)
        {
            string prefabPath = "Assets/Resources/Data/Maps/" + tile + "/StaticMeshes.prefab";
            string prefabAbs = Path.Combine(Application.dataPath, "Resources/Data/Maps", tile, "StaticMeshes.prefab");
            if (!File.Exists(prefabAbs))
            {
                failures.Add(tile + ": missing StaticMeshes.prefab");
                continue;
            }

            if (!File.Exists(L2InterludeMapPaths.T3dAbsolutePath(tile)))
            {
                failures.Add(tile + ": missing Meta t3d");
                continue;
            }

            checkedTiles++;
            failures.AddRange(CheckTileYaw(tile, prefabPath));
        }

        Assert.AreEqual(YawAuditTiles.Length, checkedTiles, "every audited tile must exist with t3d + StaticMeshes");
        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    [Test]
    public void Key_village_tiles_are_in_streaming_manifest_with_terrain_and_static_meshes()
    {
        foreach (string tile in KeyTilesInManifest)
        {
            Assert.IsTrue(TileStreamingManifest.Contains(tile),
                "TileStreamingManifest must list " + tile);

            string prefabPath = "Assets/Resources/Data/Maps/" + tile + "/" + tile + ".prefab";
            string staticPath = "Assets/Resources/Data/Maps/" + tile + "/StaticMeshes.prefab";
            Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "Resources/Data/Maps", tile, tile + ".prefab")),
                "missing terrain prefab for " + tile);
            Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "Resources/Data/Maps", tile, "StaticMeshes.prefab")),
                "missing StaticMeshes.prefab for " + tile);

            Vector3 corner = MapTileTerrainSheetPlacement.RequireUnityCorner(tile);
            Assert.IsTrue(IsFinite(corner), tile + " terrain corner must be finite");

            if (tile == "22_22")
                AssertTerrainOverlapsPoint(tile, corner, GiranTeleportUnity, "Giran teleport");
        }
    }

    static bool IsFinite(Vector3 v)
    {
        return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
            && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }

    // Giran town teleport (~83400, ~148600 UE); Z ignored for horizontal overlap.
    static readonly Vector3 GiranTeleportUnity = new Vector3(2830.476f, 0f, 1588.571f);

    static IEnumerable<string> CheckTileYaw(string tile, string prefabAssetPath)
    {
        L2StaticMeshActor dump = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(tile);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabAssetPath);
        if (prefab == null)
        {
            yield return tile + ": cannot load " + prefabAssetPath;
            yield break;
        }

        var actorsByName = new Dictionary<string, L2StaticMesh>(StringComparer.Ordinal);
        var actorsByMeshRef = new Dictionary<string, List<L2StaticMesh>>(StringComparer.Ordinal);
        foreach (L2StaticMesh sm in dump.staticMeshes)
        {
            if (!string.IsNullOrEmpty(sm.actorName))
                actorsByName[sm.actorName] = sm;
            if (string.IsNullOrEmpty(sm.staticMesh))
                continue;
            if (!actorsByMeshRef.TryGetValue(sm.staticMesh, out List<L2StaticMesh> list))
            {
                list = new List<L2StaticMesh>();
                actorsByMeshRef[sm.staticMesh] = list;
            }

            list.Add(sm);
        }

        int checkedActors = 0;
        foreach (Transform placed in prefab.GetComponentsInChildren<Transform>(true))
        {
            if (placed == prefab.transform)
                continue;
            if (placed.GetComponent<MeshFilter>() == null && placed.GetComponent<MeshRenderer>() == null)
                continue;
            if (!TryResolveStaticMesh(placed, actorsByName, actorsByMeshRef, out L2StaticMesh sm))
                continue;
            if (string.IsNullOrEmpty(sm.staticMesh))
                continue;

            string meshPath = StaticMeshUtils.GetMeshPath(sm.staticMesh);
            GameObject meshPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(meshPath);
            if (meshPrefab == null)
                continue;

            float drawScale = sm.sawDrawScale ? sm.scaleX : L2StaticMesh.Ue2DefaultDrawScale;
            L2Ue2ActorXform.Pose expected = L2Ue2ActorXform.Evaluate(
                new Vector3(sm.x, sm.y, sm.z),
                sm.eulerAngles,
                sm.prePivot,
                drawScale,
                sm.drawScale3D,
                sm.hasDrawScale3D,
                ExpectedMeshLocalYawFix,
                meshPrefab.transform.rotation,
                meshPrefab.transform.localScale,
                sm.staticMesh);

            float angle = Quaternion.Angle(placed.localRotation, expected.rotation);
            if (angle > RotationToleranceDeg)
            {
                yield return tile + " " + sm.actorName + ": prefab rotation off by "
                    + angle.ToString("F2") + "° (expected Interlude mesh-local +" + ExpectedMeshLocalYawFix + "°)";
            }

            checkedActors++;
            if (checkedActors >= 12)
                break;
        }

        if (checkedActors == 0)
            yield return tile + ": no StaticMeshes.prefab children matched t3d actors for yaw check";
    }

    static bool TryResolveStaticMesh(
        Transform placed,
        Dictionary<string, L2StaticMesh> actorsByName,
        Dictionary<string, List<L2StaticMesh>> actorsByMeshRef,
        out L2StaticMesh sm)
    {
        if (actorsByName.TryGetValue(placed.name, out sm))
            return true;

        string meshRef = L2StaticMeshActorRef.GetMeshRef(placed.gameObject);
        if (string.IsNullOrEmpty(meshRef) || !actorsByMeshRef.TryGetValue(meshRef, out List<L2StaticMesh> candidates))
        {
            sm = null;
            return false;
        }

        if (candidates.Count == 1)
        {
            sm = candidates[0];
            return true;
        }

        float best = float.MaxValue;
        L2StaticMesh bestSm = null;
        foreach (L2StaticMesh candidate in candidates)
        {
            Vector3 hint = VectorUtils.ConvertPosToUnity(new Vector3(candidate.x, candidate.y, candidate.z));
            float d = (placed.position - hint).sqrMagnitude;
            if (d < best)
            {
                best = d;
                bestSm = candidate;
            }
        }

        sm = bestSm;
        return sm != null;
    }

    static void AssertTerrainOverlapsPoint(string tile, Vector3 corner, Vector3 unityPoint, string label)
    {
        string infoPath = Path.Combine(Application.dataPath, "Resources/Data/Maps", tile, "Meta", "TerrainInfo0.txt");
        L2DecoTerrainInfo0Reader.TerrainMeta meta = L2DecoTerrainInfo0Reader.Load(tile, infoPath);
        float extent = meta.GeneratedSectorCounter * meta.ScaleX * L2WorldUnits.UuToUnity;

        Assert.GreaterOrEqual(unityPoint.x, corner.x - 0.5f, label + " X below " + tile + " terrain min");
        Assert.LessOrEqual(unityPoint.x, corner.x + extent + 0.5f, label + " X above " + tile + " terrain max");
        Assert.GreaterOrEqual(unityPoint.z, corner.z - 0.5f, label + " Z below " + tile + " terrain min");
        Assert.LessOrEqual(unityPoint.z, corner.z + extent + 0.5f, label + " Z above " + tile + " terrain max");
    }
}