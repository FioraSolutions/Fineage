using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public sealed partial class CastClipPlayable
{
    static IAnimationManager Animations => AnimationPacketServices.Animations;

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

    /// <summary>
    /// Identity of the phase that currently owns this playable. A finish notification resumes the
    /// skill runner synchronously (the await continuation runs inside the same call), and that
    /// continuation may start the next phase on this very object. Everything this tick does after
    /// the notification compares this token first, so a tick can never close a phase it did not run.
    /// </summary>
    int _phaseToken;
    int _nextPhaseToken;

    /// <summary>Graph already exists. TryPlay must not Bind again on later casts.</summary>
    public bool IsGraphAlive => _ready && _graph.IsValid() && _controllerPlayable.IsValid();

    public bool IsActive => _active;
}
