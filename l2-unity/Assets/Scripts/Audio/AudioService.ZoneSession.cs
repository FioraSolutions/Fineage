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
        if (_castChannel != null) _castChannel.Stop();
        if (_voiceChannel != null) _voiceChannel.Stop();
        if (_oneShot2D != null) _oneShot2D.Stop();
    }
}
