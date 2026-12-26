using System;
using UnityEngine;

/// <summary>
/// The one source of a pawn's retail Interlude collision cylinder for skill VFX placement.
///
/// Retail: CollisionHeight is the cylinder HALF-height, the pawn Location is the cylinder center, and the pawn root in
/// Fineage is the feet, so the retail center is CollisionHeight above the feet. The CharacterController is only a
/// physics copy: BindCharacterController gives the local player height = CollisionHeight (half the retail cylinder),
/// so its center sits at about half the retail height. Effect placement therefore never reads the controller.
///
/// Units: player Appearance stores CollisionHeight/CollisionRadius in UU (UserInfo/CharInfo, class template);
/// NPC Appearance stores the npcgrp values in meters, and an npcgrp row without them falls back to the actor class
/// defaults through EntitySpawnShared.ResolveNpcCollisionCylinder. All conversions happen here; callers get meters.
/// Returned sizes are retail world meters: the NPC pick volume treats npcgrp collision as world size regardless of the
/// root scale, so the root scale is not applied again.
/// </summary>
public static class RetailPawnCylinder
{
    public static bool TryGet(Entity entity, Transform root, out float radiusMeters, out float halfHeightMeters, out string failure)
    {
        radiusMeters = 0f;
        halfHeightMeters = 0f;
        failure = null;

        if (entity == null && root != null)
            entity = root.GetComponent<Entity>() ?? root.GetComponentInParent<Entity>();
        if (entity == null)
        {
            failure = "no Entity on " + (root != null ? root.name : "<null root>");
            return false;
        }

        Appearance appearance = entity.Appearance;
        if (IsPlayer(entity))
        {
            bool hasHeight = appearance != null && appearance.CollisionHeight > 0.0001f;
            bool hasRadius = appearance != null && appearance.CollisionRadius > 0.0001f;
            if (hasHeight && hasRadius)
            {
                halfHeightMeters = L2NameplateAnchor.CollisionHeightToUnityMeters(appearance.CollisionHeight);
                radiusMeters = PlayerPawnCollisionApply.CollisionRadiusToUnityMeters(appearance.CollisionRadius);
                return true;
            }

            // Player with missing packet collision: the Mobius class template (player-class-collision.tsv) fills the gap.
            int classId = entity.Identity != null ? entity.Identity.PlayerClass : -1;
            int sex = appearance is PlayerAppearance playerAppearance ? playerAppearance.Sex : 0;
            bool hasTemplate = PlayerClassCollisionTable.TryGet(classId, sex, out float heightUu, out float radiusUu);
            if (hasHeight || hasTemplate)
            {
                halfHeightMeters = hasHeight
                    ? L2NameplateAnchor.CollisionHeightToUnityMeters(appearance.CollisionHeight)
                    : heightUu / L2WorldUnits.UuPerMeter;
                if (hasRadius)
                    radiusMeters = PlayerPawnCollisionApply.CollisionRadiusToUnityMeters(appearance.CollisionRadius);
                else if (hasTemplate)
                    radiusMeters = radiusUu / L2WorldUnits.UuPerMeter;
                else
                    radiusMeters = 0f; // height is known; callers that need the radius check it
                return true;
            }

            failure = "player " + Describe(entity) + " has no collision cylinder in Appearance and no class template row for class_id="
                + classId + " sex=" + sex;
            return false;
        }

        int npcId = entity.Identity != null ? entity.Identity.NpcId : 0;
        Npcgrp npcgrp = null;
        if (npcId > 0 && NpcgrpTable.Instance != null)
            npcgrp = NpcgrpTable.Instance.GetNpcgrp(npcId);

        if (npcgrp != null)
        {
            try
            {
                EntitySpawnShared.ResolveNpcCollisionCylinder(npcId, npcgrp, out radiusMeters, out halfHeightMeters);
                if (radiusMeters > 0f && halfHeightMeters > 0f)
                    return true;
            }
            catch (InvalidOperationException)
            {
                // Reported below together with the Appearance check; never replaced by a guessed size.
            }
        }

        // npcgrp is stored in meters; NPC Appearance carries the same npcgrp values.
        if (appearance != null && appearance.CollisionHeight > 0f && appearance.CollisionRadius > 0f)
        {
            radiusMeters = appearance.CollisionRadius;
            halfHeightMeters = appearance.CollisionHeight;
            return true;
        }

        failure = "npc " + Describe(entity) + " npcId=" + npcId + " has no collision cylinder in npcgrp, class defaults or Appearance";
        return false;
    }

    /// <summary>World position of the retail cylinder center: pawn root (feet) plus the retail half-height along up.</summary>
    public static Vector3 CenterWorld(Transform root, float halfHeightMeters)
    {
        return root.position + root.up * halfHeightMeters;
    }

    static bool IsPlayer(Entity entity)
    {
        if (entity is PlayerEntity || entity is UserEntity)
            return true;
        if (entity.Appearance is PlayerAppearance)
            return true;
        if (entity.Identity != null)
        {
            EntityType type = entity.Identity.EntityType;
            return type == EntityType.Player || type == EntityType.User;
        }

        return false;
    }

    static string Describe(Entity entity)
    {
        string name = entity.Identity != null ? entity.Identity.Name : null;
        int id = entity.Identity != null ? entity.Identity.Id : 0;
        return (string.IsNullOrEmpty(name) ? entity.name : name) + " (id=" + id + ")";
    }
}
