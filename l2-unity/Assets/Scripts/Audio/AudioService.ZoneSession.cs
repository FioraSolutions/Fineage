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
        _castChannel.Stop();
        _voiceChannel.Stop();
        _oneShot2D.Stop();
    }
}
