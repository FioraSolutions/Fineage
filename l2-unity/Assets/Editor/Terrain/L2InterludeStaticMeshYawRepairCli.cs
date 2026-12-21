#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Re-apply Interlude static mesh placement from Meta t3d with
/// <see cref="L2MapStaticMeshBuilder.InterludeMeshLocalYawFixDegrees"/> on existing
/// StaticMeshes.prefab instances (no mesh re-instantiation).
/// Unity -batchmode -executeMethod L2InterludeStaticMeshYawRepairCli.RunCli
/// Env: FINEAGE_INTERLUDE_TILES=20_22,22_22,...
/// </summary>
public static class L2InterludeStaticMeshYawRepairCli
{
    const float MeshLocalYawFix = L2MapStaticMeshBuilder.InterludeMeshLocalYawFixDegrees;

    public static void RunCli()
    {
        string raw = Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES") ?? "";
        var tiles = raw.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0).ToList();
        if (tiles.Count == 0)
        {
            Debug.LogError("[YawRepair] set FINEAGE_INTERLUDE_TILES");
            EditorApplication.Exit(1);
            return;
        }

        bool ok = true;
        foreach (string tile in tiles)
        {
            if (!ReapplyPlacementFromT3d(tile))
                ok = false;
        }

        AssetDatabase.SaveAssets();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static bool ReapplyPlacementFromT3d(string tile)
    {
        string path = L2InterludeMapPaths.StaticMeshesPrefabAssetPath(tile);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogError("[YawRepair] missing prefab " + path);
            return false;
        }

        L2StaticMeshActor dump = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(tile);
        ResolveMaps(dump, out var actorsByName, out var actorsByMeshRef);

        string prefabPath = AssetDatabase.GetAssetPath(prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        int touched = 0;
        int missing = 0;
        foreach (Transform placed in root.GetComponentsInChildren<Transform>(true))
        {
            if (placed == root.transform)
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
            {
                missing++;
                continue;
            }

            float drawScale = sm.sawDrawScale ? sm.scaleX : L2StaticMesh.Ue2DefaultDrawScale;
            L2Ue2ActorXform.Pose pose = L2Ue2ActorXform.Evaluate(
                new Vector3(sm.x, sm.y, sm.z),
                sm.eulerAngles,
                sm.prePivot,
                drawScale,
                sm.drawScale3D,
                sm.hasDrawScale3D,
                MeshLocalYawFix,
                meshPrefab.transform.rotation,
                meshPrefab.transform.localScale,
                sm.staticMesh);

            Transform actorParent = placed.parent;
            if (actorParent != null)
            {
                placed.localPosition = actorParent.InverseTransformPoint(pose.position);
                placed.localRotation = Quaternion.Inverse(actorParent.rotation) * pose.rotation;
            }
            else
            {
                placed.position = pose.position;
                placed.rotation = pose.rotation;
            }

            placed.localScale = pose.localScale;
            touched++;
        }

        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("[YawRepair] " + tile + " touched=" + touched + " missing_mesh=" + missing);
        if (touched == 0)
        {
            Debug.LogError("[YawRepair] " + tile + " no actors updated");
            return false;
        }

        return L2InterludeTileSceneCli.BuildScene(tile);
    }

    static void ResolveMaps(
        L2StaticMeshActor dump,
        out Dictionary<string, L2StaticMesh> actorsByName,
        out Dictionary<string, List<L2StaticMesh>> actorsByMeshRef)
    {
        actorsByName = new Dictionary<string, L2StaticMesh>(StringComparer.Ordinal);
        actorsByMeshRef = new Dictionary<string, List<L2StaticMesh>>(StringComparer.Ordinal);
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
}
#endif