using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Semantic exit reason of a <see cref="CastClipPlayable"/> phase. Only <see cref="Completed"/> emits
/// <see cref="IAnimationManager.NotifyMagicPhaseFinished"/>; visual blend-out never owns phase completion.
/// </summary>
public enum CastClipExitReason
{
    None = 0,
    Completed = 1,
    Preempted = 2,
    Cancelled = 3,
    Broken = 4,
    Moved = 5,
}

/// <summary>Explicit outcome of <see cref="CastClipPlayable.TryPlay"/> (and helpers that share the same gates).</summary>
public enum CastClipTryPlayResult
{
    Played = 0,
    NoGraph = 1,
    NoOwner = 2,
    NoAnimator = 3,
    EmptyOverrideName = 4,
    NoObjectId = 5,
    MissingRaceBody = 6,
    MissingClip = 7,
}

public sealed partial class CastClipPlayable
{
    IAnimationManager PhaseManager =>
        (_owner ?? throw new System.InvalidOperationException(
            "[CastClip] no pawn owner — Bind must run before a phase starts.")).RequireAnimationManager();

    /// <summary>
    /// The phase clock (#2226 5b S4): the bound manager's <see cref="IAnimationManager.Clock"/>, the same clock the run
    /// watchdog reads. A playable with no manager bound has no clock: missing service, thrown.
    /// </summary>
    float Now => (_clock ?? throw new System.InvalidOperationException(
        "[CastClip] the phase clock was read before a phase started: TryPlay* binds it")).Now;

    /// <summary>
    /// The clock of the phase being played, bound once when the phase starts (<see cref="BindClock"/>). Every frame step
    /// (Tick, Evaluate, the SpAtk checks) reads this, never the global manager lookup, so a manager unbound or a container
    /// torn down while a playable is still alive (session end, scene unload) cannot make a frame step throw.
    /// </summary>
    IAnimationClock _clock;

    /// <summary>No manager bound at the moment a phase starts is a missing service and throws here, once, not per frame.</summary>
    void BindClock()
    {
        _clock = PhaseManager.Clock;
    }

    /// <summary>Lobby one-shots and teardown: bind clock when wired, otherwise skip without throwing.</summary>
    bool TryBindClock()
    {
        if (_owner == null || !_owner.TryGetAnimationManager(out IAnimationManager manager))
        {
            if (_owner != null
                && _animator != null
                && _animator.isActiveAndEnabled
                && _owner.gameObject.activeInHierarchy)
            {
                Debug.LogError(
                    "[CastClip] PlayOneShot missing IAnimationManager on pawn '"
                    + _owner.name
                    + "' objectId="
                    + _owner.ObjectId
                    + " — spawn must call SetAnimationManager before one-shot playback.");
            }

            return false;
        }

        _clock = manager.Clock;
        return _clock != null;
    }

    /// <summary>The phase lease this playback was started under (captured in TryPlay*).</summary>
    PhaseToken _phaseToken;

    private const float PhaseDoneNormalizedTime = 1f;

    /// <summary>
    /// When a non-final phase finishes but nothing preempts the cast graph (async gap, broken TryPlay,
    /// animator-only follow-up), blend the held overlay out (#2739).
    /// </summary>
    const float HandoffGraceSeconds = 0.25f;

    float _heldSince = -1f;

    private BaseAnimationController _owner;
    private Animator _animator;
    private PlayableGraph _graph;
    private AnimationMixerPlayable _mixer;
    private AnimatorControllerPlayable _controllerPlayable;
    private AnimationClipPlayable _clipPlayable;
    private MotionBoneScale _scaleLock;
    private bool _ready;

    private bool _active;
    private bool _finished;
    /// <summary>MagicShot slot (<c>stateIndex == 2</c>): local <see cref="SwitchToIdle"/> owns base stance.</summary>
    private bool _finalShot;
    /// <summary>Last phase of the current skill run plan (any playback kind).</summary>
    private bool _finalPhase;
    private int _stateIndex;
    private int _objectId;
    private float _speed = 1f;
    private float _clipLength;
    private float _enterTime;
    private float _lastSample;
    private string _finishName;
    private MagicCastData _castData;
    private AnimationEvent[] _events;
    private bool[] _eventFired;
    bool _oneShot;
    bool _spAtkCombat;

    /// <summary>Graph already exists. TryPlay must not Bind again on later casts.</summary>
    public bool IsGraphAlive => _ready && _graph.IsValid() && _controllerPlayable.IsValid();

    public bool IsActive => _active;

    /// <summary>Mixer input weight of the cast clip overlay (0 = base controller only, 1 = clip only).</summary>
    internal float OverlayClipMixerWeight => _mixerWeight1;

    /// <summary>True while the playable is visually blending out to the base layer after a clip ended or stopped.</summary>
    public bool IsBlendingOut => _pendingDeactivate && _blendDuration > 0f;

    /// <summary>Why the most recent cast clip exited (Completed, Preempted, Cancelled or Broken).</summary>
    public CastClipExitReason LastExitReason { get; private set; }

    /// <summary>
    /// Clears any in-flight blend-out before starting a new clip on this playable so an earlier clip's
    /// visual blend-out can never complete or deactivate the incoming clip.
    /// </summary>
    void PreemptActivePlaybackIfNeeded()
    {
        if (_active || _pendingDeactivate)
            LastExitReason = CastClipExitReason.Preempted;
        _pendingDeactivate = false;
        _blendDuration = 0f;
        _blendElapsed = 0f;
    }
}
