using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds physics meshes and assigns layers for Interlude static meshes strictly from
/// official UE2 actor collision flags and per-slot <c>StaticMesh.Materials[i].EnableCollision</c>.
/// No material-role heuristic or silent fallback is used.
/// </summary>
public static class L2StaticMeshColliderBake
{
    public const string DefaultLayerName = "Default";
    public const string StaticMeshLayerName = "StaticMesh";

    public enum ColliderMeshKind
    {
        /// <summary>No collider should be attached; layer is Default.</summary>
        NoCollider,
        /// <summary>Every submesh has EnableCollision=true; use the render mesh as-is on layer StaticMesh.</summary>
        FullRenderMesh,
        /// <summary>Some submeshes have EnableCollision=true; use <see cref="L2StaticMeshColliderMeshResult.Mesh"/> on layer StaticMesh.</summary>
        SolidSubset,
    }

    public readonly struct L2StaticMeshColliderMeshResult
    {
        public ColliderMeshKind Kind { get; }
        public Mesh Mesh { get; }
        public string LayerName { get; }

        public L2StaticMeshColliderMeshResult(ColliderMeshKind kind, Mesh mesh, string layerName)
        {
            Kind = kind;
            Mesh = mesh;
            LayerName = layerName;
        }
    }

    /// <summary>
    /// The one UE2 actor collision formula shared by the pre-write guard and <see cref="EvaluateActorRule"/>:
    /// move = bCollideActors &amp;&amp; bBlockNonZeroExtentTraces &amp;&amp; (bBlockActors || bBlockPlayers);
    /// click = bCollideActors &amp;&amp; bBlockZeroExtentTraces.
    /// </summary>
    public static void ComputeActorMoveClick(L2StaticMeshActorCollisionDefaults actorFlags, out bool move, out bool click)
    {
        move = actorFlags.bCollideActors
            && actorFlags.bBlockNonZeroExtentTraces
            && (actorFlags.bBlockActors || actorFlags.bBlockPlayers);
        click = actorFlags.bCollideActors
            && actorFlags.bBlockZeroExtentTraces;
    }

    /// <summary>
    /// Render-only LOD stand-ins never get collision (Interlude package naming convention).
    /// </summary>
    public static bool IsRenderOnlyLodMeshRef(string meshRef)
    {
        if (string.IsNullOrEmpty(meshRef))
            return false;
        string n = meshRef.ToLowerInvariant();
        return System.Text.RegularExpressions.Regex.IsMatch(n, @"(^|[^a-z0-9])lod[0-9]*($|[^a-z0-9])");
    }

    /// <summary>
    /// Pre-write validation guard for a single parsed t3d StaticMeshActor entry.
    /// Ensures all 5 explicit collision flags are present, no mixed flags (move != click),
    /// and every colliding non-LOD actor has a valid row in the UE2 StaticMesh collision index.
    /// Throws before any prefab/scene write occurs.
    /// </summary>
    public static void ValidateTileActorFlagsBeforeWrite(
        string tileId,
        string actorName,
        string meshRef,
        L2StaticMeshActorCollisionDefaults actorFlags,
        IL2Ue2StaticMeshCollisionIndex index = null)
    {
        if (string.IsNullOrEmpty(meshRef))
            return;

        string ownerId = string.IsNullOrEmpty(tileId) ? (actorName ?? meshRef) : (tileId + "/" + (actorName ?? meshRef));
        if (!actorFlags.HasAllRequiredFlags)
        {
            throw new InvalidDataException(
                "[StaticMeshCollider] pre-write validation failed for " + ownerId + " (" + meshRef
                + "): missing required t3d collision flag(s): " + actorFlags.MissingRequiredFlagsDescription());
        }

        ComputeActorMoveClick(actorFlags, out bool move, out bool click);

        if (move != click)
        {
            throw new NotSupportedException(
                "[StaticMeshCollider] pre-write validation failed for " + ownerId + " (" + meshRef
                + "): mixed flags not supported yet (move=" + move + ", click=" + click + ")");
        }

        if (!move || IsRenderOnlyLodMeshRef(meshRef))
            return;

        IL2Ue2StaticMeshCollisionIndex resolvedIndex = index ?? L2Ue2StaticMeshCollisionIndex.Default;
        if (!resolvedIndex.TryGet(meshRef, out L2Ue2StaticMeshCollisionEntry entry))
        {
            throw new InvalidDataException(
                "[StaticMeshCollider] pre-write validation failed for " + ownerId
                + ": missing mesh collision index row for '" + meshRef + "'");
        }

        if (entry.HasAnySimpleCollision)
        {
            throw new NotSupportedException(
                "[StaticMeshCollider] pre-write validation failed for " + ownerId + " (" + entry.FullRef
                + "): UseSimple*Collision not supported yet");
        }

        if (entry.HasCollisionModel)
        {
            throw new NotSupportedException(
                "[StaticMeshCollider] pre-write validation failed for " + ownerId + " (" + entry.FullRef
                + "): CollisionModel not supported yet");
        }
    }

    /// <summary>
    /// Evaluates the exact UE2 actor + StaticMesh collision rule:
    ///   move  = bCollideActors &amp;&amp; bBlockNonZeroExtentTraces &amp;&amp; (bBlockActors || bBlockPlayers)
    ///   click = bCollideActors &amp;&amp; bBlockZeroExtentTraces
    ///   move != click                     -&gt; error: mixed flags not supported yet
    ///   move == false                     -&gt; NoCollider, layer Default
    ///   missing mesh collision index row  -&gt; error
    ///   UseSimple*Collision == true       -&gt; error: not supported yet
    ///   hasCollisionModel == true         -&gt; error: not supported yet
    ///   no slot with EnableCollision=true -&gt; NoCollider, layer Default
    ///   all slots true                    -&gt; FullRenderMesh, layer StaticMesh
    ///   some slots true                   -&gt; SolidSubset (those submeshes only), layer StaticMesh
    /// </summary>
    public static L2StaticMeshColliderMeshResult EvaluateActorRule(
        L2StaticMeshActorCollisionDefaults actorFlags,
        Mesh renderMesh,
        Material[] materials,
        string meshRef,
        string ownerId,
        IL2Ue2StaticMeshCollisionIndex index = null)
    {
        if (string.IsNullOrEmpty(ownerId))
            throw new ArgumentNullException(nameof(ownerId));
        if (string.IsNullOrEmpty(meshRef))
            throw new ArgumentNullException(nameof(meshRef));

        if (!actorFlags.HasAllRequiredFlags)
        {
            throw new InvalidDataException(
                "[StaticMeshCollider] " + ownerId + " (" + meshRef + "): missing required t3d collision flag(s): "
                + actorFlags.MissingRequiredFlagsDescription());
        }

        ComputeActorMoveClick(actorFlags, out bool move, out bool click);

        if (move != click)
        {
            throw new NotSupportedException(
                "[StaticMeshCollider] " + ownerId + " (" + meshRef + "): mixed flags not supported yet "
                + "(move=" + move + ", click=" + click
                + ", bCollideActors=" + actorFlags.bCollideActors
                + ", bBlockActors=" + actorFlags.bBlockActors
                + ", bBlockPlayers=" + actorFlags.bBlockPlayers
                + ", bBlockZeroExtentTraces=" + actorFlags.bBlockZeroExtentTraces
                + ", bBlockNonZeroExtentTraces=" + actorFlags.bBlockNonZeroExtentTraces + ")");
        }

        if (!move)
            return new L2StaticMeshColliderMeshResult(ColliderMeshKind.NoCollider, null, DefaultLayerName);

        IL2Ue2StaticMeshCollisionIndex resolvedIndex = index ?? L2Ue2StaticMeshCollisionIndex.Default;
        if (!resolvedIndex.TryGet(meshRef, out L2Ue2StaticMeshCollisionEntry entry))
        {
            throw new InvalidDataException(
                "[StaticMeshCollider] " + ownerId + ": missing mesh collision index row for '" + meshRef + "'");
        }

        return ResolveColliderMesh(renderMesh, materials, ownerId, entry);
    }

    /// <summary>
    /// Resolves the collider mesh and target layer from a mesh's UE2 <see cref="L2Ue2StaticMeshCollisionEntry"/>.
    /// </summary>
    public static L2StaticMeshColliderMeshResult ResolveColliderMesh(
        Mesh renderMesh,
        Material[] materials,
        string ownerId,
        L2Ue2StaticMeshCollisionEntry entry)
    {
        if (renderMesh == null)
            throw new ArgumentNullException(nameof(renderMesh));
        if (string.IsNullOrEmpty(ownerId))
            throw new ArgumentNullException(nameof(ownerId));
        if (entry == null)
            throw new ArgumentNullException(nameof(entry));

        if (entry.HasAnySimpleCollision)
        {
            throw new NotSupportedException(
                "[StaticMeshCollider] " + ownerId + " (" + entry.FullRef + "): UseSimple*Collision not supported yet "
                + "(UseSimpleBoxCollision=" + entry.UseSimpleBoxCollision
                + ", UseSimpleLineCollision=" + entry.UseSimpleLineCollision
                + ", UseSimpleKarmaCollision=" + entry.UseSimpleKarmaCollision + ")");
        }

        if (entry.HasCollisionModel)
        {
            throw new NotSupportedException(
                "[StaticMeshCollider] " + ownerId + " (" + entry.FullRef + "): CollisionModel not supported yet");
        }

        if (entry.Slots == null || entry.Slots.Count == 0)
            return new L2StaticMeshColliderMeshResult(ColliderMeshKind.NoCollider, null, DefaultLayerName);

        bool anySlotTrue = false;
        bool allSlotsTrue = true;
        for (int i = 0; i < entry.Slots.Count; i++)
        {
            if (entry.Slots[i].EnableCollision)
                anySlotTrue = true;
            else
                allSlotsTrue = false;
        }

        if (!anySlotTrue)
            return new L2StaticMeshColliderMeshResult(ColliderMeshKind.NoCollider, null, DefaultLayerName);
        if (allSlotsTrue)
            return new L2StaticMeshColliderMeshResult(ColliderMeshKind.FullRenderMesh, renderMesh, StaticMeshLayerName);

        using Mesh.MeshDataArray dataArray = Mesh.AcquireReadOnlyMeshData(renderMesh);
        if (dataArray.Length != 1)
        {
            throw new InvalidDataException("[StaticMeshCollider] " + ownerId + " mesh data length "
                + dataArray.Length + " (expected 1)");
        }

        Mesh.MeshData meshData = dataArray[0];
        int subMeshCount = meshData.subMeshCount;
        bool[] submeshEnabled = ResolveSubmeshEnableFlags(entry, materials, subMeshCount, ownerId);

        var solidTriangles = new List<int>(renderMesh.triangles.Length);
        bool anySolid = false;
        bool anyNonSolid = false;
        for (int submesh = 0; submesh < subMeshCount; submesh++)
        {
            if (submeshEnabled[submesh])
            {
                anySolid = true;
                SubMeshDescriptor subDesc = meshData.GetSubMesh(submesh);
                if (meshData.indexFormat == IndexFormat.UInt16)
                {
                    NativeArray<ushort> indices = meshData.GetIndexData<ushort>();
                    int end = subDesc.indexStart + subDesc.indexCount;
                    for (int i = subDesc.indexStart; i < end; i++)
                        solidTriangles.Add(indices[i] + subDesc.baseVertex);
                }
                else
                {
                    NativeArray<uint> indices = meshData.GetIndexData<uint>();
                    int end = subDesc.indexStart + subDesc.indexCount;
                    for (int i = subDesc.indexStart; i < end; i++)
                        solidTriangles.Add((int)indices[i] + subDesc.baseVertex);
                }
            }
            else
            {
                anyNonSolid = true;
            }
        }

        if (!anySolid)
            return new L2StaticMeshColliderMeshResult(ColliderMeshKind.NoCollider, null, DefaultLayerName);
        if (!anyNonSolid)
            return new L2StaticMeshColliderMeshResult(ColliderMeshKind.FullRenderMesh, renderMesh, StaticMeshLayerName);

        var colliderMesh = new Mesh
        {
            name = renderMesh.name + "_SolidCollider",
            indexFormat = meshData.indexFormat,
        };
        // Stream 0 is interleaved (position + normal + tangent + uv); GetVertexData<Vector3>(0) would read
        // that raw buffer as positions. GetVertices decodes only the Position attribute.
        using (var positions = new NativeArray<Vector3>(meshData.vertexCount, Allocator.Temp))
        {
            meshData.GetVertices(positions);
            colliderMesh.vertices = positions.ToArray();
        }
        colliderMesh.triangles = solidTriangles.ToArray();
        colliderMesh.RecalculateBounds();
        return new L2StaticMeshColliderMeshResult(ColliderMeshKind.SolidSubset, colliderMesh, StaticMeshLayerName);
    }

    static bool[] ResolveSubmeshEnableFlags(
        L2Ue2StaticMeshCollisionEntry entry,
        Material[] materials,
        int subMeshCount,
        string ownerId)
    {
        var enabled = new bool[subMeshCount];
        if (entry.Slots.Count == subMeshCount)
        {
            for (int i = 0; i < subMeshCount; i++)
                enabled[i] = entry.Slots[i].EnableCollision;
            return enabled;
        }

        // Blender/FBX merges duplicate UE2 material slots (same MaterialName) into one submesh
        // while preserving first-occurrence order. Try deduplicating by MaterialName first
        // (failing loud if duplicates disagree on EnableCollision).
        var deduped = new List<L2Ue2StaticMeshCollisionSlot>(entry.Slots.Count);
        var seenDedup = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        bool dedupConflict = false;
        for (int i = 0; i < entry.Slots.Count; i++)
        {
            var slot = entry.Slots[i];
            if (string.IsNullOrEmpty(slot.MaterialName))
            {
                deduped.Add(slot);
                continue;
            }
            if (seenDedup.TryGetValue(slot.MaterialName, out bool prevEc))
            {
                if (prevEc != slot.EnableCollision)
                {
                    dedupConflict = true;
                    break;
                }
                continue;
            }
            seenDedup[slot.MaterialName] = slot.EnableCollision;
            deduped.Add(slot);
        }
        if (!dedupConflict && deduped.Count == subMeshCount)
        {
            for (int i = 0; i < subMeshCount; i++)
                enabled[i] = deduped[i].EnableCollision;
            return enabled;
        }

        // When UE2 StaticMesh.Materials also contains unused slots omitted by FBX export,
        // match each Unity submesh material by name against entry.Slots; fail loud on missing or ambiguous.
        if (materials == null || materials.Length != subMeshCount)
        {
            throw new InvalidDataException(
                "[StaticMeshCollider] " + ownerId + " (" + entry.FullRef + "): UE2 slot count "
                + entry.Slots.Count + " != Unity submesh count " + subMeshCount
                + " and renderer material array does not match subMeshCount");
        }

        var byMaterialName = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var ambiguous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < entry.Slots.Count; i++)
        {
            string slotMat = entry.Slots[i].MaterialName;
            if (string.IsNullOrEmpty(slotMat))
                continue;
            if (ambiguous.Contains(slotMat))
                continue;
            if (byMaterialName.TryGetValue(slotMat, out bool existing))
            {
                if (existing != entry.Slots[i].EnableCollision)
                {
                    byMaterialName.Remove(slotMat);
                    ambiguous.Add(slotMat);
                }
            }
            else
            {
                byMaterialName[slotMat] = entry.Slots[i].EnableCollision;
            }
        }

        for (int i = 0; i < subMeshCount; i++)
        {
            Material mat = materials[i];
            if (mat == null)
            {
                throw new InvalidDataException(
                    "[StaticMeshCollider] " + ownerId + " (" + entry.FullRef + "): submesh " + i
                    + " has null material (cannot match UE2 slot)");
            }
            string baseName = L2TwoSidedMaterials.BaseName(mat.name);
            if (ambiguous.Contains(baseName))
            {
                throw new InvalidDataException(
                    "[StaticMeshCollider] " + ownerId + " (" + entry.FullRef + "): submesh " + i
                    + " material '" + baseName + "' has conflicting EnableCollision values across UE2 slots");
            }
            if (!byMaterialName.TryGetValue(baseName, out bool slotEnabled))
            {
                throw new InvalidDataException(
                    "[StaticMeshCollider] " + ownerId + " (" + entry.FullRef + "): submesh " + i
                    + " material '" + baseName + "' not found in UE2 Materials slots ("
                    + entry.Slots.Count + " UE2 slots vs " + subMeshCount + " Unity submeshes)");
            }
            enabled[i] = slotEnabled;
        }
        return enabled;
    }
}
