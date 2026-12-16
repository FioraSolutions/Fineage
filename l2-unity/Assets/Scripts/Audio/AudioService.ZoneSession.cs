using System;
using UnityEngine;

public partial class AudioService
{
    int _zoneClipSessionEpoch;

    public bool IsVoicePlaying => _voiceChannel != null && _voiceChannel.isPlaying;

    /// <summary>
    /// Net session host is being destroyed (restart, char select, disconnect). Stops dedicated zone clip
    /// buses and cancels delayed session playback scheduled via <see cref="PlayDelayed"/>.
    /// </summary>
    public void EndZoneSession()
    {
        _zoneClipSessionEpoch++;

        AudioServiceRunner runner = GetComponent<AudioServiceRunner>();
        if (runner != null)
            runner.StopAllCoroutines();

        if (_castChannel != null && _castChannel.isPlaying)
            _castChannel.Stop();
        if (_voiceChannel != null && _voiceChannel.isPlaying)
            _voiceChannel.Stop();
        if (_oneShot2D != null)
            _oneShot2D.Stop();
    }

    /// <summary>
    /// Called from <see cref="NetSession"/> <c>OnDestroy</c> when the zone session host is torn down.
    /// Restart/char-select expect <see cref="AudioService"/> to outlive the session; if it is already gone,
    /// clip buses were destroyed with it and there is nothing left to stop.
    /// </summary>
    public static void EndZoneSessionOnNetTeardown()
    {
        if (_instance == null)
            throw new InvalidOperationException(
                "[AudioService] Active net session ended but AudioService is missing — zone clip audio was not stopped.");
        _instance.EndZoneSession();
    }
}