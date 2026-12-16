using System;
using UnityEngine;

public partial class AudioService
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

    /// <summary>
    /// Called from <see cref="NetSession"/> <c>OnDestroy</c> when the zone session host is torn down.
    /// <see cref="AudioService"/> outlives the session in normal play; if it is already gone, the session
    /// must not still be running (see <see cref="AudioService.OnDestroy"/> teardown order).
    /// </summary>
    public static void EndZoneSessionOnNetTeardown()
    {
        if (_instance == null)
            throw new InvalidOperationException(
                "[AudioService] Net session ended after AudioService was destroyed — " +
                "release the session host before tearing down the Sound session (AudioService.OnDestroy).");
        _instance.EndZoneSession();
    }
}