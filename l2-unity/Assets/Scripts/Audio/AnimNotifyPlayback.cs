using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays official ukx animation notifies on the bound Animator.
/// One shared path for footsteps, swings, breath, and other AnimNotify_Sound /
/// SwimSound / AttackVoice bindings. Times come from the dump table only.
/// </summary>
public sealed class AnimNotifyPlayback : MonoBehaviour
{
    [SerializeField] Animator _animator;
    [SerializeField] SurfaceDetector _surfaceDetector;
    [SerializeField] string _animationHint;

    string _clipName;
    string _sequence;
    string _ownerAnimation;
    string _sequenceError;
    IReadOnlyList<AnimNotifyBinding> _bindings;
    float _lastNormalized;
    bool _hasLast;
    int _cycleSerial;
    bool _freshClip;
    bool _shotFiredThisClip;
    string _attackClipId;
    float _nextAttackShotNormalized = -1f;
    int _renderEvalFrame = -1;
    bool _renderedLast;
    Entity _entity;
    Renderer[] _renderers;
    Transform _rendererCacheRoot;
    int _rendererHierarchyCount = -1;
    readonly HashSet<string> _logged = new HashSet<string>();
    readonly HashSet<string> _firedThisLoop = new HashSet<string>();
    readonly List<AnimatorClipInfo> _clipInfoScratch = new List<AnimatorClipInfo>(4);
    static Plane[] _frustum = new Plane[6];
    static int _frustumFrame = -1;
    static Camera _frameCamera;
    static bool _loggedNoCamera;
    public string AnimationHint
    {
        get => _animationHint;
        set => _animationHint = value;
    }

    public string BoundSequence => _sequence;

    /// <summary>
    /// [agent 1] True when this frame's (or the previous frame's) LateUpdate saw the animator running and the entity
    /// on screen: only then can an AttackShot notify fire. A booked hit whose attacker is not rendered is shown at
    /// once (HitManager) instead of waiting for a notify that will never come.
    /// </summary>
    public bool RenderedForAudio => _renderedLast && Time.frameCount - _renderEvalFrame <= 2;

    void Awake()
    {
        if (_animator == null)
            _animator = GetComponent<Animator>();
        if (_animator == null)
            _animator = GetComponentInChildren<Animator>();
        if (_surfaceDetector == null)
            _surfaceDetector = GetComponent<SurfaceDetector>();
        CacheRenderers();
    }

    void OnEnable()
    {
        CacheRenderers();
    }

    void CacheRenderers()
    {
        Transform root = AnimNotifyRendererVisibilityRoot.Resolve(transform);
        _rendererCacheRoot = root;
        _renderers = root.GetComponentsInChildren<Renderer>(true);
        _rendererHierarchyCount = root.hierarchyCount;
    }

    /// <summary>
    /// Spawn-time gear finalize attaches weapons after the first renderer cache; refresh immediately so
    /// footstep / swing notifies are not suppressed until the next equip (#2521).
    /// </summary>
    public void InvalidateRendererCacheForGearChange()
    {
        CacheRenderers();
    }

    /// <summary>
    /// [agent 1] The renderer set is re-read whenever the rig changed under this component (armor, weapon, face or hair
    /// pieces equipped or swapped at runtime: a transform was added or removed, or a cached renderer was destroyed).
    /// A set cached once in Awake kept pointing at destroyed meshes after the hero's first equip, so the hero was
    /// "not rendered" for good: no swing/footstep notify, and every booked hit shown at once (playtest 2026-11-29).
    /// </summary>
    void RefreshRenderersIfStale()
    {
        Transform root = _rendererCacheRoot != null
            ? _rendererCacheRoot
            : AnimNotifyRendererVisibilityRoot.Resolve(transform);
        if (!AnimNotifyRendererCache.IsStale(_renderers, _rendererHierarchyCount, root.hierarchyCount))
            return;
        CacheRenderers();
    }

    void LateUpdate()
    {
        if (_animator == null)
            return;
        if (!AnimatorLayerClipInfoScratch.IsReadyForLayerClipQueries(_animator))
        {
            _renderedLast = false;
            _renderEvalFrame = Time.frameCount;
            return;
        }

        // Animator.cullingMode does not stop this MonoBehaviour. AlwaysAnimate and
        // CullUpdateTransforms keep advancing off-screen, so LateUpdate would otherwise
        // fire every notify in the world. Audio follows the camera frustum, not the cull mode.
        _renderEvalFrame = Time.frameCount;
        _renderedLast = IsRenderedForAudio();
        if (!_renderedLast)
        {
            _hasLast = false;
            return;
        }

        AnimNotifyTable.Load();
        // During a crossfade the Animator still reports the source state as "current". A one-shot clip that starts with
        // a crossfade (monster death: gremlin_death at 0.0078, swish at 0.047, inside the 0.15 s blend) would have its
        // first notifies observed on the wrong clip and lost. Notifies follow the state being blended in.
        if (!AnimatorLayerClipInfoScratch.TryResolveDominantClipForLayer0(
                _animator, _clipInfoScratch, out string clipName, out bool inTransition))
            return;
        AnimatorStateInfo state = inTransition
            ? _animator.GetNextAnimatorStateInfo(0)
            : _animator.GetCurrentAnimatorStateInfo(0);
        float normalized = state.normalizedTime;
        // Notifies follow the pose. A looping state wraps (cycle = fractional part); a one-shot state (death, rebirth,
        // swings, gestures: Loop Time off) holds its last frame while normalizedTime keeps growing, and wrapping that
        // replayed every notify once per clip length for as long as the pose was held (playtest 2026-11-28: player
        // death cry every 3.3 s, rebirth warm-up every 1.25 s, until the next move).
        float cycle = AnimNotifyPlaybackWindow.Cycle(normalized, state.loop);

        if (!string.Equals(clipName, _clipName, System.StringComparison.Ordinal))
        {
            ReleaseAttackClip(clipName);
            _clipName = clipName;
            _hasLast = false;
            _freshClip = true;
            _firedThisLoop.Clear();
            _cycleSerial++;
            BindSequence(clipName);
        }
        else if (inTransition && _hasLast && cycle + 0.0001f < _lastNormalized)
        {
            // A blend that restarts the same clip (re-swing): the incoming copy starts a new cycle.
            _hasLast = false;
            _freshClip = true;
            _firedThisLoop.Clear();
            _cycleSerial++;
        }

        if (_bindings == null)
            return;

        if (_bindings.Count == 0)
        {
            CheckAttackClipHasShot(_bindings, clipName);
            _freshClip = false;
            _lastNormalized = cycle;
            _hasLast = true;
            return;
        }

        float rate = _bindings[0].Rate;
        int frames = _bindings[0].FrameCount;
        CheckAttackClipHasShot(_bindings, clipName);
        // A clip that just started (clip change or a blend restarting the same clip) plays from its first frame,
        // looping or not: imported attack clips keep Loop Time on (Fox atk01, MOrc Atk01_Hand), so gating this on
        // !state.loop left a late first observation as a mid-cycle join and lost the notifies before it (#2453).
        bool freshOneShot = _freshClip;
        _freshClip = false;
        AnimNotifyPlaybackWindow.Result step = AnimNotifyPlaybackWindow.Step(
            _hasLast, _lastNormalized, cycle, Time.deltaTime, rate, frames, freshOneShot);
        _lastNormalized = step.Cursor;
        _hasLast = true;
        if (!string.IsNullOrEmpty(step.Error) && _logged.Add("rate:" + _sequence))
            Log(step.Error + " sequence=\"" + _sequence + "\" clip=\"" + _clipName + "\".");
        if (!step.Emit)
            return;

        bool latestOnly = AnimNotifyPlaybackWindow.ShouldPlayOnlyLatest(step.Span, step.OneFrame);
        AnimNotifyBinding chosen = null;
        float chosenKey = float.NegativeInfinity;
        if (step.Wrapped)
        {
            FireRange(_bindings, step.FromExclusive, 1f, latestOnly, 0f, ref chosen, ref chosenKey);
            _firedThisLoop.Clear();
            _cycleSerial++;
            FireRange(_bindings, 0f, step.ToInclusive, latestOnly, 1f, ref chosen, ref chosenKey);
        }
        else
        {
            FireRange(_bindings, step.FromExclusive, step.ToInclusive, latestOnly, 0f, ref chosen, ref chosenKey);
        }

        if (latestOnly && chosen != null)
            Play(chosen);
    }

    /// <summary>
    /// [agent 1] An attack clip is the hit clock: its AnimNotify_AttackShot presents the booked hit. A clip
    /// classified Attack with no AttackShot row cannot release one, so the booked rows are shown now and the clip id
    /// is logged as an error (81 of 1262 atk/spatk sequences in the dump have none: skill clips and a few bosses).
    /// </summary>
    void CheckAttackClipHasShot(System.Collections.Generic.IReadOnlyList<AnimNotifyBinding> bindings, string clipName)
    {
        if (_attackClipId != null)
            return;
        if (CombatSequenceClassifier.Classify(_sequence) != CombatSequenceKind.Attack)
            return;

        _attackClipId = clipName;
        _shotFiredThisClip = false;
        _nextAttackShotNormalized = FirstAttackShotNormalized(bindings);
        var classes = new System.Collections.Generic.List<string>(bindings.Count);
        for (int i = 0; i < bindings.Count; i++)
            classes.Add(bindings[i].ClassName);
        if (!MeleeHitClockRules.AttackClipLacksShot(_sequence, classes))
            return;

        Entity entity = ResolveEntity();
        if (entity != null && CombatPacketServices.Hits != null)
            CombatPacketServices.Hits.PresentHitsWithoutAttackShot(
                entity, _ownerAnimation + "/" + _sequence + " (" + clipName + ")",
                "attack clip has no AnimNotify_AttackShot row", int.MaxValue, clipHasNoShotRow: true);
    }

    static float FirstAttackShotNormalized(System.Collections.Generic.IReadOnlyList<AnimNotifyBinding> bindings)
    {
        if (bindings == null)
            return -1f;
        for (int i = 0; i < bindings.Count; i++)
        {
            AnimNotifyBinding binding = bindings[i];
            if (binding != null && binding.ClassName == MeleeHitClockRules.AttackShotClass)
                return binding.Time;
        }

        return -1f;
    }

    /// <summary>The attack clip is no longer the playing clip: present or drop a booked hit, or log a data/playback bug.</summary>
    void ReleaseAttackClip(string nextClipName)
    {
        if (_attackClipId == null)
            return;
        string clipId = _ownerAnimation + "/" + _sequence + " (" + _attackClipId + ")";
        bool fired = _shotFiredThisClip;
        float shotTime = _nextAttackShotNormalized;
        float lastNorm = _lastNormalized;
        int bookedBeforeFrame = Time.frameCount;
        _attackClipId = null;
        _shotFiredThisClip = false;
        _nextAttackShotNormalized = -1f;
        Entity entity = ResolveEntity();
        if (entity == null || CombatPacketServices.Hits == null)
            return;
        if (fired)
        {
            // A dual swing books several rows against several shots; whatever the clip did not release goes now.
            CombatPacketServices.Hits.FlushRemoteMeleeHitBookedBefore(entity, bookedBeforeFrame);
            return;
        }

        const float shotEpsilon = 0.0001f;
        if (shotTime >= 0f && lastNorm + shotEpsilon < shotTime)
        {
            bool dead = entity.IsDead();
            bool moving = AttackerLooksMoving();
            if (CombatTrace.Enabled)
            {
                CombatTrace.Write(
                    "hit.attackclip.interrupted",
                    "atk=" + (entity.Identity != null ? entity.Identity.Id : 0)
                    + " clip=" + clipId + " next=\"" + nextClipName + "\" norm=" + lastNorm.ToString("G4")
                    + " shot=" + shotTime.ToString("G4") + " dead=" + dead + " moving=" + moving);
            }

            CombatPacketServices.Hits.OnAttackClipInterrupted(
                entity, clipId, nextClipName ?? string.Empty, lastNorm, shotTime, bookedBeforeFrame, dead, moving);
            return;
        }

        CombatPacketServices.Hits.PresentHitsWithoutAttackShot(
            entity, clipId, "attack clip left before its AnimNotify_AttackShot fired", bookedBeforeFrame, clipHasNoShotRow: false);
    }

    void BindSequence(string clipName)
    {
        _sequence = null;
        _ownerAnimation = null;
        _sequenceError = null;
        _bindings = null;
        string owner = ResolveOwnerAnimation(clipName);
        AnimNotifyClipBindingResolution resolution = ResolveBindingsForClip(clipName, owner);
        if (!string.IsNullOrEmpty(resolution.Error))
        {
            _sequenceError = resolution.Error;
            if (!IsTableLoadError(resolution.Error)
                && _logged.Add("seq:" + clipName + "|" + (owner ?? "")))
                Log(resolution.Error);
            return;
        }

        _sequence = resolution.Sequence;
        _ownerAnimation = resolution.Animation;
        _bindings = resolution.Bindings;
        if (_bindings != null
            && _bindings.Count == 0
            && OfficialSequenceNeedsNotifylessUkVerification(_sequence))
            LogNotifylessUkVerificationOnce(clipName);
    }

    static bool IsTableLoadError(string error) =>
        !string.IsNullOrEmpty(error)
        && !string.IsNullOrEmpty(AnimNotifyTable.LoadError)
        && string.Equals(error, AnimNotifyTable.LoadError, StringComparison.Ordinal);

    /// <summary>
    /// Locomotion/combat official sequences without notify rows are allowed at runtime but must be checked against .ukx.
    /// </summary>
    public static bool OfficialSequenceNeedsNotifylessUkVerification(string sequence)
    {
        if (string.IsNullOrEmpty(sequence))
            return false;
        if (AnimNotifyTable.IsWalkOrRunSequence(sequence))
            return true;
        return CombatSequenceClassifier.Classify(sequence) == CombatSequenceKind.Attack;
    }

    void LogNotifylessUkVerificationOnce(string clipName)
    {
        string key = "ukverify:" + _ownerAnimation + "\0" + _sequence;
        if (!AudioErrorThrottle.TryEmit(key, Time.unscaledTime, once: true, out _))
            return;
        Debug.LogWarning(
            "AnimNotifyPlayback: official sequence has no notifies; not yet verified against .ukx animation=\""
            + _ownerAnimation + "\" sequence=\"" + _sequence + "\" clip=\"" + clipName + "\".");
    }

    /// <summary>
    /// Pure binding decision for a clip name and owner MeshAnimation hint. Used by playback and EditMode tests.
    /// </summary>
    public static AnimNotifyClipBindingResolution ResolveBindingsForClip(string clipName, string ownerHint)
    {
        AnimNotifyTable.Load();
        if (!AnimNotifySequenceResolver.TryResolve(
            clipName,
            ownerHint,
            out string animation,
            out string sequence,
            out bool hasNotifyRows,
            out string resolveError))
        {
            return new AnimNotifyClipBindingResolution(null, null, null, resolveError);
        }

        if (string.IsNullOrEmpty(animation))
        {
            return new AnimNotifyClipBindingResolution(
                null,
                sequence,
                null,
                "AnimNotifyPlayback: sequence=\"" + sequence
                    + "\" resolved without a MeshAnimation. clip=\"" + clipName + "\".");
        }

        if (!hasNotifyRows)
        {
            return new AnimNotifyClipBindingResolution(
                animation, sequence, Array.Empty<AnimNotifyBinding>(), null);
        }

        if (!AnimNotifyTable.TryGetByMeshSequence(animation, sequence, out IReadOnlyList<AnimNotifyBinding> bindings)
            || bindings == null
            || bindings.Count == 0)
        {
            return new AnimNotifyClipBindingResolution(
                animation,
                sequence,
                null,
                "AnimNotifyPlayback: no notify row animation=\"" + animation
                    + "\" sequence=\"" + sequence + "\" clip=\"" + clipName
                    + "\". Name-only lookup is not used.");
        }

        return new AnimNotifyClipBindingResolution(animation, sequence, bindings, null);
    }

    string ResolveOwnerAnimation(string clipName)
    {
        string hint = _animationHint;
        if (string.IsNullOrEmpty(hint))
        {
            Entity entity = GetComponentInParent<Entity>();
            hint = InterludeAnimationClipResolver.OwnerMeshAnimation(entity);
        }

        return AnimNotifySequenceResolver.ResolveExistingOwner(hint, clipName);
    }

    void FireRange(
        System.Collections.Generic.IReadOnlyList<AnimNotifyBinding> bindings,
        float fromExclusive,
        float toInclusive,
        bool latestOnly,
        float keyBias,
        ref AnimNotifyBinding chosen,
        ref float chosenKey)
    {
        Dictionary<long, List<AnimNotifyBinding>> idleVocalGroups = null;
        for (int i = 0; i < bindings.Count; i++)
        {
            AnimNotifyBinding n = bindings[i];
            if (n.Time < 0f || n.Time > 1.0001f)
            {
                if (_logged.Add("time:" + n.Id))
                    Log("AnimNotifyPlayback: notify time=" + n.Time.ToString("G9")
                        + " is outside 0..1, skipped id=" + n.Id);
                continue;
            }

            bool inRange = n.Time > fromExclusive + 0.00001f && n.Time <= toInclusive + 0.00001f;
            if (!inRange)
                continue;
            if (!_firedThisLoop.Add(n.Id))
                continue;

            if (AnimNotifyIdleVocalPlayback.ShouldCoalesceIdleVocal(n))
            {
                long timeKey = AnimNotifyIdleVocalPlayback.CoTimeKey(n.Time);
                if (idleVocalGroups == null)
                    idleVocalGroups = new Dictionary<long, List<AnimNotifyBinding>>();
                if (!idleVocalGroups.TryGetValue(timeKey, out List<AnimNotifyBinding> group))
                {
                    group = new List<AnimNotifyBinding>(4);
                    idleVocalGroups[timeKey] = group;
                }
                group.Add(n);
                continue;
            }

            // A hitch frame keeps only the latest wave, but never drops a swing cue: the pipeline plays each once per cycle.
            if (!latestOnly || IsSwingCue(n))
            {
                Play(n);
                continue;
            }

            if (!IsSoundNotify(n))
                continue;
            float key = n.Time + keyBias;
            bool chosenSurface = chosen != null && chosen.SurfaceStep;
            int chosenRandom = chosen != null ? chosen.Random : 0;
            if (!AnimNotifyPlaybackWindow.ShouldReplaceChosenSound(
                chosen != null, key, n.SurfaceStep, n.Random, chosenKey, chosenSurface, chosenRandom))
                continue;
            chosenKey = key;
            chosen = n;
        }

        if (idleVocalGroups != null)
        {
            foreach (KeyValuePair<long, List<AnimNotifyBinding>> pair in idleVocalGroups)
            {
                AnimNotifyBinding pick = AnimNotifyIdleVocalPlayback.PickCoTimedIdleVocal(
                    pair.Value, UnityEngine.Random.Range);
                if (pick != null)
                    Play(pick);
            }
        }
    }

    static bool IsSwingCue(AnimNotifyBinding binding) =>
        binding.ClassName == "AnimNotify_AttackVoice"
        || binding.ClassName == "AnimNotify_AttackItem"
        || binding.ClassName == "AnimNotify_AttackShot"
        || binding.ClassName == "AnimNotify_AttackPreShot";

    static bool IsSoundNotify(AnimNotifyBinding binding) =>
        binding.ClassName == "AnimNotify_Sound"
        || binding.ClassName == "AnimNotify_SwimSound"
        || binding.ClassName == "AnimNotify_AttackVoice";

    bool IsRenderedForAudio()
    {
        RefreshRenderersIfStale();
        if (_renderers == null || _renderers.Length == 0)
        {
            if (_logged.Add("norenderer"))
                Log("AnimNotifyPlayback: no Renderer on \"" + name + "\", anim notifies will not play audio.");
            return false;
        }

        bool anyVisible = false;
        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer renderer = _renderers[i];
            if (renderer != null && renderer.enabled && renderer.isVisible)
            {
                anyVisible = true;
                break;
            }
        }

        if (!anyVisible)
            return false;

        if (_frustumFrame != Time.frameCount)
        {
            _frustumFrame = Time.frameCount;
            _frameCamera = Camera.main;
            if (_frameCamera != null)
                GeometryUtility.CalculateFrustumPlanes(_frameCamera, _frustum);
        }

        if (_frameCamera == null)
        {
            if (!_loggedNoCamera)
            {
                _loggedNoCamera = true;
                Log("AnimNotifyPlayback: no Camera.main, anim-notify audio skipped.");
            }
            return false;
        }

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer renderer = _renderers[i];
            if (renderer == null || !renderer.enabled || !renderer.isVisible)
                continue;
            if (GeometryUtility.TestPlanesAABB(_frustum, renderer.bounds))
                return true;
        }

        return false;
    }

    void Play(AnimNotifyBinding binding)
    {
        if (string.IsNullOrEmpty(binding.ClassName))
        {
            if (_logged.Add("class:" + binding.Id))
                Log("AnimNotifyPlayback: notify has no class, skipped id=" + binding.Id);
            return;
        }

        // Engine.u AnimNotify_Sound / AnimNotify_AttackVoice `Random`: percent chance this crossing plays. One roll per
        // crossing, before any sound/voice dispatch, so idle chirps (gremlin Wait: 30) are as rare as the client authored.
        if (!AnimNotifyChance.ShouldFire(binding.Random, UnityEngine.Random.Range))
            return;

        if (AnimNotifyIdleVocalPlayback.AppliesNpcgrpSoundRandom(binding)
            && !AnimNotifyIdleVocalPlayback.PassesNpcgrpSoundRandom(
                ResolveNpcgrpSoundRandomPercent(), UnityEngine.Random.Range))
            return;

        // [agent 1] AnimNotify_AttackShot (Engine.u/AnimNotify_AttackShot.uc) is the hit / projectile
        // release time only (TargetIndex, no sound). Present the booked Attack row now so impact
        // is not delayed until Mobius timeAtk/2 (gremlin official shot is 0.36, the 50% timer is late).
        if (binding.ClassName == "AnimNotify_AttackShot")
        {
            _shotFiredThisClip = true;
            Entity shotEntity = ResolveEntity();
            if (shotEntity != null)
            {
                if (SkillCastPipelinePacketServices.Pipeline.TryNotifyAnimationRelease(shotEntity, Environment.TickCount))
                    return;
                if (CombatPacketServices.Hits != null)
                    CombatPacketServices.Hits.PresentHitAtAttackShot(shotEntity);
            }
            return;
        }

        // AnimNotify_AttackPreShot (Engine.u, native): the bow clip nocks the equipped arrow (e.g. FFighter
        // Atk01_Bow 0.128; the Bow_Draw wave is its own AnimNotify_Sound row). A booked bow swing only.
        if (binding.ClassName == "AnimNotify_AttackPreShot")
        {
            Entity preShotEntity = ResolveEntity();
            if (preShotEntity != null && CombatPacketServices.Hits != null)
                CombatPacketServices.Hits.NockArrowAtPreShot(preShotEntity);
            return;
        }

        // AttackVoice / AttackItem: the clip supplies the moment; the pipeline picks the wave.
        // AttackItem has no sound column — it is the weapon item_sound (not a made-up whoosh).
        CombatCueKind swingCue;
        if (TryMapSwingCue(binding.ClassName, out swingCue))
        {
            Entity entity = ResolveEntity();
            if (entity != null)
                CombatPipelineRuntime.Pipeline.OnClipNotify(
                    entity, CombatPipelineRuntime.IdOf(entity), swingCue, binding.Sequence, _cycleSerial,
                    binding.Radius, binding.Volume);
            return;
        }

        if (IsSoundNotify(binding))
        {
            if (!MayPlayAuthoredSound(binding))
                return;
            PlaySound(binding);
            return;
        }

        // Channeling / Effect / ViewShake stay on the existing clip-event / combat path
        // so those systems are not double-fired. Their official times remain in the table.
    }

    static bool TryMapSwingCue(string className, out CombatCueKind cue)
    {
        switch (className)
        {
            case "AnimNotify_AttackVoice":
                cue = CombatCueKind.AttackerVoice;
                return true;
            case "AnimNotify_AttackItem":
                cue = CombatCueKind.SwingWhoosh;
                return true;
            default:
                cue = default;
                return false;
        }
    }

    /// <summary>
    /// Death sounds fire once per death, rebirth sounds once per revive, a dead entity does not swing: one place,
    /// whatever the Animator does with a held one-shot pose. Locomotion and ambient sounds are not combat's business.
    /// </summary>
    bool MayPlayAuthoredSound(AnimNotifyBinding binding)
    {
        CombatSequenceKind kind = CombatSequenceClassifier.Classify(binding.Sequence);
        if (kind == CombatSequenceKind.Other)
            return true;
        Entity entity = ResolveEntity();
        if (entity == null)
            return true;
        return CombatPipelineRuntime.Pipeline.AllowClipSound(
            CombatPipelineRuntime.IdOf(entity), kind, binding.Id, _cycleSerial);
    }

    bool AttackerLooksMoving()
    {
        if (_animator == null || !_animator.isActiveAndEnabled)
            return false;
        AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
        return LocomotionStateCatalog.StateIsLocomotionGait(ResolveEntity(), state);
    }

    Entity ResolveEntity()
    {
        if (_entity == null)
            _entity = GetComponentInParent<Entity>();
        return _entity;
    }

    int ResolveNpcgrpSoundRandomPercent()
    {
        Entity entity = ResolveEntity();
        if (entity is MonsterEntity monster
            && monster.NpcData != null
            && monster.NpcData.Npcgrp != null)
            return monster.NpcData.Npcgrp.SoundRandomPercent;
        if (entity is NpcEntity npc
            && npc.NpcData != null
            && npc.NpcData.Npcgrp != null)
            return npc.NpcData.Npcgrp.SoundRandomPercent;
        return 100;
    }

    void PlaySound(AnimNotifyBinding binding)
    {
        bool running = AnimNotifySoundResolver.IsRunSequence(binding.Sequence);
        string tag = _surfaceDetector != null ? _surfaceDetector.GetSurfaceTag() : null;
        string wave = AnimNotifySoundResolver.ResolveWave(binding, tag, running, out string resolveLog);
        if (!string.IsNullOrEmpty(resolveLog) && _logged.Add("surf:" + resolveLog))
            Log(resolveLog);
        if (string.IsNullOrEmpty(wave))
        {
            if (!string.IsNullOrEmpty(resolveLog))
                return;
            if (_logged.Add("nosound:" + binding.Id))
                Log(AnimNotifySoundResolver.FormatMissingSoundError(binding.Id));
            return;
        }

        if (!AnimNotifySoundResolver.TryVolumeScale(binding.Volume, out float volume))
        {
            if (_logged.Add("vol:" + binding.Id))
                Log("AnimNotifyPlayback: missing Volume notify=" + binding.Id
                    + " sound=\"" + binding.Sound + "\".");
            return;
        }

        AudioService service = RequiredAudioServices.RequireService(nameof(AnimNotifyPlayback));
        if (service == null)
            return;

        string contextHint = binding.Package + " " + binding.Animation + " " + binding.Sequence;
        string id = contextHint + " wave=\"" + wave + "\" notify=" + binding.Id;
        if (!AnimNotifySoundResolver.TryPlayWave(
            service, wave, transform.position, volume, binding.Radius, out string playError, contextHint,
            GetInstanceID(), Ue2SoundAudibility.SlotForNotifyClass(binding.ClassName), id,
            "AnimNotify", name, notifyBinding: binding))
        {
            if (_logged.Add("wave:" + wave))
                Log(playError ?? AnimNotifySoundResolver.FormatMissingWaveError(wave, binding.Id));
        }
    }

    void Log(string message)
    {
        if (AnimNotifyTable.ErrorLogged != null)
            AnimNotifyTable.ErrorLogged.Invoke(message);
        if (!AudioErrorThrottle.TryEmit("anim:" + message, Time.unscaledTime, once: true, out _))
            return;
        Debug.LogError(message);
    }
}
