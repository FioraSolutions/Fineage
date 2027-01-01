using UnityEngine;

public partial class AudioService : IZoneSessionClipAudio
{
    int _zoneClipSessionEpoch;

    /// <summary>
    /// Net session host is being destroyed (restart, char select, disconnect). Stops dedicated zone clip
    /// buses and cancels delayed session playback scheduled via <see cref="PlayDelayed"/> (epoch bump).
    /// </summary>
    public void EndZoneSession()
    {
        _zoneClipSessionEpoch++;
        StopAllWorldClipEmittersForZoneSession();
        SkillCastSound.ClearCastAudioChannelClaims();
        _casterChannels?.StopAll();
        if (_voice2D != null) _voice2D.Stop();
        if (_oneShot2D != null) _oneShot2D.Stop();
    }
}
