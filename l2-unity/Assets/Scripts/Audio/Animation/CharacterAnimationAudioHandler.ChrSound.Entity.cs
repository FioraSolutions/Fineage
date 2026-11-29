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
    /// [agent 1] A player body (PlayerEntity / UserEntity) has no npcgrp damage_sound; its voice bank is the race of
    /// its anim mesh set (<see cref="Entity.RaceId"/>). That is the only source: the <c>_race</c> serialized on the
    /// prefab is a template leftover (MMagic_anim_user.prefab carried 4 = FDElf, so a male human mage swung with a
    /// dark-elf female voice) and is never trusted for a player. An unmapped RaceId clears <c>_race</c>, so the
    /// caller reports it instead of speaking with someone else's voice.
    /// </summary>
    protected void TryBindRaceFromPlayerEntity()
    {
        Entity entity = GetComponentInParent<Entity>();
        if (!(entity is PlayerEntity) && !(entity is UserEntity))
            return;
        _race = CharacterRaceSoundParser.TryFromAnimation(entity.RaceId, out CharacterRaceSound race)
            ? race
            : CharacterRaceSound.Default;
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