using UnityEngine;

/// <summary>
/// Disables upright <see cref="CharacterController"/> capsules on landed corpses so they do not block
/// movement, nameplate LOS, or picks meant for live mobs behind them (#3048).
/// Pick volumes stay on <c>EntityClick</c>; gameplay CC is re-enabled on revive and spawn.
/// </summary>
public static class NpcCorpseCharacterControllerLifeSync
{
    /// <summary>
    /// Call when the death clip has reached its held floor pose (or the spawn was already a corpse).
    /// </summary>
    public static void OnCorpseLanded(Entity entity)
    {
        if (entity == null || !entity.GetDead())
            return;
        if (!AppliesTo(entity))
            return;

        CharacterController cc = GetCharacterController(entity);
        if (cc == null)
            return;

        if (!cc.enabled)
            return;

        cc.enabled = false;
    }

    public static void RestoreLivingCollision(Entity entity)
    {
        if (entity == null || entity.GetDead())
            return;
        if (!AppliesTo(entity))
            return;

        Npcgrp grp = ResolveNpcgrp(entity);
        if (grp == null)
            return;

        GameObject pawnRoot = NpcPickVolumeLifeSync.ResolvePawnRootForEntity(entity);
        if (pawnRoot == null)
            return;

        CharacterController cc = GetCharacterController(entity);
        if (cc == null)
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "[NpcCorpseCollision] npc id="
                + (entity.Identity != null ? entity.Identity.NpcId : 0)
                + " model="
                + pawnRoot.name
                + ": no CharacterController to restore for living pawn");
            return;
        }

        EntitySpawnShared.ApplyNpcCollisionVisualScale(pawnRoot, grp);
        cc.enabled = true;
    }

    static bool AppliesTo(Entity entity) =>
        entity is MonsterEntity || entity is NpcEntity;

    static CharacterController GetCharacterController(Entity entity)
    {
        if (entity is MonsterEntity monster)
            return monster.GetCharacterController();
        if (entity is NpcEntity npc)
            return npc.GetCharacterController();

        return entity != null ? entity.GetComponent<CharacterController>() : null;
    }

    static Npcgrp ResolveNpcgrp(Entity entity)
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