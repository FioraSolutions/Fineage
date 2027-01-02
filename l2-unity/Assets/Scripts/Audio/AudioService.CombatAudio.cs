using FMOD.Studio;
using FMODUnity;
using UnityEngine;

public partial class AudioService
{
    public void LogCombatAudioError(string detail, int entityId, string chrSoundBankPath, string eventLabel)
    {
        string pathPart = string.IsNullOrEmpty(chrSoundBankPath) ? "" : " event=\"" + chrSoundBankPath + "\"";
        LogAudioError(
            "AudioService: combat sound " + eventLabel + " entityId=" + entityId + " — " + detail + pathPart);
    }

    public bool TryPlayFmodOrResourcesMonster(
        MonsterSoundEvent soundEvent,
        string npcClassName,
        Vector3 position,
        int entityId,
        string fmodPath)
    {
        if (!string.IsNullOrEmpty(fmodPath)
            && PlayFmodEvent(
                fmodPath,
                AudioCategory.Sfx,
                position,
                entityId,
                soundEvent.ToString(),
                innerRadiusUu: Ue2SoundAudibility.MonsterVoiceRadiusUu))
            return true;

        if (!MonsterCombatSound.TryLoadClip(soundEvent, npcClassName, out AudioClip clip) || clip == null)
            return false;

        if (position.sqrMagnitude <= 0.0001f)
        {
            LogCombatAudioError(
                "monster combat clip refused without world position",
                entityId,
                fmodPath,
                soundEvent.ToString());
            return false;
        }

        return PlayClipAt(
            clip, position, AudioCategory.Sfx, MonsterCombatSound.Volume, atListener: false, clip.name,
            innerRadiusUu: Ue2SoundAudibility.MonsterVoiceRadiusUu);
    }

    public bool PlayFmodEvent(
        string eventPath,
        AudioCategory category,
        Vector3? position,
        int entityId,
        string eventLabel,
        float innerRadiusUu = float.NaN,
        float volumeScale = 1f)
    {
        if (_disabled || string.IsNullOrEmpty(eventPath))
            return false;

        if (!TryResolveFmodEvent(eventPath, out EventReference er))
        {
            if (CombatTrace.Enabled)
                CombatTrace.Write("snd.fmod-missing", "event=" + eventPath + " label=" + eventLabel + " owner=" + entityId);
            if (LoggedMissingFmodEvents.Add(eventPath))
            {
                LogCombatAudioError(
                    "missing FMOD event (GUID empty or bank not loaded)",
                    entityId,
                    eventPath,
                    eventLabel);
            }

            return false;
        }

        if (position.HasValue)
        {
            if (!TryEvaluateWorldFmodPlay(
                    position.Value, innerRadiusUu, volumeScale, category, eventPath, "Fmod", eventLabel, entityId,
                    out bool shouldPlay))
                return true;

            if (!shouldPlay)
                return true;

            RuntimeManager.PlayOneShot(er, position.Value);
            return true;
        }

        if (!AudioListenerLifecycle.TryPrepare())
        {
            AudioPlayTrace.Write(
                "refuse", Time.unscaledTime, eventPath, "Fmod", eventLabel, entityId, 0f, 0f, volumeScale, 0,
                "no-listener", category);
            return true;
        }

        RuntimeManager.PlayOneShot(er);
        AudioPlayTrace.Write(
            "play", Time.unscaledTime, eventPath, "Fmod", eventLabel, entityId, 0f, 0f, volumeScale, 0, "fmod-2d",
            category, appliedGain: volumeScale);
        if (CombatTrace.Enabled)
            CombatTrace.Write("snd.fmod", "event=" + eventPath + " label=" + eventLabel + " owner=" + entityId +
                " sinceDieMs=" + CombatTrace.SinceDieMs(entityId));
        return true;
    }

    bool TryEvaluateWorldFmodPlay(
        Vector3 worldPos,
        float innerRadiusUu,
        float volumeScale,
        AudioCategory category,
        string clipId,
        string source,
        string ownerName,
        int ownerId,
        out bool shouldPlay)
    {
        shouldPlay = false;
        if (!Ue2SoundAudibility.HasRadius(innerRadiusUu))
        {
            LogAudioErrorOnce("radius:fmod:" + (clipId ?? ""), Ue2SoundAudibility.FormatMissingRadius(clipId));
            AudioPlayTrace.Write(
                "refuse", Time.unscaledTime, clipId, source, ownerName, ownerId, 0f, innerRadiusUu, volumeScale, 0,
                "missing-radius", category);
            return true;
        }

        if (!TryDistanceToListener(worldPos, out float distance))
        {
            LogAudioErrorOnce("listener", "AudioService: no listener for 3D FMOD \"" + (clipId ?? "") + "\".");
            AudioPlayTrace.Write(
                "refuse", Time.unscaledTime, clipId, source, ownerName, ownerId, 0f, innerRadiusUu, volumeScale, 0,
                "no-listener", category);
            return true;
        }

        WorldSoundMix.Decision decision = WorldSoundMix.Evaluate(distance, innerRadiusUu, volumeScale);
        if (!decision.Audible)
        {
            AudioPlayTrace.Write(
                "refuse", Time.unscaledTime, clipId, source, ownerName, ownerId, distance, innerRadiusUu, volumeScale, 0,
                decision.Reason, category);
            return true;
        }

        if (!AudioListenerLifecycle.TryPrepare())
        {
            AudioPlayTrace.Write(
                "refuse", Time.unscaledTime, clipId, source, ownerName, ownerId, distance, innerRadiusUu, volumeScale,
                0, "no-listener", category);
            return true;
        }

        float gain = CategoryVolume(category) * volumeScale * decision.Attenuation;
        AudioPlayTrace.Write(
            "play", Time.unscaledTime, clipId, source, ownerName, ownerId, distance, innerRadiusUu, volumeScale, 0,
            "audible", category, gain);
        if (CombatTrace.Enabled)
            CombatTrace.Write("snd.fmod", "event=" + clipId + " label=" + ownerName + " owner=" + ownerId +
                " dist=" + distance.ToString("F0") + " sinceDieMs=" + CombatTrace.SinceDieMs(ownerId));
        shouldPlay = true;
        return true;
    }

    static bool IsUnresolvedEventReference(EventReference er) =>
        !OfficialMusicFmodGuard.IsEventReferenceUsable(er.IsNull, er.Guid.IsNull);

    static bool TryResolveFmodEvent(string eventPath, out EventReference eventReference)
    {
        eventReference = default;
        if (string.IsNullOrEmpty(eventPath))
            return false;

        if (!Application.isPlaying && !RuntimeManager.IsInitialized)
            return false;

        eventReference = RuntimeManager.PathToEventReference(eventPath);
        return OfficialMusicFmodGuard.IsResolved(
            eventReference.IsNull,
            eventReference.Guid.IsNull,
            IsFmodEventAvailable(eventPath));
    }

    static bool IsFmodEventAvailable(string eventPath)
    {
        if (string.IsNullOrEmpty(eventPath))
            return false;

        if (!RuntimeManager.StudioSystem.isValid())
            return false;

        FMOD.RESULT result = RuntimeManager.StudioSystem.getEvent(eventPath, out EventDescription description);
        return result == FMOD.RESULT.OK && description.isValid();
    }
}