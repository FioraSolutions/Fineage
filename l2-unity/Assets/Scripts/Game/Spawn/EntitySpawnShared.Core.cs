using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public static partial class EntitySpawnShared
{
    public static bool TryResolveNpc(
        EntityIdentity identity,
        NpcgrpTable npcGrps,
        NpcNameTable npcNames,
        ModelTable models,
        NpcModelStore modelStore,
        out NpcSpawnRequest request)
    {
        request = null;
        if (identity == null)
            return false;

        npcGrps = npcGrps != null ? npcGrps : TablePacketServices.NpcGrps;
        npcNames = npcNames != null ? npcNames : TablePacketServices.NpcNames;
        models = models != null ? models : TablePacketServices.Models;
        modelStore = modelStore != null ? modelStore : ResolveNpcModelStore();

        int visualNpcId = identity.NpcId;
        if (npcGrps.GetNpcgrp(visualNpcId) == null)
            visualNpcId = PetVisuals.VisualNpcId(identity.NpcId);

        Npcgrp npcgrp = npcGrps.GetNpcgrp(visualNpcId);
        NpcName npcName = npcNames.GetNpcName(identity.NpcId);
        if (npcName == null)
            npcName = npcNames.GetNpcName(visualNpcId);
        if (npcName == null || npcgrp == null)
        {
            ReportUnresolved(
                identity,
                "no entry in Npcgrp_Classic.txt / NpcName_Classic-eu.txt");
            return false;
        }

        if (NpcMeshless.IsMeshless(npcgrp.Mesh))
        {
            ReportUnresolved(identity, NpcMeshless.FormatError(npcgrp.ClassName, npcgrp.Mesh));
            return false;
        }

        GameObject prefab = models.GetNpc(npcgrp.Mesh);
        string usedMesh = npcgrp.Mesh;
        bool substituted = false;

        if (prefab == null && IsPrimaryMeshDeferred(npcgrp.Mesh, modelStore))
        {
            // Indexed primary mesh: load async; do not substitute or sync-load a fallback.
        }
        else if (prefab == null)
        {
            bool resolved = IsMonsterMesh(npcgrp.Mesh)
                ? TryResolveFallbackMonsterPrefab(models, modelStore, npcgrp.Mesh, out prefab, out usedMesh)
                : TryResolveFallbackNpcPrefab(models, modelStore, npcgrp.Mesh, out prefab, out usedMesh);
            if (!resolved)
            {
                ReportUnresolved(
                    identity,
                    "mesh '" + npcgrp.Mesh + "': " + ImportedMeshFolders.Describe(npcgrp.Mesh)
                    + " and no indexed fallback mesh resolved");
                return false;
            }

            substituted = !string.Equals(usedMesh, npcgrp.Mesh, System.StringComparison.OrdinalIgnoreCase);
            if (substituted)
                ReportSubstituted(identity.NpcId, npcgrp.Mesh, usedMesh);

            if (prefab == null && !NpcPrefabIndex.TryGetResourcesPath(usedMesh, out _))
            {
                ReportUnresolved(
                    identity,
                    "fallback mesh '" + usedMesh + "' is not in " + NpcPrefabIndex.RelativePath);
                return false;
            }
        }

        ApplySpawnEntityType(identity, npcgrp, prefab);

        request = new NpcSpawnRequest
        {
            Identity = identity,
            Npcgrp = npcgrp,
            NpcName = npcName,
            Prefab = prefab,
            ResolvedMesh = usedMesh
        };
        return true;
    }

    static bool IsPrimaryMeshDeferred(string mesh, NpcModelStore modelStore)
    {
        if (string.IsNullOrEmpty(mesh))
            return false;
        if (modelStore != null && modelStore.IsKnownMiss(mesh))
            return false;
        return NpcPrefabIndex.TryGetResourcesPath(mesh, out _);
    }

    static NpcModelStore ResolveNpcModelStore()
    {
        if (App.GameContainer == null)
            return null;
        try
        {
            return App.GameContainer.Resolve<NpcModelStore>();
        }
        catch
        {
            return null;
        }
    }

    public static void ApplySpawnEntityType(EntityIdentity identity, Npcgrp npcgrp, GameObject prefab)
    {
        EntityType fromPrefab = prefab != null
            ? ResolveEntityType(prefab, npcgrp.ClassName)
            : EntityTypeParser.ParseEntityType(npcgrp.ClassName);
        identity.EntityType = NetNpcSession.IsAttackable(
            identity.Id,
            fromPrefab == EntityType.Monster)
            ? EntityType.Monster
            : EntityType.NPC;
    }

    public static void FinalizeSpawnEntityTypeFromLoadedPrefab(NpcSpawnRequest request)
    {
        if (request == null || request.Identity == null || request.Npcgrp == null)
            return;
        if (request.Prefab == null)
            request.Prefab = TablePacketServices.Models?.GetNpc(request.ResolvedMesh);
        ApplySpawnEntityType(request.Identity, request.Npcgrp, request.Prefab);
    }
}