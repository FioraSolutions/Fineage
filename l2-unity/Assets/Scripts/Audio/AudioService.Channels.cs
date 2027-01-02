using UnityEngine;

public partial class AudioService
{
    public void PlayCastForCaster(int casterId, Vector3 worldPos, bool isHero, AudioClip clip, float volumeScale = 0.85f)
    {
        if (_disabled || clip == null || casterId <= 0)
            return;
        if (_casterChannels == null)
        {
            LogAudioError("AudioService: caster channel pool missing.");
            return;
        }

        if (!AudioListenerLifecycle.TryPrepare())
        {
            AudioPlayTrace.Write(
                "refuse", Time.unscaledTime, clip.name, "Cast", null, casterId, 0f, 0f, volumeScale, 0,
                "no-listener", AudioCategory.Sfx);
            return;
        }

        _casterChannels.PlayCast(
            casterId,
            worldPos,
            isHero,
            clip,
            volumeScale,
            CategoryVolume(AudioCategory.Sfx));
        AudioPlayTrace.Write(
            "play", Time.unscaledTime, clip.name, "Cast", null, casterId, 0f, 0f, volumeScale, 0, "cast",
            AudioCategory.Sfx);
    }

    public void PlayVoiceForCaster(
        int casterId,
        Vector3 worldPos,
        bool isHero,
        AudioClip clip,
        float volumeScale,
        string idForLog)
    {
        if (clip == null || casterId <= 0)
        {
            if (clip == null)
                LogAudioError(AudioClipCache.FormatMissingClipError(idForLog));
            return;
        }

        if (_disabled)
            return;
        if (_casterChannels == null)
        {
            LogAudioError("AudioService: caster channel pool missing.");
            return;
        }

        if (!AudioListenerLifecycle.TryPrepare())
        {
            AudioPlayTrace.Write(
                "refuse", Time.unscaledTime, idForLog, "Voice", null, casterId, 0f, 0f, volumeScale,
                Ue2SoundAudibility.SlotTalk, "no-listener", AudioCategory.Voice);
            return;
        }

        _casterChannels.PlayVoice(
            casterId,
            worldPos,
            isHero,
            clip,
            volumeScale,
            CategoryVolume(AudioCategory.Voice));
        AudioPlayTrace.Write(
            "play", Time.unscaledTime, idForLog, "Voice", null, casterId, 0f, 0f, volumeScale,
            Ue2SoundAudibility.SlotTalk, "voice", AudioCategory.Voice);
    }

    public void StopCastForCaster(int casterId)
    {
        _casterChannels?.StopCast(casterId);
    }

    public void StopVoiceForCaster(int casterId)
    {
        _casterChannels?.StopVoice(casterId);
    }

    public bool IsCastPlayingForCaster(int casterId) =>
        _casterChannels != null && _casterChannels.IsCastPlaying(casterId);

    public float CastRemainingSecForCaster(int casterId) =>
        _casterChannels != null ? _casterChannels.CastRemainingSec(casterId) : 0f;
}