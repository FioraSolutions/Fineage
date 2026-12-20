using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Syncs t3d StaticMeshActor collision flags and bakes MeshColliders on Interlude
/// <c>StaticMeshes.prefab</c> placements (one pass per prefab).
/// </summary>
public static class L2InterludeStaticMeshColliders
{
    const string SolidColliderCacheRoot = "Assets/Resources/Data/Meta/StaticMeshSolidColliders";

    /// <summary>Unity -batchmode -quit -executeMethod L2InterludeStaticMeshColliders.RunCli</summary>
    public static void RunCli()
    {
        string tilesEnv = System.Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES");
        IEnumerable<string> tiles = null;
        if (!string.IsNullOrWhiteSpace(tilesEnv))
            tiles = tilesEnv.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0);
        // Do not wrap Run(tiles) in StartAssetEditing(): CreateAsset(*_solid.asset) followed by
        // PrefabUtility.SaveAsPrefabAsset inside StartAssetEditing() serializes dangling {fileID: 0}.
        Debug.Log("[Colliders] " + Run(tiles));
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }

    /// <summary>
    /// Repairs MeshColliders in tile StaticMeshes.prefab files whose sharedMesh was serialized as null
    /// (e.g. from CreateAsset + SaveAsPrefabAsset inside StartAssetEditing).
    /// Unity -batchmode -quit -executeMethod L2InterludeStaticMeshColliders.RepairNullSolidCollidersCli
    /// </summary>
    public static void RepairNullSolidCollidersCli()
    {
        Debug.Log("[Colliders] " + RepairNullSolidColliders());
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }

    public static string RepairNullSolidColliders()
    {
        int fixedCount = 0;
        int removedFoliage = 0;
        int prefabsSaved = 0;
        foreach (string d in Directory.GetDirectories(L2InterludeMapPaths.MapsAssetRoot))
        {
            string prefabPath = L2InterludeMapPaths.StaticMeshesPrefabAssetPath(Path.GetFileName(d));
            if (!File.Exists(prefabPath))
                continue;
            GameObject peek = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (peek == null)
                throw new System.InvalidOperationException("[Colliders] cannot load " + prefabPath);
            bool hasNull = false;
            foreach (MeshCollider mc in peek.GetComponentsInChildren<MeshCollider>(true))
            {
                MeshFilter mf = mc.GetComponent<MeshFilter>();
                if (mc.sharedMesh == null && mf != null && mf.sharedMesh != null)
                {
                    hasNull = true;
                    break;
                }
            }
            if (!hasNull)
                continue;

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            int fixedInPrefab = 0;
            try
            {
                foreach (MeshCollider mc in root.GetComponentsInChildren<MeshCollider>(true))
                {
                    if (mc.sharedMesh != null)
                        continue;
                    MeshFilter mf = mc.GetComponent<MeshFilter>();
                    MeshRenderer mr = mc.GetComponent<MeshRenderer>();
                    if (mf == null || mf.sharedMesh == null)
                        continue;
                    if (mr == null)
                    {
                        Debug.LogError("[Colliders] " + mc.gameObject.name + " in " + prefabPath + " has null MeshCollider.sharedMesh and no MeshRenderer");
                        throw new System.InvalidOperationException("[Colliders] missing MeshRenderer on " + mc.gameObject.name + " in " + prefabPath);
                    }
                    var result = L2StaticMeshColliderBake.ResolveColliderMesh(mf.sharedMesh, mr.sharedMaterials, mc.gameObject.name);
                    if (result.Kind == L2StaticMeshColliderBake.ColliderMeshKind.FoliageOnly)
                    {
                        Object.DestroyImmediate(mc, true);
                        removedFoliage++;
                        fixedInPrefab++;
                        continue;
                    }
                    Mesh colliderMesh = PersistSolidColliderMesh(mf.sharedMesh, result.Mesh);
                    if (!ReferenceEquals(result.Mesh, mf.sharedMesh))
                        Object.DestroyImmediate(result.Mesh);
                    if (colliderMesh == null)
                    {
                        Debug.LogError("[Colliders] resolved null collider mesh for " + mc.gameObject.name + " in " + prefabPath);
                        throw new System.InvalidOperationException("[Colliders] resolved null collider mesh for " + mc.gameObject.name);
                    }
                    mc.sharedMesh = colliderMesh;
                    fixedCount++;
                    fixedInPrefab++;
                }
                if (fixedInPrefab > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    prefabsSaved++;
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        return "null MeshCollider.sharedMesh repaired=" + fixedCount + " foliageRemoved=" + removedFoliage + " prefabs=" + prefabsSaved;
    }

    /// <summary>
    /// Re-bakes every cached solid-subset collider (<c>StaticMeshSolidColliders/*_solid.asset</c>) in place
    /// from the MeshCollider users in all tile StaticMeshes.prefab files (asset GUIDs are kept).
    /// Unity -batchmode -quit -executeMethod L2InterludeStaticMeshColliders.RebakeSolidCollidersCli
    /// </summary>
    public static void RebakeSolidCollidersCli()
    {
        AssetDatabase.StartAssetEditing();
        try { Debug.Log("[Colliders] " + RebakeSolidColliders()); }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }

    public static string RebakeSolidColliders()
    {
        var done = new HashSet<string>();
        int users = 0;
        foreach (string d in Directory.GetDirectories(L2InterludeMapPaths.MapsAssetRoot))
        {
            string prefabPath = L2InterludeMapPaths.StaticMeshesPrefabAssetPath(Path.GetFileName(d));
            if (!File.Exists(prefabPath))
                continue;
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (root == null)
                throw new System.InvalidOperationException("[Colliders] cannot load " + prefabPath);
            foreach (MeshCollider mc in root.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mc.sharedMesh == null)
                {
                    MeshFilter nullMf = mc.GetComponent<MeshFilter>();
                    if (nullMf != null && nullMf.sharedMesh != null)
                        Debug.LogError("[Colliders] " + mc.gameObject.name + " in " + prefabPath + " has null MeshCollider.sharedMesh (run L2InterludeStaticMeshColliders.RunCli)");
                    continue;
                }
                string colliderPath = AssetDatabase.GetAssetPath(mc.sharedMesh);
                if (!colliderPath.StartsWith(SolidColliderCacheRoot + "/", System.StringComparison.Ordinal))
                    continue;
                users++;
                if (done.Contains(colliderPath))
                    continue;
                MeshFilter mf = mc.GetComponent<MeshFilter>();
                MeshRenderer mr = mc.GetComponent<MeshRenderer>();
                if (mf == null || mf.sharedMesh == null || mr == null)
                {
                    throw new System.InvalidOperationException("[Colliders] " + mc.gameObject.name + " in " + prefabPath
                        + " uses " + colliderPath + " but has no MeshFilter/MeshRenderer");
                }
                var result = L2StaticMeshColliderBake.ResolveColliderMesh(mf.sharedMesh, mr.sharedMaterials, mc.gameObject.name);
                if (result.Kind != L2StaticMeshColliderBake.ColliderMeshKind.SolidSubset)
                {
                    throw new System.InvalidOperationException("[Colliders] " + mc.gameObject.name + " in " + prefabPath
                        + " uses cached " + colliderPath + " but now resolves to " + result.Kind
                        + " (run the full collider bake for this tile)");
                }
                Mesh persisted = PersistSolidColliderMesh(mf.sharedMesh, result.Mesh);
                Object.DestroyImmediate(result.Mesh);
                if (AssetDatabase.GetAssetPath(persisted) != colliderPath)
                {
                    throw new System.InvalidOperationException("[Colliders] " + colliderPath + " re-bake landed at "
                        + AssetDatabase.GetAssetPath(persisted));
                }
                done.Add(colliderPath);
            }
        }
        int cached = Directory.GetFiles(SolidColliderCacheRoot, "*_solid.asset").Length;
        if (done.Count != cached)
        {
            Debug.LogError("[Colliders] re-baked " + done.Count + " solid colliders but cache holds " + cached
                + " *_solid.asset (unreferenced cache files are not updated)");
        }
        return "solid colliders re-baked=" + done.Count + " users=" + users + " cached=" + cached;
    }

    [MenuItem("Shnok/0.3. [Interlude] Add StaticMesh colliders (all tiles)")]
    public static void Menu() { Debug.Log("[Colliders] " + Run(null)); }

    /// <param name="tiles">null = all Maps/*/StaticMeshes.prefab</param>
    public static string Run(IEnumerable<string> tiles)
    {
        var paths = new List<string>();
        if (tiles == null)
        {
            foreach (string d in Directory.GetDirectories(L2InterludeMapPaths.MapsAssetRoot))
                paths.Add(L2InterludeMapPaths.StaticMeshesPrefabAssetPath(Path.GetFileName(d)));
        }
        else
        {
            foreach (string tile in tiles)
            {
                if (string.IsNullOrWhiteSpace(tile))
                    throw new System.InvalidOperationException("[Colliders] empty tile id in tile list");
                paths.Add(L2InterludeMapPaths.StaticMeshesPrefabAssetPath(tile.Trim()));
            }
        }

        int added = 0, removedLod = 0, meshSwapped = 0, prefabs = 0, flagsAttached = 0;
        foreach (string prefabPath in paths)
        {
            if (!File.Exists(prefabPath))
            {
                throw new System.IO.FileNotFoundException(
                    "[Colliders] missing StaticMeshes.prefab at '" + prefabPath + "'");
            }

            string tileId = RequireTileIdForStaticMeshesPrefab(prefabPath);
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            int before = added;
            int removedBefore = removedLod;
            int swappedBefore = meshSwapped;
            int flagsBefore = flagsAttached;
            try
            {
                flagsAttached += BakeCollidersForPrefab(root, tileId, prefabPath, ref added, ref removedLod, ref meshSwapped);
                if (added != before || removedLod != removedBefore || meshSwapped != swappedBefore
                    || flagsAttached != flagsBefore)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    prefabs++;
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        return "StaticMesh colliders added: " + added + " in " + prefabs + " prefab(s); collider meshes swapped: "
            + meshSwapped + "; render-only LOD colliders removed: " + removedLod
            + "; collision flags synced: " + flagsAttached;
    }

    internal static string RequireTileIdForStaticMeshesPrefab(string prefabAssetPath)
    {
        if (string.IsNullOrEmpty(prefabAssetPath))
            throw new System.ArgumentException("prefabAssetPath is empty");
        string norm = prefabAssetPath.Replace('\\', '/');
        string prefix = L2InterludeMapPaths.MapsAssetRoot + "/";
        if (!norm.StartsWith(prefix, System.StringComparison.Ordinal))
        {
            throw new System.InvalidOperationException(
                "[Colliders] StaticMeshes.prefab path '" + prefabAssetPath
                + "' must start with '" + prefix + "'");
        }
        int afterMaps = prefix.Length;
        int slash = norm.IndexOf('/', afterMaps);
        if (slash <= afterMaps)
        {
            throw new System.InvalidOperationException(
                "[Colliders] cannot parse tile id from StaticMeshes.prefab path '" + prefabAssetPath + "'");
        }
        string tileId = norm.Substring(afterMaps, slash - afterMaps);
        string expected = L2InterludeMapPaths.StaticMeshesPrefabAssetPath(tileId);
        if (!string.Equals(norm, expected, System.StringComparison.Ordinal))
        {
            throw new System.InvalidOperationException(
                "[Colliders] StaticMeshes.prefab path '" + prefabAssetPath + "' does not match "
                + expected);
        }
        return tileId;
    }

    static int BakeCollidersForPrefab(
        GameObject prefabRoot,
        string tileId,
        string prefabPath,
        ref int added,
        ref int removedLod,
        ref int meshSwapped)
    {
        string t3dAssetPath = L2InterludeMapPaths.T3dAssetPath(tileId);
        L2StaticMeshActor actorSet = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(tileId);
        if (actorSet == null || actorSet.staticMeshes == null)
        {
            throw new System.InvalidOperationException(
                "[Colliders] tile " + tileId + ": no StaticMeshActor list from " + t3dAssetPath);
        }

        var actors = actorSet.staticMeshes;
        int placementCount = 0;
        var used = actors.Count > 0 ? new bool[actors.Count] : System.Array.Empty<bool>();
        int flagsAttached = 0;

        foreach (MeshFilter mf in prefabRoot.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf == null)
                throw new System.InvalidOperationException("[Colliders] null MeshFilter in " + prefabPath);

            if (mf.sharedMesh == null)
            {
                if (L2WaterVolumeSurface.IsInWaterVolumeSubtree(mf.gameObject))
                    continue;
                throw new System.InvalidOperationException(
                    "[Colliders] " + mf.gameObject.name + " in " + prefabPath + " has null sharedMesh");
            }

            if (L2WaterVolumeSurface.IsInWaterVolumeSubtree(mf.gameObject))
            {
                MeshCollider waterMc = mf.GetComponent<MeshCollider>();
                if (waterMc != null)
                {
                    Object.DestroyImmediate(waterMc, true);
                    removedLod++;
                }
                continue;
            }

            string meshRef = RequireQualifiedMeshRef(mf.gameObject, tileId, prefabPath);

            if (IsRenderOnlyLodMeshRef(meshRef))
            {
                MeshCollider lodMc = mf.GetComponent<MeshCollider>();
                if (lodMc != null)
                {
                    Object.DestroyImmediate(lodMc, true);
                    removedLod++;
                }
                continue;
            }

            placementCount++;

            string actorName = mf.gameObject.name;
            if (string.IsNullOrEmpty(actorName))
            {
                throw new System.InvalidOperationException(
                    "[Colliders] unnamed StaticMesh placement in " + prefabPath + " meshRef " + meshRef);
            }

            int matchIndex = FindActorIndexByName(actors, used, actorName);
            L2StaticMesh match = actors[matchIndex];
            if (!string.Equals(match.staticMesh, meshRef, System.StringComparison.Ordinal))
            {
                throw new System.InvalidOperationException(
                    "[Colliders] StaticMeshes.prefab actor '" + actorName + "' meshRef " + meshRef
                    + " does not match t3d StaticMesh " + match.staticMesh + " (tile " + tileId + ")");
            }
            used[matchIndex] = true;

            L2InterludeStaticMeshActorCollision actorFlags = mf.GetComponent<L2InterludeStaticMeshActorCollision>();
            if (actorFlags == null)
            {
                actorFlags = mf.gameObject.AddComponent<L2InterludeStaticMeshActorCollision>();
                flagsAttached++;
            }
            actorFlags.meshRef = match.staticMesh;
            actorFlags.CopyFrom(match.collision);

            if (!actorFlags.WantsMeshCollider)
            {
                MeshCollider noCol = mf.GetComponent<MeshCollider>();
                if (noCol != null)
                {
                    Object.DestroyImmediate(noCol, true);
                    removedLod++;
                }
                continue;
            }

            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null)
            {
                throw new System.InvalidOperationException(
                    "[Colliders] " + mf.gameObject.name + " in " + prefabPath + " has MeshFilter but no MeshRenderer");
            }

            EnsureRendererMaterials(mf, prefabPath, meshRef);
            L2StaticMeshColliderBake.L2StaticMeshColliderMeshResult colliderResult;
            try
            {
                colliderResult = L2StaticMeshColliderBake.ResolveColliderMesh(
                    mf.sharedMesh, mr.sharedMaterials, meshRef);
            }
            catch (System.Exception ex)
            {
                throw new System.InvalidOperationException(
                    "[Colliders] " + mf.gameObject.name + " in " + prefabPath + ": " + ex.Message, ex);
            }

            if (colliderResult.Kind == L2StaticMeshColliderBake.ColliderMeshKind.FoliageOnly)
            {
                MeshCollider foliageOnly = mf.GetComponent<MeshCollider>();
                if (foliageOnly != null)
                {
                    Object.DestroyImmediate(foliageOnly, true);
                    removedLod++;
                }
                continue;
            }

            Mesh colliderMesh = PersistSolidColliderMesh(mf.sharedMesh, colliderResult.Mesh);
            string layerName = actorFlags.bBlockZeroExtentTraces ? "StaticMesh" : "Ignore Raycast";
            int wantLayer = LayerMask.NameToLayer(layerName);
            if (wantLayer < 0)
            {
                throw new System.InvalidOperationException(
                    "[Colliders] " + mf.gameObject.name + " in " + prefabPath
                    + ": Unity layer '" + layerName + "' is missing (Project Settings > Tags and Layers)");
            }
            mf.gameObject.layer = wantLayer;
            MeshCollider mc = mf.GetComponent<MeshCollider>();
            if (mc == null)
            {
                mc = mf.gameObject.AddComponent<MeshCollider>();
                added++;
            }
            if (mc.sharedMesh != colliderMesh)
            {
                mc.sharedMesh = colliderMesh;
                meshSwapped++;
            }
        }

        if (placementCount > 0 && actors.Count == 0)
        {
            throw new System.InvalidOperationException(
                "[Colliders] tile " + tileId + " has StaticMeshes.prefab with " + placementCount
                + " placement(s) but " + t3dAssetPath + " lists zero StaticMeshActor entries");
        }

        return flagsAttached;
    }

    static Mesh PersistSolidColliderMesh(Mesh renderMesh, Mesh resolvedColliderMesh)
    {
        if (ReferenceEquals(renderMesh, resolvedColliderMesh))
            return resolvedColliderMesh;
        if (resolvedColliderMesh == null)
        {
            throw new System.InvalidOperationException(
                "[Colliders] solid collider bake returned null mesh for render mesh " + renderMesh.name);
        }
        string renderPath = AssetDatabase.GetAssetPath(renderMesh);
        if (string.IsNullOrEmpty(renderPath))
        {
            throw new System.InvalidOperationException(
                "[Colliders] cannot cache solid collider for unnamed mesh " + renderMesh.name);
        }
        string renderGuid = AssetDatabase.AssetPathToGUID(renderPath);
        if (string.IsNullOrEmpty(renderGuid))
        {
            throw new System.InvalidOperationException(
                "[Colliders] cannot cache solid collider for mesh at " + renderPath);
        }
        Directory.CreateDirectory(SolidColliderCacheRoot);
        string assetPath = SolidColliderCacheRoot + "/" + renderGuid + "_solid.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing != null)
        {
            if (!ColliderMeshesMatch(existing, resolvedColliderMesh))
            {
                // Rewrite in place: keeps the asset GUID so scene/prefab MeshCollider references survive.
                string keptName = renderMesh.name + "_SolidCollider";
                EditorUtility.CopySerialized(resolvedColliderMesh, existing);
                existing.name = keptName;
                EditorUtility.SetDirty(existing);
            }
            return existing;
        }
        Mesh assetMesh = Object.Instantiate(resolvedColliderMesh);
        assetMesh.name = renderMesh.name + "_SolidCollider";
        AssetDatabase.CreateAsset(assetMesh, assetPath);
        AssetDatabase.SaveAssets();
        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(assetMesh, out string assetGuid, out long _) || string.IsNullOrEmpty(assetGuid))
        {
            Debug.LogError("[Colliders] failed to obtain persistent GUID for " + assetPath + " (" + renderMesh.name + ")");
            throw new System.InvalidOperationException("[Colliders] missing GUID for newly created " + assetPath);
        }
        return assetMesh;
    }

    static bool ColliderMeshesMatch(Mesh cached, Mesh expected)
    {
        if (cached.vertexCount != expected.vertexCount)
            return false;
        if (cached.indexFormat != expected.indexFormat)
            return false;
        using (Mesh.MeshDataArray cachedData = Mesh.AcquireReadOnlyMeshData(cached))
        using (Mesh.MeshDataArray expectedData = Mesh.AcquireReadOnlyMeshData(expected))
        {
            if (cachedData.Length != 1 || expectedData.Length != 1)
                return false;
            Mesh.MeshData cachedMesh = cachedData[0];
            Mesh.MeshData expectedMesh = expectedData[0];
            if (cachedMesh.subMeshCount != expectedMesh.subMeshCount)
                return false;
            if (cachedMesh.vertexCount != expectedMesh.vertexCount)
                return false;

            using (var cachedVerts = new NativeArray<Vector3>(cachedMesh.vertexCount, Allocator.Temp))
            using (var expectedVerts = new NativeArray<Vector3>(expectedMesh.vertexCount, Allocator.Temp))
            {
                cachedMesh.GetVertices(cachedVerts);
                expectedMesh.GetVertices(expectedVerts);
                for (int i = 0; i < cachedVerts.Length; i++)
                {
                    if (cachedVerts[i] != expectedVerts[i])
                        return false;
                }
            }

            for (int sub = 0; sub < cachedMesh.subMeshCount; sub++)
            {
                SubMeshDescriptor cachedSub = cachedMesh.GetSubMesh(sub);
                SubMeshDescriptor expectedSub = expectedMesh.GetSubMesh(sub);
                if (cachedSub.indexStart != expectedSub.indexStart
                    || cachedSub.indexCount != expectedSub.indexCount
                    || cachedSub.baseVertex != expectedSub.baseVertex)
                    return false;
                int end = cachedSub.indexStart + cachedSub.indexCount;
                if (cachedMesh.indexFormat == IndexFormat.UInt16)
                {
                    NativeArray<ushort> cachedIdx = cachedMesh.GetIndexData<ushort>();
                    NativeArray<ushort> expectedIdx = expectedMesh.GetIndexData<ushort>();
                    for (int i = cachedSub.indexStart; i < end; i++)
                    {
                        if (cachedIdx[i] != expectedIdx[i])
                            return false;
                    }
                }
                else
                {
                    NativeArray<uint> cachedIdx = cachedMesh.GetIndexData<uint>();
                    NativeArray<uint> expectedIdx = expectedMesh.GetIndexData<uint>();
                    for (int i = cachedSub.indexStart; i < end; i++)
                    {
                        if (cachedIdx[i] != expectedIdx[i])
                            return false;
                    }
                }
            }
        }

        return true;
    }

    static void EnsureRendererMaterials(MeshFilter mf, string prefabPath, string meshRef)
    {
        MeshRenderer mr = mf.GetComponent<MeshRenderer>();
        if (mr == null)
        {
            throw new System.InvalidOperationException(
                "[Colliders] " + mf.gameObject.name + " in " + prefabPath + " has MeshFilter but no MeshRenderer");
        }
        Material[] mats = mr.sharedMaterials;
        if (mats == null)
        {
            throw new System.InvalidOperationException(
                "[Colliders] " + mf.gameObject.name + " in " + prefabPath + " has null sharedMaterials");
        }
        bool needsSlots = mf.sharedMesh != null && mats.Length < mf.sharedMesh.subMeshCount;
        for (int i = 0; i < mats.Length && !needsSlots; i++)
        {
            if (mats[i] == null)
                needsSlots = true;
        }
        if (!needsSlots)
            return;
        string meshPath = StaticMeshUtils.GetMeshPath(meshRef);
        try
        {
            L2StaticMeshActorMaterialSlots.AssignMissingSlots(mf.gameObject, meshPath, meshRef);
        }
        catch (System.Exception ex)
        {
            throw new System.InvalidOperationException(
                "[Colliders] " + mf.gameObject.name + " in " + prefabPath + " mesh " + meshRef + " (" + meshPath + "): "
                + ex.Message, ex);
        }
    }

    /// <summary>
    /// Render-only LOD stand-ins never get collision (Interlude package naming convention).
    /// </summary>
    static bool IsRenderOnlyLodMeshRef(string meshRef)
    {
        string n = meshRef.ToLowerInvariant();
        return System.Text.RegularExpressions.Regex.IsMatch(n, @"(^|[^a-z0-9])lod[0-9]*($|[^a-z0-9])");
    }

    static string RequireQualifiedMeshRef(GameObject go, string tileId, string prefabPath)
    {
        string meshRef = L2StaticMeshActorRef.GetMeshRef(go);
        if (string.IsNullOrEmpty(meshRef) || meshRef.IndexOf('.') < 0)
        {
            throw new System.InvalidOperationException(
                "[Colliders] tile " + tileId + " object '" + go.name + "' in " + prefabPath
                + " has unqualified meshRef '" + meshRef + "' (expected Package.Mesh)");
        }
        return meshRef;
    }

    static int FindActorIndexByName(IList<L2StaticMesh> actors, bool[] used, string actorName)
    {
        int found = -1;
        for (int i = 0; i < actors.Count; i++)
        {
            if (!string.Equals(actors[i].actorName, actorName, System.StringComparison.Ordinal))
                continue;
            if (used[i])
            {
                throw new System.InvalidOperationException(
                    "[Colliders] duplicate StaticMeshActor Name=" + actorName + " in t3d and prefab");
            }
            if (found >= 0)
            {
                throw new System.InvalidOperationException(
                    "[Colliders] ambiguous StaticMeshActor Name=" + actorName + " in t3d ("
                    + actors[found].staticMesh + " vs " + actors[i].staticMesh + ")");
            }
            found = i;
        }
        if (found < 0)
        {
            throw new System.InvalidOperationException(
                "[Colliders] StaticMeshes.prefab orphan: object '" + actorName
                + "' has no StaticMeshActor Name=" + actorName + " in t3d");
        }
        return found;
    }
}