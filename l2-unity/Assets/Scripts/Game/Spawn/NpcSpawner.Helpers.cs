using UnityEngine;

public sealed partial class NpcSpawner
{
    public Entity Spawn(NpcSpawnRequest request, IWorldSpawnRegistration world)
    {
        if (request == null || world == null)
            return null;

        EntityIdentity identity = request.Identity;
        // Mesh-first spawn snap (WorldPlacement NpcSpawn) + delayed resnap — outdoor Folks sank when
        // client geodata Y sat below the visual mesh; DE caves stay on the upper deck via highest-hit.

        GameObject npcGo = EntitySpawnShared.AcquireNpcGameObject(_pool, request.Prefab, identity);
        if (npcGo == null)
            return null;

        EntitySpawnShared.ApplyNpcSpawnSkinMaterials(npcGo, identity.NpcId, request.Npcgrp);

        npcGo.transform.SetParent(world.NpcsContainer);
        NpcEntity npc = EntitySpawnShared.EnsureNpcEntity(npcGo);
        if (npc == null)
        {
            FineageObjectDestroy.Destroy(npcGo);
            return null;
        }
        npc.NpcData = new NpcData(request.NpcName, request.Npcgrp);
        EntitySpawnShared.ApplyNpcIdentity(npc, request);
        EntitySpawnShared.ApplyNpcCollisionVisualScale(npcGo, request.Npcgrp);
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
            () => animationController = InitNpc(npc, request.Npcgrp, npcGo, world),
            entity =>
            {
                EntitySpawnShared.RegisterAnimation(world, entity.Identity.Id, animationController, entity);
                PetSummonRise.TryBegin(entity);
                _deco.Start(entity);
                if (_appearFade != null && !entity.IsDead())
                    _appearFade.Begin(entity);
            },
            world.RegisterNpc);
    }

    private static NetworkAnimationController InitNpc(
        Entity npc,
        Npcgrp npcgrp,
        GameObject npcGo,
        IWorldSpawnRegistration world)
    {
        NetworkAnimationController animationController =
            EntitySpawnShared.RequireAnimation<NetworkAnimationController>("NpcSpawner", EntitySpawnShared.NpcSubject(npc, npcgrp), npcGo);
        EntitySpawnShared.BindPawnAnimationManager(
            animationController,
            EntitySpawnShared.ResolveSpawnAnimations(world),
            npc.Identity.Id);
        EntitySpawnShared.InitializeNpcAnimation(animationController);
        EntitySpawnShared.LogStriderAppear("spawn", npc);
        EntitySpawnShared.BindGearAndAnimation(npc, npcGo, animationController);
        EntitySpawnShared.ApplyNpcMoveSpeeds(npc, false);

        if (npc.name.Equals("Leandro") || npc.name.Equals("Remy"))
        {
            IGravity gravity = GravityNpcPacketServices.Gravity;
            if (gravity != null)
                gravity.AddGravity(npc.Identity.Id, new GravityData(npc));
        }

        return animationController;
    }
}
