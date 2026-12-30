using UnityEngine;

/// <summary>
/// Keeps NPC/monster <c>click_area</c> pick volumes aligned with <see cref="Entity.IsDead"/> (#3048).
/// </summary>
public static class NpcPickVolumeLifeSync
{
    public static void SyncForEntity(Entity entity)
    {
        if (entity == null)
            return;

        Npcgrp grp = ResolveNpcgrp(entity);
        if (grp == null)
            return;

        GameObject pawnRoot = entity.gameObject;
        if (entity.IsDead())
            EntitySpawnShared.ApplyNpcCorpsePickVolume(pawnRoot, entity, grp);
        else
            EntitySpawnShared.ApplyNpcPickVolume(pawnRoot, entity, grp);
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