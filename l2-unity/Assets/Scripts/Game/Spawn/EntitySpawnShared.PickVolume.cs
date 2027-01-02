using System;
using UnityEngine;

public static partial class EntitySpawnShared
{
    /// <summary>
    /// Rebuilds <c>click_area</c> after visual grounding and idle sampling so Wait body bounds match
    /// the grounded mesh in world space (#3284). Call once per spawn after
    /// <see cref="NpcSpawnVisualGrounding.TryApply"/>.
    /// </summary>
    public static void RefreshNpcPickVolumeAfterSpawnVisuals(GameObject go, Entity entity)
    {
        if (go == null || entity == null)
            return;

        Npcgrp grp = ResolveNpcgrpForPickVolume(entity);
        if (grp == null)
            return;

        NpcPickVolumeBounds.InvalidateWaitBodyCache(go, grp);
        ApplyNpcPickVolume(go, entity, grp);
    }

    public static void ApplyNpcPickVolume(GameObject go, Entity npc, Npcgrp npcgrp)
    {
        if (go == null)
            return;

        int npcId = NpcIdOf(npc, npcgrp);
        float radius;
        float halfHeight;
        ResolveNpcCollisionCylinder(npcId, npcgrp, out radius, out halfHeight);

        Bounds pickLocal = NpcPickVolumeBounds.ComputePickBoundsLocal(
            go, npcId, npcgrp, radius, halfHeight, out _);
        ApplyNpcPickVolumeLocalBounds(go, pickLocal);
    }

    /// <summary>
    /// Flat corpse pick volume for dead NPC/monsters (#3048). Death-pose bounds come from a hidden cached probe.
    /// </summary>
    public static void ApplyNpcCorpsePickVolume(GameObject go, Entity npc, Npcgrp npcgrp)
    {
        if (go == null)
            return;

        int npcId = NpcIdOf(npc, npcgrp);
        float radius;
        float halfHeight;
        ResolveNpcCollisionCylinder(npcId, npcgrp, out radius, out halfHeight);

        Bounds pickLocal = NpcPickVolumeBounds.ComputeCorpsePickBoundsLocal(
            go, npcId, npcgrp, radius, halfHeight, out _);
        ApplyNpcPickVolumeLocalBounds(go, pickLocal);
    }

    static int NpcIdOf(Entity npc, Npcgrp npcgrp) =>
        npc != null && npc.Identity != null ? npc.Identity.NpcId : (npcgrp != null ? npcgrp.NpcId : 0);

    static void ApplyNpcPickVolumeLocalBounds(GameObject go, Bounds pickLocal)
    {
        int layer = LayerMask.NameToLayer("EntityClick");
        Transform area = FindClickArea(go.transform);
        if (area == null)
        {
            var clickGo = new GameObject(ClickAreaName);
            clickGo.transform.SetParent(go.transform, false);
            area = clickGo.transform;
        }

        if (area.parent != go.transform)
            area.SetParent(go.transform, false);
        area.localPosition = Vector3.zero;
        area.localRotation = Quaternion.identity;
        area.localScale = Vector3.one;
        if (layer >= 0)
            SetLayer(area.gameObject, layer);

        EnsurePickVolumeRoot(area.gameObject);

        Collider[] existing = area.GetComponents<Collider>();
        BoxCollider box = null;
        for (int i = 0; i < existing.Length; i++)
        {
            Collider c = existing[i];
            if (c == null)
                continue;
            if (box == null && c is BoxCollider)
            {
                box = (BoxCollider)c;
                continue;
            }
            c.enabled = false;
        }
        if (box == null)
            box = area.gameObject.AddComponent<BoxCollider>();
        box.enabled = true;
        box.isTrigger = true;

        NpcPickVolumeBounds.ApplyBoxColliderFromRootLocalBounds(box, area, pickLocal);
        Physics.SyncTransforms();
    }

    /// <summary>
    /// Retail collision cylinder of an NPC in meters: npcgrp collision_radius / collision_height when the row has
    /// them, otherwise the actor class defaults. Throws naming the npc id when neither exists.
    /// </summary>
    public static void ResolveNpcCollisionCylinder(int npcId, Npcgrp npcgrp, out float radiusMeters, out float halfHeightMeters)
    {
        if (npcgrp != null && npcgrp.CollisionRadius > 0f && npcgrp.CollisionHeight > 0f)
        {
            radiusMeters = npcgrp.CollisionRadius;
            halfHeightMeters = npcgrp.CollisionHeight;
            return;
        }

        float radiusUu;
        float halfHeightUu;
        if (npcgrp != null && NpcClassCollisionDefaults.TryGet(npcgrp.ClassName, out radiusUu, out halfHeightUu))
        {
            radiusMeters = radiusUu / L2WorldUnits.UuPerMeter;
            halfHeightMeters = halfHeightUu / L2WorldUnits.UuPerMeter;
            return;
        }

        throw new InvalidOperationException(
            "[NpcPickVolume] npc id=" + npcId + " class=" + (npcgrp != null ? npcgrp.ClassName : "<no npcgrp>")
            + ": no collision_radius/collision_height in npcgrp and no Interlude class default, cannot build the pick volume");
    }

    static Npcgrp ResolveNpcgrpForPickVolume(Entity entity)
    {
        if (entity is MonsterEntity monster
            && monster.NpcData != null
            && monster.NpcData.Npcgrp != null)
            return monster.NpcData.Npcgrp;

        if (entity is NpcEntity npc
            && npc.NpcData != null
            && npc.NpcData.Npcgrp != null)
            return npc.NpcData.Npcgrp;

        return null;
    }
}