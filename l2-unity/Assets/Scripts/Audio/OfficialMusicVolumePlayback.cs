using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Plays official MusicVolume tracks (musicinfo -> Music.bank or local retail .ogg stream)
/// when the listener is inside the volume's official brush. Replaces L2TownMusic hardcoded rings.
/// </summary>
public sealed class OfficialMusicVolumePlayback : MonoBehaviour
{
    const float TickSeconds = 0.25f;

    readonly OfficialMusicPlaybackTracker _tracker = new OfficialMusicPlaybackTracker();
    readonly HashSet<string> _loggedMissing = new HashSet<string>();
    float _next;

    void OnEnable()
    {
        OfficialMusicVolumeTable.Load();
    }

    void OnDisable()
    {
        StopTheme();
    }

    void LateUpdate()
    {
        if (Time.unscaledTime < _next)
            return;
        _next = Time.unscaledTime + TickSeconds;

        if (!OfficialMusicVolumeTable.HasVolumes)
            return;
        if (!AudioWorldGate.TryGetListenerPosition(out Vector3 unity))
        {
            StopTheme();
            return;
        }

        Vector3 ue = VectorUtils.ConvertPosUnityToL2j(unity);
        VectorUtils.GetSwMapTile(ue, out int tileX, out int tileY);
        Scene scene = SceneManager.GetActiveScene();
        OfficialMusicVolumeTable.Volume volume = OfficialMusicVolumeTable.FindContainingNearby(
            ue, tileX, tileY, scene.IsValid() ? scene.name : null);

        if (volume == null)
        {
            StopTheme();
            return;
        }

        WorldClock clock = WorldClockPacketServices.Clock;
        bool isNight = clock != null && clock.IsNightTime();
        OfficialMusicResolution resolution = OfficialMusicVolumeResolver.Resolve(volume, isNight);
        if (!resolution.Resolved)
        {
            if (!string.IsNullOrEmpty(resolution.Error))
            {
                int musicId = OfficialMusicVolumeResolver.SelectMusicId(volume, isNight);
                LogOnce("missing:" + volume.Id + ":" + musicId, resolution.Error);
            }
            StopTheme();
            return;
        }

        AudioService svc = AudioPacketServices.Service;
        if (svc == null)
            return;

        _tracker.TryTransition(volume.Id, resolution.Target, target =>
            resolution.Kind == OfficialMusicSourceKind.FmodBankEvent
                ? svc.PlayTownTheme(target)
                : svc.PlayTownOggFile(target));
    }

    void StopTheme()
    {
        if (!_tracker.Reset())
            return;
        AudioPacketServices.Service?.StopTownTheme();
    }

    void LogOnce(string key, string message)
    {
        if (!_loggedMissing.Add(key))
            return;
        Debug.LogError(message);
    }
}
