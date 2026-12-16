using System;
using UnityEngine;

public sealed partial class NetSession : MonoBehaviour
{
    IZoneSessionClipAudio _zoneClipAudio;
    bool _zoneClipAudioBound;

    /// <summary>
    /// Called from <see cref="CreateForCompositionRoot"/> immediately after <see cref="AddComponent{T}"/>.
    /// Subscribes <see cref="Application.quitting"/> so <see cref="OnDestroy"/> runs before DDOL audio teardown.
    /// </summary>
    public void BindZoneClipAudio(IZoneSessionClipAudio zoneClipAudio)
    {
        if (zoneClipAudio == null)
            throw new ArgumentNullException(nameof(zoneClipAudio));
        if (_zoneClipAudioBound)
        {
            throw new InvalidOperationException(
                "[NetSession] Zone clip audio is already bound on this host.");
        }

        _zoneClipAudio = zoneClipAudio;
        _zoneClipAudioBound = true;
        Application.quitting += SynchronizeDestroyOnApplicationQuitting;
    }

    void SynchronizeDestroyOnApplicationQuitting()
    {
        DestroyImmediate(gameObject);
    }
}