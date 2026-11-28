using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class CharacterAnimationAudioHandler : BaseAnimationAudioHandler
{
    [SerializeField] protected CharacterRaceSound _race;
    [SerializeField] protected SurfaceDetector _surfaceDetector;

    protected override void Initialize() {
        base.Initialize();
        _surfaceDetector = GetComponent<SurfaceDetector>();
    }

    /// <summary>
    /// Code-driven pawn voice (Dmg, Death, social idles). Those are native PlaySound calls in the original client
    /// with no readable radius; they keep <see cref="Ue2SoundAudibility.PawnVoiceRadiusUu"/>. Clip-driven attack
    /// voices pass the notify row's own radius / volume through the overload below.
    /// </summary>
    public bool PlaySound(CharacterSoundEvent soundEvent) =>
        PlaySound(soundEvent, Ue2SoundAudibility.PawnVoiceRadiusUu, 1f);

    public bool PlaySound(CharacterSoundEvent soundEvent, float radiusUu, float volumeScale) {
        if (soundEvent == CharacterSoundEvent.Step) {
            PlayStepSound();
            return true;
        }

        int entityId = ResolveEntityId();

        if (!AudioWorldGate.ShouldPlayWorldSound(entityId, transform.position))
            return false;

        // [agent 1] Ambient NPC voices (Admiration, Yawn, …) must not fail open when the
        // entity cannot be resolved: that skipped NpcVoicePlaybackGate and played through Combat.
        if (IsNpcAmbientVoice(soundEvent) && entityId == 0)
            return false;

        if (TryGateNpcVoice(soundEvent, entityId))
            return false;
        if (!TryBindChrSoundBank())
            TryBindChrSoundBankFromEntity();

        if (!string.IsNullOrEmpty(_chrSoundBank))
        {
            return CharacterCombatAudioDispatch.PlayCharacterBank(
                _chrSoundBank, soundEvent, transform.position, entityId, radiusUu, volumeScale);
        }

        if (_race == CharacterRaceSound.Default)
            TryBindRaceFromPlayerEntity();
        if (_race == CharacterRaceSound.Default)
        {
            LogUnresolvedChrSound(soundEvent);
            return false;
        }

        return CharacterCombatAudioDispatch.PlayCharacterRace(
            soundEvent, _race, transform.position, entityId, radiusUu, volumeScale);
    }

    int ResolveEntityId()
    {
        // [agent 1] The handler often lives on a child mesh. GetComponent only saw the child,
        // so entityId was 0, the NPC voice gate was skipped, and Combat traces logged owner=0.
        Entity entity = GetComponentInParent<Entity>();
        return entity != null && entity.Identity != null ? entity.Identity.Id : 0;
    }

    bool TryGateNpcVoice(CharacterSoundEvent soundEvent, int entityId)
    {
        if (entityId == 0 || !IsNpcAmbientVoice(soundEvent))
            return false;

        NpcVoicePriority priority = soundEvent switch
        {
            CharacterSoundEvent.Admiration => NpcVoicePriority.SocialIdle,
            CharacterSoundEvent.Yawn => NpcVoicePriority.SocialIdle,
            CharacterSoundEvent.Agree => NpcVoicePriority.Targeted,
            _ => NpcVoicePriority.IdleAmbient,
        };

        if (VisibilityPacketServices.ShouldPlayNpcVoice(entityId, priority))
            return false;

        return true;
    }

    static bool IsNpcAmbientVoice(CharacterSoundEvent soundEvent)
    {
        return soundEvent == CharacterSoundEvent.Yawn
            || soundEvent == CharacterSoundEvent.Admiration
            || soundEvent == CharacterSoundEvent.Agree
            || soundEvent == CharacterSoundEvent.Wait
            || soundEvent == CharacterSoundEvent.Breath;
    }

    public void PlaySoundFromAnimationClip(int type) {
        CharacterSoundEvent soundEvent = (CharacterSoundEvent)type;
        PlaySound(soundEvent);
    }

    private void PlayStepSound() {
        AudioManager audio = RequiredAudioServices.RequireAudio(nameof(CharacterAnimationAudioHandler));
        if (audio == null)
            return;
        if (_surfaceDetector != null)
        {
            string currentSurface = _surfaceDetector.GetSurfaceTag();
            audio.PlayStepSound(currentSurface, transform.position, false);
        }
    }
}
