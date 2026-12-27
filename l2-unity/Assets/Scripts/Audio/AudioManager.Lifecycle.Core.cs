using System;
using FMODUnity;
using UnityEngine;
using FMOD.Studio;

public partial class AudioManager : MonoBehaviour
{
    AudioService _service;

    /// <summary>
    /// Menu may place Sound in the scene before <see cref="AudioSessionBootstrap"/> runs; inactive hosts
    /// skip <see cref="Awake"/>. Wire <see cref="AudioPacketServices"/> without duplicating DDOL instances.
    /// </summary>
    public static void EnsurePacketServicesBound()
    {
        AudioManager manager = UnityEngine.Object.FindFirstObjectByType<AudioManager>(FindObjectsInactive.Exclude)
            ?? UnityEngine.Object.FindFirstObjectByType<AudioManager>(FindObjectsInactive.Include);
        if (manager == null)
            return;
        manager.WirePacketServices();
    }

    void WirePacketServices()
    {
        if (_instance != null && !ReferenceEquals(_instance, this))
            return;
        if (_instance == null)
            _instance = this;
        EnsureService();
        AudioPacketServices.Bind(audio: this, service: _service);
    }

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            EnsureService();
            AudioPacketServices.Bind(audio: this, service: _service);
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(this);
            return;
        }
    }

    internal void BindService(AudioService service) => _service = service;

    void EnsureService()
    {
        if (_service == null)
            _service = GetComponent<AudioService>();
        if (_service == null)
            _service = gameObject.AddComponent<AudioService>();
        _service.EnsureClipHierarchy();
        _service.SyncInspectorVolumes(
            _masterVolume,
            _musicVolume,
            _ambientVolume,
            _SFXVolume,
            _UIVolume,
            voiceVolume: 1f,
            _muteWhenNotFocused,
            _isDisabled);
    }

    void OnDestroy()
    {
        if (ReferenceEquals(_instance, this))
            _instance = null;
        AudioPacketServices.ReleaseAudioBindings(this);
    }

    AudioService Svc
    {
        get
        {
            if (_service == null)
                EnsureService();
            return _service;
        }
    }
}