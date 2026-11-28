using System;
using FMODUnity;
using UnityEngine;
using FMOD.Studio;

public partial class AudioManager : MonoBehaviour
{
    public void PlayUISound(string soundName) => Svc.PlayUiSound(soundName);
}