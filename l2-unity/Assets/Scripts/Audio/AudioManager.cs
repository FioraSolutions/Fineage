using System;
using FMODUnity;
using UnityEngine;
using VContainer;
using FMOD.Studio;

public partial class AudioManager : MonoBehaviour
{
    [Header("Volume")]
    [Range(0, 1)]
    [SerializeField] private float _masterVolume = 1;
    [Range(0, 1)]
    [SerializeField] private float _musicVolume = 1;
    [Range(0, 1)]
    [SerializeField] private float _SFXVolume = 1;
    [Range(0, 1)]
    [SerializeField] private float _UIVolume = 1;
    [Range(0, 1)]
    [SerializeField] private float _ambientVolume = 1;
    [SerializeField] private bool _muteWhenNotFocused = true;

    [SerializeField] private bool _isDisabled = false;

    private static AudioManager _instance;

    [System.Obsolete("Use AudioPacketServices.Audio or [Inject] AudioManager instead")]
    public static AudioManager Instance
    {
        get
        {
            // UnityEngine.Object == null treats destroyed hosts as absent (EditMode tests tear down AudioManager).
            if (_instance == null)
                return null;
            return _instance;
        }
    }

}
