using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime bind for <c>&lt;tile&gt;_MovableStaticMesh.bytes</c> (streamed tiles and additive l2_lobby).
/// Spawns meshes under the terrain root without modifying baked StaticMeshes.prefab or the scene file.
/// UE2 swing motion is deferred until <c>AMovableStaticMeshActor::Tick</c> is verified from Engine.dll;
/// L2MS archives still carry <c>L2RotatorRate</c>/<c>L2RotatorMax</c>/<c>L2AccelRatio</c>.
/// </summary>
public static class MapTileMovableStaticMeshBinding
{
    public const string ArchiveSuffix = "_MovableStaticMesh";

    public static string ChildName(string tile) => tile + ArchiveSuffix;

    public static string ArchiveResourcePath(string tile) =>
        "Data/Maps/" + tile + "/" + tile + ArchiveSuffix;

    public static TextAsset LoadArchive(string tile) =>
        Resources.Load<TextAsset>(ArchiveResourcePath(tile));

    public static bool HasArchive(string tile) => LoadArchive(tile) != null;

    /// <summary>
    /// Attaches or reuses spawned actors under <paramref name="parent"/>.
    /// Returns false when the archive is missing.
    /// </summary>
    public static bool EnsureSpawned(string tile, Transform parent, out GameObject host)
    {
        host = null;
        if (parent == null)
            throw new ArgumentNullException(nameof(parent));
        if (string.IsNullOrEmpty(tile))
            throw new ArgumentException("[MovableStaticMesh] tile id is required", nameof(tile));

        string childName = ChildName(tile);
        Transform existing = parent.Find(childName);
        if (existing != null)
        {
            host = existing.gameObject;
            return true;
        }

        TextAsset archive = LoadArchive(tile);
        if (archive == null)
            return false;

        if (!L2MovableStaticMeshArchive.TryRead(archive.bytes, out L2MovableStaticMeshArchive.ReadResult parsed)
            || parsed.Records.Count == 0)
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "[MovableStaticMesh] " + tile + ": failed to read " + tile + ArchiveSuffix
                + (string.IsNullOrEmpty(parsed?.Error) ? string.Empty : " (" + parsed.Error + ")"));
            return false;
        }

        host = new GameObject(childName);
        host.transform.SetParent(parent, true);

        var spawned = new List<GameObject>(parsed.Records.Count);
        var swaying = new List<L2MovableStaticMeshHost.SwayEntry>(parsed.Records.Count);
        bool warnedV1NoPrePivot = false;
        for (int i = 0; i < parsed.Records.Count; i++)
        {
            L2MovableStaticMeshRecord record = parsed.Records[i];
            if (!parsed.HasPrePivot && !warnedV1NoPrePivot && L2MovableStaticMeshSway.HasSwayParameters(record))
            {
                warnedV1NoPrePivot = true;
                Debug.LogWarning("[MovableStaticMesh] " + tile + ": archive is v" + parsed.Version
                    + " without PrePivot; rotator sway disabled until re-extracted as v2.");
            }
            if (!TrySpawn(tile, record, i, host.transform, out GameObject actor, out L2MovableStaticMeshHost.SwayEntry sway))
                continue;
            spawned.Add(actor);
            if (sway.Target != null)
                swaying.Add(sway);
        }

        if (spawned.Count == 0)
        {
            UnityEngine.Object.Destroy(host);
            host = null;
            return false;
        }

        int decoLayer = LayerMask.NameToLayer("Deco");
        if (decoLayer >= 0)
        {
            ApplyLayerRecursive(host, decoLayer);
        }

        for (int i = 0; i < spawned.Count; i++)
        {
            L2TwoSidedMaterials.BindHierarchy(
                spawned[i],
                logIfPropsMissing: false,
                "movable static mesh " + tile);
        }

        var keeper = host.AddComponent<L2MovableStaticMeshHost>();
        keeper.Initialize(tile, spawned, swaying);
        return true;
    }

    static void ApplyLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        Transform t = go.transform;
        for (int i = 0; i < t.childCount; i++)
            ApplyLayerRecursive(t.GetChild(i).gameObject, layer);
    }

    static bool TrySpawn(string tile, L2MovableStaticMeshRecord record, int index, Transform parent, out GameObject actor, out L2MovableStaticMeshHost.SwayEntry sway)
    {
        actor = null;
        sway = default;
        string path = record.ResourcesMeshPath;
        if (string.IsNullOrEmpty(path))
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "[MovableStaticMesh] " + tile + " actor " + record.ActorName
                + ": cannot resolve Resources path for mesh " + record.MeshRef);
            return false;
        }

        GameObject prefab = Resources.Load<GameObject>(path);
        if (prefab == null)
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "[MovableStaticMesh] " + tile + " actor " + record.ActorName
                + ": missing StaticMesh Resources/" + path);
            return false;
        }

        const float meshLocalYawFixDegrees = 90f;
        Vector3 rotUu = record.HasRotation ? record.RotationUu.ToPitchYawRollUu() : Vector3.zero;
        L2Ue2ActorXform.Pose pose = L2Ue2ActorXform.Evaluate(
            record.LocationUu,
            rotUu,
            record.PrePivotUu,
            record.DrawScale,
            record.DrawScale3D,
            record.HasDrawScale3D,
            meshLocalYawFixDegrees,
            prefab.transform.rotation,
            prefab.transform.localScale,
            record.ActorName);

        actor = UnityEngine.Object.Instantiate(prefab, pose.position, pose.rotation);
        actor.name = record.ActorName;
        actor.transform.localScale = pose.localScale;
        actor.transform.SetParent(parent, true);
        if (L2MovableStaticMeshSway.CanSway(record))
        {
            // Engine.u MovableStaticMeshActor.uc: bUseL2RotatorRandomStart=true.
            float phase = L2MovableStaticMeshSway.ComputeDefaultPhaseOffsetSeconds(record, index);
            sway = new L2MovableStaticMeshHost.SwayEntry
            {
                Target = actor.transform,
                Record = record,
                PrefabLocalRotation = prefab.transform.rotation,
                PrefabLocalScale = prefab.transform.localScale,
                MeshLocalYawFixDegrees = meshLocalYawFixDegrees,
                PhaseOffsetSeconds = phase,
            };
        }
        return true;
    }
}