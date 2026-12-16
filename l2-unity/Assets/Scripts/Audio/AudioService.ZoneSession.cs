using System;
using UnityEngine;

public partial class AudioService
{
    static bool _soundSessionWasInstantiated;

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
    /// Play mode exit / app quit must call <see cref="NetSession.RegisterApplicationQuittingTeardown"/> so the
    /// session host is destroyed synchronously on <see cref="Application.quitting"/> before this service is destroyed.
    /// </summary>
    internal static void MarkSoundSessionInstantiated() => _soundSessionWasInstantiated = true;

    public static void EndZoneSessionOnNetTeardown()
    {
        if (_instance != null)
        {
            _instance.EndZoneSession();
            return;
        }

        if (_soundSessionWasInstantiated)
            throw new InvalidOperationException(
                "[AudioService] Net session ended after AudioService was destroyed — " +
                "register NetSession.RegisterApplicationQuittingTeardown() from the composition root.");
    }
}