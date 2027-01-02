using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Plays official AmbientSoundObject rows around the listener. Replaces L2TownAmbience
/// name-matching and baked FMOD emitters once the official table is present.
/// </summary>
public sealed class OfficialAmbientSoundPlayback : MonoBehaviour
{
    const float TickSeconds = 0.35f;
    // l2.ini Channels=32: UE2 mixes 32 voices of every kind at once; the loudest by volume x attenuation win.
    const int MaxVoices = WorldSoundMix.Channels;
    const int TileReach = 2;

    sealed class Voice
    {
        public string Id;
        public OfficialAmbientSoundTable.Entry Entry;
        public AudioSource Source;
        public AudioClip Clip;
        public float NextOneShotAt;
        public float Period;
        public bool Looping;
    }

    readonly Dictionary<string, Voice> _voices = new Dictionary<string, Voice>();
    readonly List<string> _stop = new List<string>();
    readonly List<(OfficialAmbientSoundTable.Entry entry, float dist, float priority)> _candidates =
        new List<(OfficialAmbientSoundTable.Entry, float, float)>();
    readonly HashSet<string> _loggedMissing = new HashSet<string>();
    readonly Stack<AudioSource> _pool = new Stack<AudioSource>();
    readonly List<string> _scanMaps = new List<string>(32);
    readonly HashSet<string> _scanMapsSeen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
    float _next;

    void OnEnable()
    {
        OfficialWaveTable.Load();
        OfficialAmbientSoundTable.Load();
    }

    void OnDisable()
    {
        StopAllVoices();
    }

    void StopAllVoices()
    {
        if (_voices.Count == 0)
            return;
        foreach (var pair in _voices)
            Release(pair.Value);
        _voices.Clear();
    }

    void LateUpdate()
    {
        if (Time.unscaledTime < _next)
            return;
        _next = Time.unscaledTime + TickSeconds;

        if (!OfficialAmbientSoundTable.HasActors)
            return;
        if (!AudioWorldGate.TryGetListenerPosition(out Vector3 ear))
        {
            StopAllVoices();
            return;
        }

        CollectCandidates(ear);
        WorldSoundMix.KeepLoudest(_candidates, c => c.priority, MaxVoices);
        AudioService service = AudioPacketServices.Service;
        float userAmbient = service != null ? service.AmbientUserScale : 0f;

        var keep = new HashSet<string>();
        for (int i = 0; i < _candidates.Count; i++)
        {
            OfficialAmbientSoundTable.Entry entry = _candidates[i].entry;
            keep.Add(entry.Id);
            UpdateVoice(entry, ear, _candidates[i].dist, userAmbient);
        }

        _stop.Clear();
        foreach (var pair in _voices)
        {
            if (!keep.Contains(pair.Key))
                _stop.Add(pair.Key);
        }
        for (int i = 0; i < _stop.Count; i++)
        {
            Release(_voices[_stop[i]]);
            _voices.Remove(_stop[i]);
        }
    }

    void CollectCandidates(Vector3 ear)
    {
        _candidates.Clear();
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(ear);
        VectorUtils.GetSwMapTile(l2, out int tileX, out int tileY);

        Scene scene = SceneManager.GetActiveScene();
        string sceneName = scene.IsValid() ? scene.name : null;
        OfficialAmbientSoundUnits.CollectUniqueMaps(tileX, tileY, TileReach, sceneName, _scanMaps, _scanMapsSeen);
        for (int i = 0; i < _scanMaps.Count; i++)
            ConsiderMap(_scanMaps[i], ear);
    }

    void ConsiderMap(string map, Vector3 ear)
    {
        IReadOnlyList<OfficialAmbientSoundTable.Entry> rows = OfficialAmbientSoundTable.ForMap(map);
        for (int i = 0; i < rows.Count; i++)
        {
            OfficialAmbientSoundTable.Entry entry = rows[i];
            if (!IsTypeActive(entry.Type))
                continue;
            float radiusUu = OfficialAmbientSoundUnits.ResolveSoundRadiusUu(entry.RadiusUu);
            float dist = Vector3.Distance(ear, entry.UnityPosition);
            WorldSoundMix.Decision decision = WorldSoundMix.Evaluate(
                dist, radiusUu, OfficialAmbientSoundUnits.VolumeToScale(entry.Volume));
            if (decision.Audible)
                _candidates.Add((entry, dist, decision.Priority));
        }
    }

    void UpdateVoice(OfficialAmbientSoundTable.Entry entry, Vector3 ear, float distance, float userAmbient)
    {
        if (!_voices.TryGetValue(entry.Id, out Voice voice))
        {
            if (!TryCreateVoice(entry, distance, out voice))
                return;
            _voices[entry.Id] = voice;
        }

        voice.Source.transform.position = entry.UnityPosition;
        // The Ambient setting moves while a loop runs: re-apply it with the bus scale every tick.
        voice.Source.volume = WorldSoundMix.AmbientLoopVolume(
            OfficialAmbientSoundUnits.VolumeToScale(entry.Volume), userAmbient);
        if (voice.Looping)
            return;

        if (voice.Period <= 0f || Time.unscaledTime < voice.NextOneShotAt)
            return;
        if (!OfficialAmbientSoundUnits.RollAmbientChance(entry.Random))
        {
            voice.NextOneShotAt = Time.unscaledTime + voice.Period;
            return;
        }

        if (!voice.Source.isPlaying)
        {
            if (!AudioListenerLifecycle.TryPrepare())
            {
                TraceAmbient(entry, distance, "refuse", "no-listener");
                return;
            }

            voice.Source.Play();
            TraceAmbient(entry, distance, "play", RadiusReason(entry));
        }
        voice.NextOneShotAt = Time.unscaledTime + voice.Period;
    }

    bool TryCreateVoice(OfficialAmbientSoundTable.Entry entry, float distance, out Voice voice)
    {
        voice = null;
        string resourcesPath;
        string error;
        if (entry.Sound.IndexOf('.') >= 0)
        {
            if (!OfficialWaveTable.TryResolveDatToken(entry.Sound, out resourcesPath, out error))
            {
                LogOnce("wave:" + entry.Sound, error ?? OfficialWaveTable.FormatMissingWaveError(null, entry.Sound, "ambient sound"));
                return false;
            }
        }
        else if (!OfficialWaveTable.TryResolve(entry.Sound, out OfficialWaveTable.Entry wave, out error))
        {
            LogOnce("wave:" + entry.Sound, error ?? OfficialWaveTable.FormatMissingWaveError(null, entry.Sound, "ambient sound"));
            return false;
        }
        else
            resourcesPath = wave.ResourcesPath;

        AudioService service = AudioPacketServices.Service;
        if (service == null)
            return false;
        if (!service.TryLoadClip(resourcesPath, out AudioClip clip, out string loadError))
        {
            LogOnce("clip:" + resourcesPath, loadError ?? AudioClipCache.FormatMissingClipError(resourcesPath));
            return false;
        }

        AudioSource source = AcquireSource();
        source.clip = clip;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.loop = OfficialAmbientSoundUnits.IsContinuousClipLoop(entry.Random);
        source.pitch = OfficialAmbientSoundUnits.PitchToMultiplier(entry.Pitch);
        source.volume = WorldSoundMix.AmbientLoopVolume(
            OfficialAmbientSoundUnits.VolumeToScale(entry.Volume), service.AmbientUserScale);
        AudioService.ApplyUe2LoopFalloff(source, OfficialAmbientSoundUnits.ResolveSoundRadiusUu(entry.RadiusUu));
        source.transform.position = entry.UnityPosition;
        if (source.loop && clip.length > 0f && entry.StartTime != 0f)
        {
            float length = clip.length;
            float phase = entry.StartTime % length;
            if (phase < 0f)
                phase += length;
            source.time = phase;
        }
        bool oneShot = !source.loop;
        float period = OfficialAmbientSoundUnits.ComputeRandomOneShotCycleSeconds(clip.length);
        if (oneShot && period <= 0.01f)
        {
            ReleaseSource(source);
            LogOnce(
                "period:" + entry.Id,
                "OfficialAmbientSoundPlayback: one-shot has no wave duration map=\""
                + entry.Map + "\" name=\"" + entry.Name + "\" sound=\"" + entry.Sound + "\".");
            return false;
        }

        if (!AudioListenerLifecycle.TryPrepare())
        {
            ReleaseSource(source);
            TraceAmbient(entry, distance, "refuse", "no-listener");
            return false;
        }

        if (!oneShot)
        {
            source.Play();
            TraceAmbient(entry, distance, "play", RadiusReason(entry));
        }

        voice = new Voice
        {
            Id = entry.Id,
            Entry = entry,
            Source = source,
            Clip = clip,
            Looping = !oneShot,
            Period = oneShot ? period : 0f,
            // AmbientSoundStartTime is a per-actor timestamp. There is no shared
            // retrigger interval on the actor, so the wave's own length is the cycle
            // and StartTime only phases it.
            NextOneShotAt = Time.unscaledTime + (oneShot ? Phase(entry.StartTime, period) : 0f)
        };
        return true;
    }

    static float Phase(float startTime, float period)
    {
        if (period <= 0.01f || startTime == 0f)
            return 0f;
        float phase = startTime % period;
        if (phase < 0f)
            phase += period;
        return phase;
    }

    AudioSource AcquireSource()
    {
        while (_pool.Count > 0)
        {
            AudioSource reused = _pool.Pop();
            if (reused != null)
            {
                reused.gameObject.SetActive(true);
                return reused;
            }
        }

        var go = new GameObject("OfficialAmbientVoice");
        go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        return source;
    }

    void Release(Voice voice)
    {
        if (voice == null || voice.Source == null)
            return;
        ReleaseSource(voice.Source);
    }

    void ReleaseSource(AudioSource source)
    {
        if (source == null)
            return;
        source.Stop();
        source.clip = null;
        source.gameObject.SetActive(false);
        _pool.Push(source);
    }

    static string RadiusReason(OfficialAmbientSoundTable.Entry entry) =>
        Ue2SoundAudibility.HasRadius(entry.RadiusUu) ? "audible" : "actor-default";

    static void TraceAmbient(OfficialAmbientSoundTable.Entry entry, float distance, string action, string reason)
    {
        float radiusUu = OfficialAmbientSoundUnits.ResolveSoundRadiusUu(entry.RadiusUu);
        float scale = OfficialAmbientSoundUnits.VolumeToScale(entry.Volume);
        float applied = WorldSoundMix.Evaluate(distance, radiusUu, scale).Priority;
        AudioPlayTrace.Write(
            action,
            Time.unscaledTime,
            entry.Sound,
            "Ambient",
            entry.Name,
            0,
            distance,
            radiusUu,
            applied,
            Ue2SoundAudibility.SlotAmbient,
            reason,
            AudioCategory.Ambient);
    }

    static bool IsTypeActive(AmbientSoundType type)
    {
        WorldClock clock = WorldClockPacketServices.Clock;
        bool night = clock != null && clock.IsNightTime();
        return OfficialAmbientSoundUnits.IsTypeActive(type, night, LocalPlayerEnvironmentState.IsLocalUnderwater);
    }

    void LogOnce(string key, string message)
    {
        if (!_loggedMissing.Add(key))
            return;
        Debug.LogError(message);
    }
}
