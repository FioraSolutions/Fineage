using System;
using UnityEngine;

public static partial class EntitySpawnShared
{
    /// <summary>
    /// Pick volume SoT for every NPC/monster, flying ones included (#2310).
    ///
    /// Retail Interlude picks an actor by tracing the mouse ray against the actor's collision cylinder:
    /// radius CollisionRadius, half-height CollisionHeight, centered on the pawn Location, which ground settle
    /// puts CollisionHeight above the floor (see MovementData ground settle). The pawn root in Fineage is that
    /// floor point, so the cylinder spans y = 0 .. 2 * CollisionHeight in root space. The values come from the
    /// npcgrp row (collision_radius / collision_height, stored in meters) and, when the row has none, from the
    /// actor class defaultproperties (<see cref="NpcClassCollisionDefaults"/>). Flying mobs carry their hover in
    /// the animation (Festering Bat Bip01 sits ~0.73..0.88 m up in ao_Wait, bind pose 0.31 m), so the imported
    /// click_area fitted to the bind-pose mesh / CharacterController (bat: 0.62 x 0.42 x 0.30 m at y 0.15)
    /// stayed under the visible body.
    ///
    /// The imported click_area keeps its own shape, so it is replaced by one trigger box equal to the cylinder
    /// bounds, on the EntityClick layer. Missing collision data throws naming the npc id.
    /// </summary>
    public static void ApplyNpcPickVolume(GameObject go, Entity npc, Npcgrp npcgrp)
    {
        if (go == null)
            return;

        int npcId = npc != null && npc.Identity != null ? npc.Identity.NpcId : (npcgrp != null ? npcgrp.NpcId : 0);
        float radius;
        float halfHeight;
        ResolveNpcCollisionCylinder(npcId, npcgrp, out radius, out halfHeight);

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

        // Collider size is in click_area local units; keep the world size equal to the cylinder whatever the
        // root scale is (ApplyNpcCollisionVisualScale may rescale structure meshes).
        Vector3 lossy = area.lossyScale;
        box.size = new Vector3(
            SafeDiv(2f * radius, lossy.x),
            SafeDiv(2f * halfHeight, lossy.y),
            SafeDiv(2f * radius, lossy.z));
        box.center = new Vector3(0f, SafeDiv(halfHeight, lossy.y), 0f);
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
}
