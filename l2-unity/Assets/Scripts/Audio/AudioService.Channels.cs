using UnityEngine;

public partial class AudioService
{
    public void PlaceCasterChannels(Vector3 worldPos, bool listener)
    {
        PlaceChannel(_castChannel, worldPos, listener);
        PlaceChannel(_voiceChannel, worldPos, listener);
    }

    static void PlaceChannel(AudioSource src, Vector3 worldPos, bool listener)
    {
        if (src == null)
            return;
        if (listener)
        {
            src.spatialBlend = 0f;
            src.transform.localPosition = Vector3.zero;
            return;
        }

        ApplyWorldFalloff(src);
        src.transform.position = worldPos;
    }

    public void PlayCastClipByClip(AudioClip clip, float volumeScale = 0.85f)
    {
        if (_disabled || clip == null)
            return;
        if (_castChannel == null)
        {
            LogAudioError("AudioService: cast channel missing.");
            return;
        }

        if (!AudioListenerLifecycle.TryPrepare())
        {
            AudioPlayTrace.Write("refuse", Time.unscaledTime, clip.name, "Cast", null, 0, 0f, 0f, volumeScale, 0, "no-listener");
            return;
        }

        ZoneSessionAudio.RegisterClipChannel(_castChannel);
        _castChannel.Stop();
        _castChannel.clip = clip;
        _castChannel.volume = CategoryVolume(AudioCategory.Sfx) * volumeScale;
        _castChannel.loop = false;
        _castChannel.Play();
        AudioPlayTrace.Write("play", Time.unscaledTime, clip.name, "Cast", null, 0, 0f, 0f, volumeScale, 0, "cast");
    }

    public void PlayCastClip(string resourcesPath, float volumeScale = 0.85f)
    {
        if (_disabled)
            return;

        if (!TryLoadClip(resourcesPath, out AudioClip clip, out string error))
        {
            if (!string.IsNullOrEmpty(error))
                LogAudioError(error);
            return;
        }

        if (_castChannel == null)
        {
            LogAudioError("AudioService: cast channel missing.");
            return;
        }

        if (!AudioListenerLifecycle.TryPrepare())
        {
            AudioPlayTrace.Write("refuse", Time.unscaledTime, resourcesPath, "Cast", null, 0, 0f, 0f, volumeScale, 0, "no-listener");
            return;
        }

        ZoneSessionAudio.RegisterClipChannel(_castChannel);
        _castChannel.Stop();
        _castChannel.clip = clip;
        _castChannel.volume = CategoryVolume(AudioCategory.Sfx) * volumeScale;
        _castChannel.loop = false;
        _castChannel.Play();
        AudioPlayTrace.Write("play", Time.unscaledTime, resourcesPath, "Cast", null, 0, 0f, 0f, volumeScale, 0, "cast");
    }

    public void StopCast()
    {
        if (_castChannel != null && _castChannel.isPlaying)
            _castChannel.Stop();
    }

    public void PlayVoiceClip(string resourcesPath, float volumeScale = 1f)
    {
        if (_disabled)
            return;

        if (!TryLoadClip(resourcesPath, out AudioClip clip, out string error))
        {
            if (!string.IsNullOrEmpty(error))
                LogAudioError(error);
            return;
        }

        PlayVoiceClipInternal(clip, volumeScale, resourcesPath);
    }

    public void PlayVoiceClipInternal(AudioClip clip, float volumeScale, string idForLog)
    {
        if (clip == null)
        {
            LogAudioError(AudioClipCache.FormatMissingClipError(idForLog));
            return;
        }

        if (_voiceChannel == null)
        {
            LogAudioError("AudioService: voice channel missing.");
            return;
        }

        if (!AudioListenerLifecycle.TryPrepare())
        {
            AudioPlayTrace.Write("refuse", Time.unscaledTime, idForLog, "Voice", null, 0, 0f, 0f, volumeScale, Ue2SoundAudibility.SlotTalk, "no-listener");
            return;
        }

        ZoneSessionAudio.RegisterClipChannel(_voiceChannel);
        _voiceChannel.Stop();
        _voiceChannel.clip = clip;
        _voiceChannel.volume = CategoryVolume(AudioCategory.Voice) * volumeScale;
        _voiceChannel.loop = false;
        _voiceChannel.Play();
        AudioPlayTrace.Write("play", Time.unscaledTime, idForLog, "Voice", null, 0, 0f, 0f, volumeScale, Ue2SoundAudibility.SlotTalk, "voice");
    }

    public void StopVoice()
    {
        if (_voiceChannel != null && _voiceChannel.isPlaying)
            _voiceChannel.Stop();
    }
}