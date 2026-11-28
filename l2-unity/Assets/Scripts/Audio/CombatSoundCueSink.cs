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

        return played;
    }

    static bool Dispatch(CombatSoundCue cue)
    {
        switch (cue.Kind)
        {
            case CombatCueKind.SwingWhoosh:
            case CombatCueKind.SwingShing:
                return PlayWeaponToken(cue);
            case CombatCueKind.AttackerVoice:
                return PlayPawnVoice(
                    cue.Emitter as Entity,
                    AttackVoiceSelector.Resolve(cue.Sequence, cue.Flags.Soulshot));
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

    static bool PlayDamageVoice(Entity target)
    {
        if (target == null)
            return false;
        if (target is MonsterEntity)
            return MonsterCombatSound.Play(MonsterSoundEvent.Dmg, target);
        return PlayPawnVoice(target, CharacterSoundEvent.Dmg);
    }

    static bool PlayDeathVoice(Entity entity)
    {
        if (entity == null)
            return false;
        if (PlayPawnVoice(entity, CharacterSoundEvent.Death))
            return true;
        CharacterCombatAudioDispatch.PlayCharacterRace(
            CharacterSoundEvent.Death,
            CharacterRaceSound.Default,
            entity.transform.position,
            CombatPipelineRuntime.IdOf(entity));
        return false;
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
