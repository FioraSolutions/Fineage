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

        GameObject pawnRoot = ResolvePawnRootWithClickArea(entity);
        if (pawnRoot == null)
            return;
        if (entity.IsDead())
            EntitySpawnShared.ApplyNpcCorpsePickVolume(pawnRoot, entity, grp);
        else
            EntitySpawnShared.ApplyNpcPickVolume(pawnRoot, entity, grp);
    }

    static GameObject ResolvePawnRootWithClickArea(Entity entity)
    {
        if (entity == null)
            return null;
        Transform t = entity.transform;
        while (t != null)
        {
            if (t.Find(EntitySpawnShared.ClickAreaName) != null)
                return t.gameObject;
            t = t.parent;
        }

        return entity.gameObject;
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