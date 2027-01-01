using UnityEngine;

public sealed partial class MonsterSpawner
{
    public MonsterSpawner(ObjectPoolManager pool, NpcDecoService deco, GravityNpc gravity = null)
    {
        _pool = pool;
        _deco = deco;
        _gravity = gravity;
    }

    public Entity Spawn(NpcSpawnRequest request, IWorldSpawnRegistration world)
    {
        if (request == null || world == null)
            return null;

        EntityIdentity identity = request.Identity;
        // Height SoT lives in AcquireNpcGameObject → WorldPlacement (#930).
        GameObject npcGo = EntitySpawnShared.AcquireNpcGameObject(_pool, request.Prefab, identity);
        if (npcGo == null)
            return null;

        EntitySpawnShared.ApplyNpcSpawnSkinMaterials(npcGo, identity.NpcId, request.Npcgrp);

        npcGo.transform.SetParent(world.MonstersContainer);
        MonsterEntity npc = EntitySpawnShared.FindOnPrefab<MonsterEntity>(npcGo);
        if (npc == null)
        {
            // Debug.LogError(
                // "MonsterSpawner: MonsterEntity missing on " + npcGo.name +
                // " prefab=" + (request.Prefab != null ? request.Prefab.name : "null") +
                // " npcId=" + identity.NpcId);
            FineageObjectDestroy.Destroy(npcGo);
            return null;
        }
        npc.NpcData = new NpcData(request.NpcName, request.Npcgrp);
        EntitySpawnShared.ApplyNpcIdentity(npc, request);
        EntitySpawnShared.ApplyNpcClassDrawScale(npcGo, request.Npcgrp);
        EntitySpawnShared.ApplyNpcPickVolume(npcGo, npc, request.Npcgrp);
        EntitySpawnShared.ResetNpcRuntimeForSpawn(npc);

        npcGo.transform.name = request.Prefab != null
            ? request.Prefab.name + "_" + identity.Name
            : identity.Name;
        EntitySpawnShared.SanitizeCharacterControllerStepOffset(npcGo);
        EntitySpawnShared.DisableLegacyPositionSync(npcGo);

        NetworkAnimationController animationController = null;
        return EntitySpawnShared.FinalizeNpcSpawnAfterInit(
            npcGo,
            identity,
            npc,
            () => animationController = InitMonster(npc, request.Npcgrp, npcGo, _gravity, world),
            entity =>
            {
                EntitySpawnShared.RegisterAnimation(world, entity.Identity.Id, animationController, entity);
                PetSummonRise.TryBegin(entity);
                _deco.Start(entity);
                // CharInfoSpeedLog.LogNpcPacket(npc, "OnNpcInfo spawn");
            },
            world.RegisterNpc);
    }
}
