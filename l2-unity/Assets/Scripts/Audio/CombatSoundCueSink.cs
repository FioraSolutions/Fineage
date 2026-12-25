using UnityEngine;

/// <summary>
/// The one terminal of the combat pipeline: turns a <see cref="CombatSoundCue"/> into the sound it names, through
/// <see cref="CharacterCombatAudioDispatch"/>. Which weapon, armor, bank or npc sound is chosen lives in
/// <see cref="CombatHitSoundResolver"/> and the ChrSound / MonSound tables, never in animation states.
/// </summary>
public sealed class CombatSoundCueSink : ICombatSoundSink
{
    public bool Play(CombatSoundCue cue)
    {
        bool played = Dispatch(cue);
        if (CombatTrace.Enabled)
        {
            CombatTrace.Write("snd.cue",
                "kind=" + cue.Kind + " emitter=" + cue.EmitterId + " atk=" + cue.AttackerId + " tgt=" + cue.TargetId +
                " crit=" + cue.Flags.Crit + " shield=" + cue.Flags.Shield + " ss=" + cue.Flags.Soulshot +
                (string.IsNullOrEmpty(cue.Sequence) ? "" : " seq=" + cue.Sequence) + " played=" + played);
        }

        if (CombatDiag.Enabled && cue.Attacker is Entity atk && CombatDiagHooks.IsMeleeEntity(atk) &&
            IsMeleeSwingCue(cue.Kind))
        {
            CombatDiagHooks.OnHitFeedback(
                atk,
                cue.TargetId,
                soulshotFx: cue.Flags.Soulshot,
                impactFx: cue.Kind is CombatCueKind.Impact or CombatCueKind.ImpactCrit or CombatCueKind.ShieldBlock,
                cueKind: cue.Kind.ToString());
        }

        return played;
    }

    static bool IsMeleeSwingCue(CombatCueKind kind) =>
        kind == CombatCueKind.SwingWhoosh
        || kind == CombatCueKind.SwingShing
        || kind == CombatCueKind.AttackerVoice
        || kind == CombatCueKind.Impact
        || kind == CombatCueKind.ImpactCrit
        || kind == CombatCueKind.ShieldBlock
        || kind == CombatCueKind.Miss;

    static bool Dispatch(CombatSoundCue cue)
    {
        switch (cue.Kind)
        {
            case CombatCueKind.SwingWhoosh:
            case CombatCueKind.SwingShing:
                return PlayWeaponToken(cue);
            case CombatCueKind.AttackerVoice:
                return PlayAttackVoice(cue);
            case CombatCueKind.Impact:
            case CombatCueKind.ImpactCrit:
            case CombatCueKind.ShieldBlock:
                return PlayImpact(cue);
            case CombatCueKind.TargetDamageVoice:
                return PlayDamageVoice(cue.Target as Entity);
            case CombatCueKind.DeathVoice:
                return PlayDeathVoice(cue.Emitter as Entity);
            case CombatCueKind.Miss:
                // The shipped sound tables have no miss/evade wave. The cue is here so one is added in this place.
                return false;
            default:
                return false;
        }
    }

    static bool PlayWeaponToken(CombatSoundCue cue)
    {
        Entity entity = cue.Emitter as Entity;
        if (entity == null)
            return false;
        int weaponId = CombatHitSoundResolver.ResolveAttackerWeaponItemId(entity);
        string token = cue.Kind == CombatCueKind.SwingWhoosh
            ? CombatHitSoundResolver.ResolveWeaponSwingToken(weaponId)
            : CombatHitSoundResolver.ResolveWeaponShingToken(weaponId);
        if (string.IsNullOrEmpty(token))
            return false;
        return CharacterCombatAudioDispatch.PlayItemSoundToken(token, entity.transform.position, cue.EmitterId);
    }

    static bool PlayImpact(CombatSoundCue cue)
    {
        Entity target = cue.Target as Entity;
        if (target == null)
            return false;
        return CharacterCombatAudioDispatch.PlayHitImpact(
            cue.Kind == CombatCueKind.ImpactCrit,
            target.transform.position,
            cue.TargetId,
            cue.Attacker as Entity,
            target,
            shieldBlock: cue.Kind == CombatCueKind.ShieldBlock);
    }

    static readonly System.Collections.Generic.HashSet<string> LoggedUnknownVoiceSource =
        new System.Collections.Generic.HashSet<string>();

    static Npcgrp TryGetNpcgrp(Entity entity)
    {
        if (entity is NpcEntity npc && npc.NpcData != null && npc.NpcData.Npcgrp != null)
            return npc.NpcData.Npcgrp;
        if (entity is MonsterEntity monster && monster.NpcData != null && monster.NpcData.Npcgrp != null)
            return monster.NpcData.Npcgrp;
        if (entity != null && entity.Identity != null && entity.Identity.NpcId > 0 && TablePacketServices.NpcGrps != null)
            return TablePacketServices.NpcGrps.GetNpcgrp(entity.Identity.NpcId);
        return null;
    }

    static void LogUnknownVoiceSourceOnce(Entity entity, NpcVoiceSource source, string context)
    {
        int id = CombatPipelineRuntime.IdOf(entity);
        string key = id + "|" + context + "|" + (source.RawToken ?? "<missing>");
        if (!LoggedUnknownVoiceSource.Add(key))
            return;
        Debug.LogError("[CombatAudio] unknown or missing damage_sound voice source context=" + context
            + " id=" + id
            + " type=" + (entity != null ? entity.GetType().Name : "null")
            + " missingField=" + source.MissingField
            + " token=\"" + (source.RawToken ?? "") + "\"");
    }

    static bool PlayNpcOrMonsterVoice(Entity entity, Npcgrp grp, CharacterSoundEvent chrEvent, MonsterSoundEvent monEvent, string context)
    {
        NpcVoiceSource source = NpcVoiceSourceResolver.Resolve(grp);
        switch (source.Kind)
        {
            case NpcVoiceSourceKind.ChrSound:
                return CharacterCombatAudioDispatch.PlayCharacterBank(
                    source.ChrSoundBank,
                    chrEvent,
                    entity.transform.position,
                    CombatPipelineRuntime.IdOf(entity));
            case NpcVoiceSourceKind.MonSound:
                return MonsterCombatSound.Play(monEvent, entity, source.MonSoundNpcName);
            case NpcVoiceSourceKind.None:
                return false;
            default:
                LogUnknownVoiceSourceOnce(entity, source, context);
                return false;
        }
    }

    static bool PlayDamageVoice(Entity target)
    {
        if (target == null)
            return false;
        if (!(target is PlayerEntity) && !(target is UserEntity))
        {
            Npcgrp grp = TryGetNpcgrp(target);
            if (grp != null)
                return PlayNpcOrMonsterVoice(target, grp, CharacterSoundEvent.Dmg, MonsterSoundEvent.Dmg, "damage");
            if (target is MonsterEntity)
                return MonsterCombatSound.Play(MonsterSoundEvent.Dmg, target);
        }

        return PlayPawnVoice(target, CharacterSoundEvent.Dmg);
    }

    static bool PlayDeathVoice(Entity entity)
    {
        if (entity == null)
            return false;
        if (!(entity is PlayerEntity) && !(entity is UserEntity))
        {
            Npcgrp grp = TryGetNpcgrp(entity);
            if (grp != null)
                return PlayNpcOrMonsterVoice(entity, grp, CharacterSoundEvent.Death, MonsterSoundEvent.Death, "death");
            if (entity is MonsterEntity)
                return MonsterCombatSound.Play(MonsterSoundEvent.Death, entity);
        }

        if (PlayPawnVoice(entity, CharacterSoundEvent.Death))
            return true;
        // No CharacterAnimationAudioHandler on the pawn: say so. Playing another race's wave here would put the wrong
        // voice on the corpse (it used to substitute CharacterRaceSound.Default).
        Debug.LogError("[CombatAudio] death voice not played: pawn has no CharacterAnimationAudioHandler id="
            + CombatPipelineRuntime.IdOf(entity) + " raceId=" + entity.RaceId + " prefab=" + entity.name);
        return false;
    }

    /// <summary>
    /// AnimNotify_AttackVoice: the wave is the pawn's ChrSound attack voice, the Radius / Volume are the notify row's
    /// (anim-sequence-notifies.tsv). A row without them is a data error, reported with its sequence.
    /// </summary>
    static bool PlayAttackVoice(CombatSoundCue cue)
    {
        Entity entity = cue.Emitter as Entity;
        if (entity == null)
            return false;
        if (!Ue2SoundAudibility.HasRadius(cue.NotifyRadiusUu)
            || !AnimNotifySoundResolver.TryVolumeScale(cue.NotifyVolumeRaw, out float volumeScale))
        {
            Debug.LogError("[CombatAudio] AnimNotify_AttackVoice row without Radius/Volume sequence=" + cue.Sequence
                + " radius=" + cue.NotifyRadiusUu + " volume=" + cue.NotifyVolumeRaw + " emitterId=" + cue.EmitterId
                + " table=StreamingAssets/Data/Meta/AnimNotifies/anim-sequence-notifies.tsv");
            return false;
        }

        CharacterAnimationAudioHandler handler =
            entity.GetComponentInChildren<CharacterAnimationAudioHandler>(true);
        if (handler == null)
            return false;
        return handler.PlaySound(
            AttackVoiceSelector.Resolve(cue.Sequence, cue.Flags.Soulshot), cue.NotifyRadiusUu, volumeScale);
    }

    static bool PlayPawnVoice(Entity entity, CharacterSoundEvent soundEvent)
    {
        if (entity == null)
            return false;
        CharacterAnimationAudioHandler handler =
            entity.GetComponentInChildren<CharacterAnimationAudioHandler>(true);
        if (handler == null)
            return false;
        return handler.PlaySound(soundEvent);
    }
}
