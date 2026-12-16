using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Interlude-baked tiles' StaticMeshes.prefab had ZERO MeshColliders (legacy tiles 16_24/16_25 have one per
/// MeshFilter on layer StaticMesh). The terrain has holes under HEV structures (Mother Tree basin), so the player
/// fell through rims/walkways. Adds a non-convex MeshCollider to every StaticMesh MeshFilter (except water/fx
/// surfaces) and puts it on the StaticMesh layer used by GroundSnapHelper. Idempotent.
/// </summary>
public static class L2InterludeStaticMeshColliders
{
    const string SolidColliderCacheRoot = "Assets/Resources/Data/Meta/StaticMeshSolidColliders";

    static Mesh PersistSolidColliderMesh(Mesh renderMesh, Mesh resolvedColliderMesh)
    {
        if (ReferenceEquals(renderMesh, resolvedColliderMesh))
            return resolvedColliderMesh;
        string renderPath = AssetDatabase.GetAssetPath(renderMesh);
        string renderGuid = string.IsNullOrEmpty(renderPath) ? null : AssetDatabase.AssetPathToGUID(renderPath);
        if (string.IsNullOrEmpty(renderGuid))
        {
            throw new System.InvalidOperationException("[Colliders] cannot cache solid collider for unnamed mesh "
                + renderMesh.name);
        }
        Directory.CreateDirectory(SolidColliderCacheRoot);
        string assetPath = SolidColliderCacheRoot + "/" + renderGuid + "_solid.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing != null)
            return existing;
        Mesh assetMesh = Object.Instantiate(resolvedColliderMesh);
        assetMesh.name = renderMesh.name + "_SolidCollider";
        AssetDatabase.CreateAsset(assetMesh, assetPath);
        return assetMesh;
    }
    /// <summary>Unity -batchmode -quit -executeMethod L2InterludeStaticMeshColliders.RunCli</summary>
    public static void RunCli()
    {
        string tilesEnv = System.Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES");
        System.Collections.Generic.IEnumerable<string> tiles = null;
        if (!string.IsNullOrWhiteSpace(tilesEnv))
        {
            tiles = tilesEnv.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0);
        }
        AssetDatabase.StartAssetEditing();
        try { Debug.Log("[Colliders] " + Run(tiles)); }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }
    static string TileIdFromPrefabPath(string prefabPath)
    {
        string norm = prefabPath.Replace('\\', '/');
        const string prefix = "Assets/Resources/Data/Maps/";
        if (!norm.StartsWith(prefix))
            return null;
        int end = norm.IndexOf('/', prefix.Length);
        return end > prefix.Length ? norm.Substring(prefix.Length, end - prefix.Length) : null;
    }

    static void EnsureRendererMaterials(MeshFilter mf, string prefabPath)
    {
        var mr = mf.GetComponent<MeshRenderer>();
        if (mr == null)
            return;
        Material[] mats = mr.sharedMaterials;
        if (mats == null)
            return;
        bool needsSlots = mf.sharedMesh != null && mats.Length < mf.sharedMesh.subMeshCount;
        for (int i = 0; i < mats.Length && !needsSlots; i++)
        {
            if (mats[i] == null)
                needsSlots = true;
        }
        if (!needsSlots)
            return;
        string meshRef = L2StaticMeshActorRef.GetMeshRef(mf.gameObject);
        string meshPath = StaticMeshUtils.GetMeshPath(meshRef);
        try
        {
            L2StaticMeshActorMaterialSlots.AssignMissingSlots(mf.gameObject, meshPath, meshRef);
        }
        catch (System.Exception ex)
        {
            throw new System.InvalidOperationException("[Colliders] " + mf.gameObject.name + " in " + prefabPath
                + " mesh " + meshRef + " (" + meshPath + "): " + ex.Message, ex);
        }
    }

    /// <summary>
    /// Render-only LOD stand-ins never get collision. The original client draws a low-detail mesh only
    /// at distance; its silhouette hangs outside/inside the full-detail shell (temple archways, tower
    /// bases) and, as a solid MeshCollider, seals openings the player walks through. Names come from the
    /// Interlude static-mesh packages: "..._LOD1", "entrance1_LOD1", "SI_Fighter_Hall_LOD".
    /// </summary>
    static bool IsWaterVolumeHelper(GameObject go)
    {
        if (go.name == "L2WaterVolumes")
            return true;
        Transform walk = go.transform;
        while (walk != null)
        {
            if (walk.name == "L2WaterVolumes")
                return true;
            walk = walk.parent;
        }
        return false;
    }

    public static bool IsRenderOnlyLod(string n)
    {
        n = n.ToLowerInvariant();
        return System.Text.RegularExpressions.Regex.IsMatch(n, @"(^|[^a-z0-9])lod[0-9]*($|[^a-z0-9])");
    }

    [MenuItem("Shnok/0.3. [Interlude] Add StaticMesh colliders (all tiles)")]
    public static void Menu() { Debug.Log("[Colliders] " + Run(null)); }

    /// <param name="tiles">null = all Maps/*/StaticMeshes.prefab</param>
    public static string Run(IEnumerable<string> tiles)
    {
        var paths = new List<string>();
        if (tiles == null)
        {
            foreach (var d in Directory.GetDirectories("Assets/Resources/Data/Maps"))
                paths.Add(Path.Combine(d, "StaticMeshes.prefab").Replace('\\', '/'));
        }
        else foreach (var t in tiles) paths.Add("Assets/Resources/Data/Maps/" + t.Trim() + "/StaticMeshes.prefab");

        int added = 0, removedLod = 0, meshSwapped = 0, prefabs = 0, flagsAttached = 0;
        float prevYawFix = L2MapStaticMeshBuilder.MeshLocalYawFix;
        L2MapStaticMeshBuilder.MeshLocalYawFix = 90f;
        try
        {
        foreach (var p in paths)
        {
            if (!File.Exists(p)) continue;
            var root = PrefabUtility.LoadPrefabContents(p);
            int before = added;
            int removedBefore = removedLod;
            int swappedBefore = meshSwapped;
            int flagsBefore = flagsAttached;
            try
            {
                string tileId = TileIdFromPrefabPath(p);
                if (!string.IsNullOrEmpty(tileId))
                    flagsAttached += L2InterludeStaticMeshActorCollisionSync.SyncPrefab(root, tileId);

                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    if (IsWaterVolumeHelper(mf.gameObject))
                        continue;
                    string placementMeshRef = L2StaticMeshActorRef.GetMeshRef(mf.gameObject);
                    if (placementMeshRef.IndexOf('.') < 0)
                    {
                        throw new System.InvalidOperationException("[Colliders] " + mf.gameObject.name + " in " + p
                            + " has unqualified meshRef '" + placementMeshRef + "'");
                    }
                    if (IsRenderOnlyLod(placementMeshRef))
                    {
                        var lodExisting = mf.GetComponent<MeshCollider>();
                        if (lodExisting != null) { Object.DestroyImmediate(lodExisting, true); removedLod++; }
                        continue;
                    }
                    var actorFlags = mf.GetComponent<L2InterludeStaticMeshActorCollision>();
                    if (actorFlags == null)
                        continue;
                    if (!actorFlags.WantsMeshCollider)
                    {
                        var noCol = mf.GetComponent<MeshCollider>();
                        if (noCol != null) { Object.DestroyImmediate(noCol, true); removedLod++; }
                        continue;
                    }
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null)
                    {
                        throw new System.InvalidOperationException("[Colliders] " + mf.gameObject.name
                            + " in " + p + " has MeshFilter but no MeshRenderer");
                    }
                    EnsureRendererMaterials(mf, p);
                    L2StaticMeshColliderBake.L2StaticMeshColliderMeshResult colliderResult;
                    try
                    {
                        colliderResult = L2StaticMeshColliderBake.ResolveColliderMesh(
                            mf.sharedMesh, mr.sharedMaterials, placementMeshRef);
                    }
                    catch (System.Exception ex)
                    {
                        throw new System.InvalidOperationException("[Colliders] " + mf.gameObject.name + " in " + p + ": " + ex.Message, ex);
                    }
                    if (colliderResult.Kind == L2StaticMeshColliderBake.ColliderMeshKind.FoliageOnly)
                    {
                        var foliageOnly = mf.GetComponent<MeshCollider>();
                        if (foliageOnly != null) { Object.DestroyImmediate(foliageOnly, true); removedLod++; }
                        continue;
                    }
                    Mesh colliderMesh = PersistSolidColliderMesh(mf.sharedMesh, colliderResult.Mesh);
                    string layerName = actorFlags.bBlockZeroExtentTraces ? "StaticMesh" : "Ignore Raycast";
                    int wantLayer = LayerMask.NameToLayer(layerName);
                    if (wantLayer < 0)
                    {
                        throw new System.InvalidOperationException("[Colliders] " + mf.gameObject.name + " in " + p
                            + ": Unity layer '" + layerName + "' is missing (Project Settings > Tags and Layers)");
                    }
                    mf.gameObject.layer = wantLayer;
                    var mc = mf.GetComponent<MeshCollider>();
                    if (mc == null) { mc = mf.gameObject.AddComponent<MeshCollider>(); added++; }
                    if (mc.sharedMesh != colliderMesh)
                    {
                        mc.sharedMesh = colliderMesh;
                        meshSwapped++;
                    }
                }
                if (added != before || removedLod != removedBefore || meshSwapped != swappedBefore
                    || flagsAttached != flagsBefore)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, p);
                    prefabs++;
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        }
        finally { L2MapStaticMeshBuilder.MeshLocalYawFix = prevYawFix; }
        return "StaticMesh colliders added: " + added + " in " + prefabs + " prefab(s); collider meshes swapped: "
            + meshSwapped + "; render-only LOD colliders removed: " + removedLod
            + "; collision flags synced: " + flagsAttached;
    }
}
