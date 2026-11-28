using UnityEngine;

public partial class CharacterAnimationAudioHandler
{
    protected void TryBindChrSoundBankFromEntity()
    {
        if (TryBindChrSoundBank())
            return;

        NpcEntity npc = GetComponent<NpcEntity>();
        Npcgrp grp = npc != null && npc.NpcData != null ? npc.NpcData.Npcgrp : null;
        if (grp == null)
            return;

        if (NpcChrSoundBankResolver.TryResolveFromDamageSounds(grp.DamageSounds, out string bank))
            _chrSoundBank = NpcChrSoundBankResolver.MapDamageBankToFmodBank(bank);
    }

    /// <summary>
    /// [agent 1] A player body (PlayerEntity / UserEntity) has no npcgrp damage_sound and no per-prefab race; its
    /// voice bank is the race of its anim mesh set (<see cref="Entity.RaceId"/>).
    /// </summary>
    protected void TryBindRaceFromPlayerEntity()
    {
        Entity entity = GetComponentInParent<Entity>();
        if (!(entity is PlayerEntity) && !(entity is UserEntity))
            return;
        if (CharacterRaceSoundParser.TryFromAnimation(entity.RaceId, out CharacterRaceSound race))
            _race = race;
    }

    void LogUnresolvedChrSound(CharacterSoundEvent soundEvent)
    {
        Entity entity = GetComponentInParent<Entity>();
        int npcId = entity != null && entity.Identity != null ? entity.Identity.Id : 0;
        if (!LogMissingChrSoundOnce(npcId, "damage_sound"))
            return;

        FineageLog.Error(
            FineageLogCategory.World,
            "AudioService: entity id=" + npcId + " type=" + (entity != null ? entity.GetType().Name : "null")
            + " ChrSound bank unresolved for " + soundEvent
            + " (no ChrSound.* in npcgrp damage_sound and no player race for RaceId="
            + (entity != null ? entity.RaceId.ToString() : "?") + ")");
    }
}