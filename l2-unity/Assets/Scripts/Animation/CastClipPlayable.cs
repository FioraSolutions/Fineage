using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public sealed partial class CastClipPlayable
{
    static IAnimationManager Animations => AnimationPacketServices.Animations;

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
        _clock = (Animations ?? throw new System.InvalidOperationException(
            "[CastClip] no IAnimationManager bound (AnimationPacketServices.Animations): the phase clock is IAnimationManager.Clock")).Clock;
    }

    /// <summary>The phase lease this playback was started under (captured in TryPlay*).</summary>
    PhaseToken _phaseToken;

    private const float PhaseDoneNormalizedTime = 1f;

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
    private bool _finalShot;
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
}
