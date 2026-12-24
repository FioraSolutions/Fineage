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
        throw new System.NotSupportedException(
            "[Colliders] RepairNullSolidColliders is disabled under the exact UE2 actor-flag collider rule: "
            + "bulk repair cannot bypass per-actor t3d flags. Migrate the tile t3d and bake via L2TileBakeCli --tile <tile> --steps StaticMeshes.");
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
        throw new System.NotSupportedException(
            "[Colliders] RebakeSolidColliders is disabled under the exact UE2 actor-flag collider rule: "
            + "bulk rebake cannot bypass per-actor t3d flags. Migrate the tile t3d and bake via L2TileBakeCli --tile <tile> --steps StaticMeshes.");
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
                int changedInPrefab = 0;
                flagsAttached += BakeCollidersForPrefab(root, tileId, prefabPath, ref added, ref removedLod, ref meshSwapped, ref changedInPrefab);
                if (added != before || removedLod != removedBefore || meshSwapped != swappedBefore
                    || flagsAttached != flagsBefore || changedInPrefab > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    prefabs++;
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        int pruned = tiles == null ? PruneUnusedSolidColliders() : 0;
        return "StaticMesh colliders added: " + added + " in " + prefabs + " prefab(s); collider meshes swapped: "
            + meshSwapped + "; render-only LOD colliders removed: " + removedLod
            + "; collision flags synced: " + flagsAttached
            + (tiles == null ? "; unused solid colliders pruned: " + pruned : "");
    }

    /// <summary>
    /// Re-resolves MeshColliders across all tile StaticMeshes.prefab files from their existing
    /// L2InterludeStaticMeshActorCollision flags and current L2StaticMeshColliderBake rules,
    /// then prunes unreferenced *_solid.asset cache files.
    /// Unity -batchmode -quit -executeMethod L2InterludeStaticMeshColliders.SyncAllPrefabsCollidersCli
    /// </summary>
    public static void SyncAllPrefabsCollidersCli()
    {
        Debug.Log("[Colliders] " + SyncAllPrefabsColliders());
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }

    public static string SyncAllPrefabsColliders()
    {
        throw new System.NotSupportedException(
            "[Colliders] SyncAllPrefabsColliders is disabled under the exact UE2 actor-flag collider rule: "
            + "bulk sync cannot bypass per-actor t3d flags. Migrate the tile t3d and bake via L2TileBakeCli --tile <tile> --steps StaticMeshes.");
    }

    public static int PruneUnusedSolidColliders()
    {
        if (!Directory.Exists(SolidColliderCacheRoot))
            return 0;
        var referenced = new HashSet<string>(System.StringComparer.Ordinal);
        foreach (string d in Directory.GetDirectories(L2InterludeMapPaths.MapsAssetRoot))
        {
            string prefabPath = L2InterludeMapPaths.StaticMeshesPrefabAssetPath(Path.GetFileName(d));
            if (!File.Exists(prefabPath))
                continue;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
                continue;
            foreach (MeshCollider mc in prefab.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mc.sharedMesh == null)
                    continue;
                string p = AssetDatabase.GetAssetPath(mc.sharedMesh);
                if (!string.IsNullOrEmpty(p) && p.StartsWith(SolidColliderCacheRoot + "/", System.StringComparison.Ordinal))
                    referenced.Add(p.Replace('\\', '/'));
            }
        }
        int removed = 0;
        foreach (string file in Directory.GetFiles(SolidColliderCacheRoot, "*_solid.asset"))
        {
            string assetPath = file.Replace('\\', '/');
            if (referenced.Contains(assetPath))
                continue;
            if (AssetDatabase.DeleteAsset(assetPath))
                removed++;
        }
        return removed;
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
        ref int meshSwapped,
        ref int changedInPrefab)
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
            bool flagsChanged = actorFlags.meshRef != match.staticMesh
                || actorFlags.bCollideActors != match.collision.bCollideActors
                || actorFlags.bBlockActors != match.collision.bBlockActors
                || actorFlags.bBlockPlayers != match.collision.bBlockPlayers
                || actorFlags.bBlockKarma != match.collision.bBlockKarma
                || actorFlags.bBlockZeroExtentTraces != match.collision.bBlockZeroExtentTraces
                || actorFlags.bBlockNonZeroExtentTraces != match.collision.bBlockNonZeroExtentTraces;
            actorFlags.meshRef = match.staticMesh;
            actorFlags.CopyFrom(match.collision);
            if (flagsChanged)
                changedInPrefab++;

            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr != null && match.collision.HasAllRequiredFlags
                && match.collision.bCollideActors
                && match.collision.bBlockNonZeroExtentTraces
                && (match.collision.bBlockActors || match.collision.bBlockPlayers))
            {
                EnsureRendererMaterials(mf, prefabPath, meshRef);
            }

            L2StaticMeshColliderBake.L2StaticMeshColliderMeshResult colliderResult;
            try
            {
                colliderResult = L2StaticMeshColliderBake.EvaluateActorRule(
                    match.collision,
                    mf.sharedMesh,
                    mr != null ? mr.sharedMaterials : null,
                    meshRef,
                    mf.gameObject.name);
            }
            catch (System.Exception ex)
            {
                throw new System.InvalidOperationException(
                    "[Colliders] " + mf.gameObject.name + " in " + prefabPath + ": " + ex.Message, ex);
            }

            int wantLayer = LayerMask.NameToLayer(colliderResult.LayerName);
            if (wantLayer < 0)
            {
                throw new System.InvalidOperationException(
                    "[Colliders] " + mf.gameObject.name + " in " + prefabPath
                    + ": Unity layer '" + colliderResult.LayerName + "' is missing (Project Settings > Tags and Layers)");
            }
            if (mf.gameObject.layer != wantLayer)
            {
                mf.gameObject.layer = wantLayer;
                changedInPrefab++;
            }

            if (colliderResult.Kind == L2StaticMeshColliderBake.ColliderMeshKind.NoCollider)
            {
                MeshCollider noCol = mf.GetComponent<MeshCollider>();
                if (noCol != null)
                {
                    Object.DestroyImmediate(noCol, true);
                    removedLod++;
                }
                continue;
            }

            Mesh colliderMesh = PersistSolidColliderMesh(mf.sharedMesh, colliderResult.Mesh);
            DestroyTransientColliderMesh(mf.sharedMesh, colliderResult.Mesh);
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

    static void DestroyTransientColliderMesh(Mesh renderMesh, Mesh colliderMesh)
    {
        if (colliderMesh == null || ReferenceEquals(colliderMesh, renderMesh) || AssetDatabase.Contains(colliderMesh))
            return;
        Object.DestroyImmediate(colliderMesh);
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
                MarkSolidColliderCacheMeshNonReadable(existing);
                EditorUtility.SetDirty(existing);
            }
            return existing;
        }
        Mesh assetMesh = Object.Instantiate(resolvedColliderMesh);
        assetMesh.name = renderMesh.name + "_SolidCollider";
        MarkSolidColliderCacheMeshNonReadable(assetMesh);
        AssetDatabase.CreateAsset(assetMesh, assetPath);
        AssetDatabase.SaveAssets();
        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(assetMesh, out string assetGuid, out long _) || string.IsNullOrEmpty(assetGuid))
        {
            Debug.LogError("[Colliders] failed to obtain persistent GUID for " + assetPath + " (" + renderMesh.name + ")");
            throw new System.InvalidOperationException("[Colliders] missing GUID for newly created " + assetPath);
        }
        return assetMesh;
    }

    /// <summary>
    /// Serialized *_solid.asset meshes must stay non-readable (import policy solid-collider-cache).
    /// </summary>
    static void MarkSolidColliderCacheMeshNonReadable(Mesh mesh)
    {
        if (mesh == null)
            return;
        mesh.UploadMeshData(markNoLongerReadable: true);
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