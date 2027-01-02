using UnityEngine;

public partial class AudioService
{
    public bool TryLoadClip(string resourcesPath, out AudioClip clip, out string error) =>
        AudioClipCache.TryLoad(resourcesPath, Time.realtimeSinceStartup, out clip, out error);

    public bool PlayResourcesPath(string resourcesPath, float volumeScale = 1f)
    {
        AudioPlaySpec spec = AudioPathResolver.SpecForResourcesPath(resourcesPath);
        if (spec.Source != AudioSourceKind.ResourcesClip)
            return false;
        return PlayClip2D(resourcesPath, spec.Category, volumeScale);
    }

    public bool PlayClip2D(string resourcesPath, AudioCategory category, float volumeScale = 1f)
    {
        if (_disabled)
            return false;

        if (!TryLoadClip(resourcesPath, out AudioClip clip, out string error))
        {
            if (!string.IsNullOrEmpty(error))
                LogAudioError(error);
            return false;
        }

        return PlayLoadedClip2D(clip, category, volumeScale, resourcesPath);
    }

    public bool PlayLoadedClip2D(AudioClip clip, AudioCategory category, float volumeScale, string idForLog) =>
        PlayCachedClip2D(clip, category, volumeScale, idForLog);

    bool PlayCachedClip2D(AudioClip clip, AudioCategory category, float volumeScale, string idForLog)
    {
        if (clip == null)
        {
            LogAudioError(AudioClipCache.FormatMissingClipError(idForLog));
            return false;
        }

        AudioSource bus = category == AudioCategory.Voice ? _voice2D : _oneShot2D;
        if (bus == null)
        {
            EnsureClipHierarchy();
            bus = category == AudioCategory.Voice ? _voice2D : _oneShot2D;
        }
        if (bus == null)
        {
            LogAudioError("AudioService: 2D channel missing for category=" + category);
            return false;
        }

        if (!AudioListenerLifecycle.TryPrepare())
        {
            Trace("refuse", idForLog, "Clip2D", null, 0, 0f, 0f, volumeScale, 0, "no-listener", category);
            return false;
        }

        float vol = CategoryVolume(category) * volumeScale;
        if (category == AudioCategory.Voice)
        {
            bus.Stop();
            bus.clip = clip;
            bus.volume = vol;
            bus.loop = false;
            bus.Play();
        }
        else
            bus.PlayOneShot(clip, vol);
        Trace("play", idForLog, "Clip2D", null, 0, 0f, 0f, volumeScale, 0, "ui", category, vol);
        return true;
    }

    public bool PlayClipAt(
        AudioClip clip,
        Vector3 worldPos,
        AudioCategory category,
        float volumeScale,
        bool atListener,
        string idForLog,
        float innerRadiusUu = float.NaN,
        int ownerId = 0,
        int soundSlot = 0,
        string sourceSystem = null,
        string ownerName = null)
    {
        if (_disabled || clip == null)
            return false;

        string source = string.IsNullOrEmpty(sourceSystem) ? "WorldClip" : sourceSystem;
        if (atListener)
            return PlayLoadedClip2D(clip, category, volumeScale, idForLog);

        if (!Ue2SoundAudibility.HasRadius(innerRadiusUu))
        {
            LogAudioErrorOnce("radius:" + (idForLog ?? ""), Ue2SoundAudibility.FormatMissingRadius(idForLog));
            Trace("refuse", idForLog, source, ownerName, ownerId, 0f, innerRadiusUu, volumeScale, soundSlot, "missing-radius", category);
            // Not played: callers must see that, otherwise their fallbacks never run and the sound is lost silently.
            return false;
        }

        if (!TryDistanceToListener(worldPos, out float distance))
        {
            LogAudioErrorOnce("listener", "AudioService: no listener for 3D sound \"" + (idForLog ?? "") + "\".");
            Trace("refuse", idForLog, source, ownerName, ownerId, 0f, innerRadiusUu, volumeScale, soundSlot, "no-listener", category);
            return true;
        }

        WorldSoundMix.Decision decision = WorldSoundMix.Evaluate(distance, innerRadiusUu, volumeScale);
        if (!decision.Audible)
        {
            Trace("refuse", idForLog, source, ownerName, ownerId, distance, innerRadiusUu, volumeScale, soundSlot, decision.Reason, category);
            return true;
        }

        int localPlayerId = 0;
        Entity localHero = DomainPacketServices.LocalPlayer;
        if (localHero != null && localHero.Identity != null)
            localPlayerId = localHero.Identity.Id;

        int currentTargetId = 0;
        TargetManager targets = TargetPacketServices.Targets;
        if (targets != null)
        {
            int tid = targets.CurrentTargetObjectId;
            if (tid > 0)
                currentTargetId = tid;
        }

        WorldClipMixPolicy.WorldClipMixAdmission mix;
        if (WorldClipMixPolicy.IsMixLimitExemptCategory(category))
        {
            WorldClipMixTier voiceTier = WorldClipMixPolicy.ResolveTier(
                new WorldClipMixPolicy.WorldClipMixRequest(
                    clip.GetInstanceID(), ownerId, category, distance, decision.Priority,
                    localPlayerId, currentTargetId, Time.unscaledTime, _pool.ActiveWorld));
            mix = new WorldClipMixPolicy.WorldClipMixAdmission(
                true, voiceTier, decision.Priority, 1f, WorldClipMixPolicy.ReasonAdmitted, evictPlayId: 0);
        }
        else
        {
            var mixRequest = new WorldClipMixPolicy.WorldClipMixRequest(
                clip.GetInstanceID(),
                ownerId,
                category,
                distance,
                decision.Priority,
                localPlayerId,
                currentTargetId,
                Time.unscaledTime,
                _pool.ActiveWorld);

            mix = WorldClipMixPolicy.Evaluate(in mixRequest, _clipMixLedger);
            if (!mix.Admit)
            {
                UnityClipMixMetrics.RecordMixRefusal(mix.Reason);
                Trace("refuse", idForLog, source, ownerName, ownerId, distance, innerRadiusUu, volumeScale, soundSlot, mix.Reason, category);
                return true;
            }

            if (mix.EvictPlayId != 0)
            {
                UnityClipMixMetrics.RecordMixEviction();
                StopWorldClipMixPlay(mix.EvictPlayId);
            }
        }

        float priority = mix.AdjustedPriority;
        if (!_pool.TryClaim(category, priority, ownerId, soundSlot, mix.Tier, out int slot, out bool replaced, out _))
        {
            Trace("refuse", idForLog, source, ownerName, ownerId, distance, innerRadiusUu, volumeScale, soundSlot, "rejected", category);
            return true;
        }

        if (!AudioListenerLifecycle.TryPrepare())
        {
            _pool.ReleaseIndex(category, slot);
            Trace("refuse", idForLog, source, ownerName, ownerId, distance, innerRadiusUu, volumeScale, soundSlot, "no-listener", category);
            return true;
        }

        WorldEmitter emitter = replaced ? FindEmitter(category, slot) : null;
        if (emitter == null)
            emitter = AcquireWorldEmitter();
        if (emitter.MixPlayId != 0)
            UnregisterWorldClipMixPlay(emitter);

        if (emitter.ClipInstanceId != 0)
            emitter.ClipInstanceId = 0;

        if (emitter.Source != null && emitter.Source.isPlaying)
            emitter.Source.Stop();

        float attenuation = decision.Attenuation;
        int clipId = clip.GetInstanceID();
        emitter.Category = category;
        emitter.VoiceIndex = slot;
        emitter.ClipInstanceId = clipId;
        emitter.Go.SetActive(true);
        emitter.Go.transform.position = worldPos;
        ApplyAudibleFalloff(emitter.Source, innerRadiusUu);
        float playGain = CategoryVolume(category) * volumeScale * attenuation * mix.OutputGainScale;
        emitter.Source.PlayOneShot(clip, playGain);
        emitter.ReleaseAt = Time.unscaledTime + clip.length + 0.15f;
        if (WorldClipMixPolicy.IsMixLimitExemptCategory(category))
            emitter.MixPlayId = 0;
        else
            emitter.MixPlayId = _clipMixLedger.RegisterPlay(clipId, mix.Tier, distance, priority);
        UnityClipMixMetrics.RecordWorldPlayAttempt(ownerId, _pool.ActiveWorld, _pool.ActiveVoice);
        UnityClipMixMetrics.RecordMixAdmission(mix.Tier, mix.OutputGainScale);
        Trace(
            replaced ? "steal" : "play", idForLog, source, ownerName, ownerId, distance, innerRadiusUu, volumeScale,
            slot, replaced ? "stolen" : "audible", category, playGain);
        return true;
    }

    public bool PlayClipAtWorld(
        string resourcesPath,
        Vector3 worldPos,
        AudioCategory category,
        float volumeScale,
        bool atListener,
        float innerRadiusUu = float.NaN,
        int ownerId = 0,
        int soundSlot = 0,
        string idForLog = null,
        string sourceSystem = null,
        string ownerName = null)
    {
        if (_disabled)
            return false;

        if (!TryLoadClip(resourcesPath, out AudioClip clip, out string error))
        {
            if (!string.IsNullOrEmpty(error))
                LogAudioError(error);
            return false;
        }

        string id = string.IsNullOrEmpty(idForLog) ? resourcesPath : idForLog;
        return PlayClipAt(
            clip, worldPos, category, volumeScale, atListener, id, innerRadiusUu, ownerId, soundSlot,
            sourceSystem, ownerName);
    }

    void Trace(
        string action,
        string clipId,
        string source,
        string ownerName,
        int ownerId,
        float distance,
        float radiusUu,
        float volume,
        int slot,
        string reason,
        AudioCategory category,
        float appliedGain = float.NaN)
    {
        AudioPlayTrace.Write(
            action, Time.unscaledTime, clipId, source, ownerName, ownerId,
            distance, radiusUu, volume, slot, reason, category, appliedGain);
        if (CombatTrace.Enabled && source != "ui")
            CombatTrace.Write("snd." + action,
                "clip=" + clipId + " src=" + source + " owner=" + ownerId + " dist=" + distance.ToString("F0") +
                " radius=" + radiusUu.ToString("F0") + " reason=" + reason + " sinceDieMs=" + CombatTrace.SinceDieMs(ownerId));
    }

    bool TryDistanceToListener(Vector3 worldPos, out float distance)
    {
        if (!AudioWorldGate.TryGetListenerPosition(out Vector3 listener))
        {
            distance = 0f;
            return false;
        }

        distance = Vector3.Distance(worldPos, listener);
        return true;
    }

    WorldEmitter FindEmitter(AudioCategory category, int voiceIndex)
    {
        for (int i = 0; i < _worldEmitters.Count; i++)
        {
            WorldEmitter emitter = _worldEmitters[i];
            if (emitter.VoiceIndex == voiceIndex && emitter.Category == category)
                return emitter;
        }

        return null;
    }

    WorldEmitter AcquireWorldEmitter()
    {
        WorldEmitter emitter;
        for (int i = 0; i < _worldEmitters.Count; i++)
        {
            WorldEmitter candidate = _worldEmitters[i];
            if (candidate.Source == null || candidate.VoiceIndex >= 0)
                continue;
            if (candidate.Source.isPlaying)
                continue;
            candidate.Go.SetActive(true);
            return candidate;
        }

        var go = new GameObject("PooledWorldSfx");
        go.transform.SetParent(_clipRoot, true);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        emitter = new WorldEmitter { Go = go, Source = src };
        _worldEmitters.Add(emitter);
        return emitter;
    }

    internal void StopAllWorldClipEmittersForZoneSession()
    {
        float now = Time.unscaledTime;
        for (int i = 0; i < _worldEmitters.Count; i++)
        {
            WorldEmitter e = _worldEmitters[i];
            if (e.Source == null)
                continue;
            e.Source.Stop();
            e.Go.SetActive(false);
            e.ReleaseAt = 0f;
            if (e.VoiceIndex >= 0)
            {
                _pool.ReleaseIndex(e.Category, e.VoiceIndex);
                e.VoiceIndex = -1;
            }

            if (e.MixPlayId != 0)
                UnregisterWorldClipMixPlay(e);
            e.ClipInstanceId = 0;
        }

        _clipMixLedger = new WorldClipMixLedger();
    }

    void StopWorldClipMixPlay(long mixPlayId)
    {
        for (int i = 0; i < _worldEmitters.Count; i++)
        {
            WorldEmitter e = _worldEmitters[i];
            if (e.MixPlayId != mixPlayId)
                continue;
            if (e.Source != null)
                e.Source.Stop();
            e.Go.SetActive(false);
            e.ReleaseAt = 0f;
            if (e.VoiceIndex >= 0)
            {
                _pool.ReleaseIndex(e.Category, e.VoiceIndex);
                e.VoiceIndex = -1;
            }

            UnregisterWorldClipMixPlay(e);
            e.ClipInstanceId = 0;
            return;
        }

        _clipMixLedger.UnregisterPlay(mixPlayId);
    }

    void UnregisterWorldClipMixPlay(WorldEmitter emitter)
    {
        if (emitter.MixPlayId == 0)
            return;
        _clipMixLedger.UnregisterPlay(emitter.MixPlayId);
        emitter.MixPlayId = 0;
    }

    void TickWorldEmitters()
    {
        float now = Time.unscaledTime;
        for (int i = 0; i < _worldEmitters.Count; i++)
        {
            WorldEmitter e = _worldEmitters[i];
            if (e.Source == null)
                continue;
            if (e.ReleaseAt > 0f && now >= e.ReleaseAt)
            {
                e.Source.Stop();
                e.Go.SetActive(false);
                e.ReleaseAt = 0f;
                if (e.VoiceIndex >= 0)
                {
                    _pool.ReleaseIndex(e.Category, e.VoiceIndex);
                    e.VoiceIndex = -1;
                }

                if (e.MixPlayId != 0)
                    UnregisterWorldClipMixPlay(e);
                e.ClipInstanceId = 0;
            }
        }
    }

    static void ApplyAudibleFalloff(AudioSource src, float innerRadiusUu)
    {
        float outer = Ue2SoundAudibility.OuterRadiusMeters(innerRadiusUu);
        src.spatialBlend = 1f;
        src.dopplerLevel = 0f;
        src.rolloffMode = AudioRolloffMode.Linear;
        // Gain already carries the UE2 curve. Keep Unity flat inside the cutoff so it only pans.
        src.minDistance = outer;
        src.maxDistance = outer + 0.01f;
    }

    /// <summary>
    /// Looping actor sound. Same inner plateau and Radius*100 cutoff as one-shots.
    /// The custom curve follows <see cref="Ue2SoundAudibility.Attenuation"/> across that span
    /// (<see cref="Ue2SoundAudibility.BuildRolloffCurve"/>: log-spaced keys, exact tangents).
    /// </summary>
    internal static void ApplyUe2LoopFalloff(AudioSource src, float innerRadiusUu)
    {
        AnimationCurve curve = Ue2SoundAudibility.BuildRolloffCurve(innerRadiusUu, out float curveEnd);
        src.spatialBlend = 1f;
        src.dopplerLevel = 0f;
        src.rolloffMode = AudioRolloffMode.Custom;
        src.minDistance = Ue2SoundAudibility.InnerRadiusMeters(innerRadiusUu);
        src.maxDistance = curveEnd;
        src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, curve);
    }

    internal static void ApplyWorldFalloff(AudioSource src, float maxDistanceMeters = -1f)
    {
        src.spatialBlend = 1f;
        src.dopplerLevel = 0f;
        src.rolloffMode = AudioRolloffMode.Linear;
        float maxDistance = maxDistanceMeters > 0f ? maxDistanceMeters : WorldHearMaxMeters;
        src.minDistance = WorldHearMinMeters;
        src.maxDistance = maxDistance;
        if (src.minDistance >= src.maxDistance)
            src.minDistance = Mathf.Max(0.01f, src.maxDistance * 0.1f);
    }

    public void PlayDelayed(float delaySeconds, System.Action action)
    {
        if (action == null)
            return;
        if (delaySeconds <= 0f)
        {
            action();
            return;
        }

        var runner = GetComponent<AudioServiceRunner>();
        if (runner == null)
            runner = gameObject.AddComponent<AudioServiceRunner>();
        int epoch = _zoneClipSessionEpoch;
        runner.StartCoroutine(DelayThen(delaySeconds, epoch, action));
    }

    public void PlayDelayedScaled(float delaySeconds, System.Action action)
    {
        if (action == null)
            return;
        if (delaySeconds <= 0f)
        {
            action();
            return;
        }

        var runner = GetComponent<AudioServiceRunner>();
        if (runner == null)
            runner = gameObject.AddComponent<AudioServiceRunner>();
        int epoch = _zoneClipSessionEpoch;
        runner.StartCoroutine(DelayThenScaled(delaySeconds, epoch, action));
    }

    System.Collections.IEnumerator DelayThen(float delay, int epoch, System.Action action)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (epoch != _zoneClipSessionEpoch)
            yield break;
        action();
    }

    System.Collections.IEnumerator DelayThenScaled(float delay, int epoch, System.Action action)
    {
        yield return new WaitForSeconds(delay);
        if (epoch != _zoneClipSessionEpoch)
            yield break;
        action();
    }
}