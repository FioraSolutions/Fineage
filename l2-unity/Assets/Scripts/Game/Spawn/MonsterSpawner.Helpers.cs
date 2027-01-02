using UnityEngine;

public sealed partial class MonsterSpawner
{
    public void UpdateInfo(Entity entity, NpcInfoDto npcInfo)
    {
        if (entity == null || !(entity is MonsterEntity))
            return;

        MonsterEntity monster = (MonsterEntity)entity;
        monster.UpdateNpcPAtkSpd((int)npcInfo.Stats.PAtkRealSpeed);
        monster.UpdateNpcRunningSpd(npcInfo.Stats.RunRealSpeed);
        monster.UpdateNpcWalkSpd(npcInfo.Stats.WalkRealSpeed);
        monster.Running = npcInfo.Identity.IsRunning;
        MovementGaitApply.EnsureUnityLocomotionSpeedsFromReal(monster);
        if (npcInfo.Appearance != null)
        {
            if (monster.Appearance == null)
                monster.Appearance = new Appearance();
            monster.Appearance.AbnormalVisualEffectMask = npcInfo.Appearance.AbnormalVisualEffectMask;
            EntityAbnormalPresenceWire.ApplyAppearanceMask(monster);
        }
        // CharInfoSpeedLog.LogNpcPacket(monster, "OnNpcInfo update");
    }

    private static NetworkAnimationController InitMonster(
        Entity npc,
        Npcgrp npcgrp,
        GameObject npcGo,
        IGravity gravity,
        IWorldSpawnRegistration world)
    {
        NetworkAnimationController animationController =
            EntitySpawnShared.RequireAnimation<NetworkAnimationController>("MonsterSpawner", EntitySpawnShared.NpcSubject(npc, npcgrp), npcGo);
        EntitySpawnShared.BindPawnAnimationManager(
            animationController,
            EntitySpawnShared.ResolveSpawnAnimations(world),
            npc.Identity.Id);
        EntitySpawnShared.InitializeNpcAnimation(animationController);
        EntitySpawnShared.LogStriderAppear("spawn", npc);
        EntitySpawnShared.BindGearAndAnimation(npc, npcGo, animationController);
        EntitySpawnShared.ApplyNpcMoveSpeeds(npc, true);

        if (gravity != null)
            gravity.AddGravity(npc.Identity.Id, new GravityData(npc));

        return animationController;
    }
}
