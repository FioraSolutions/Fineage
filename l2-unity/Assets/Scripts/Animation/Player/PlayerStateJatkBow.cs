
using UnityEngine;

public partial class PlayerStateJatkBow : StateMachineBehaviour
{
    static IAnimationManager Animations(Animator animator) =>
        BaseAnimationController.TryResolveAnimationManager(animator, out IAnimationManager manager)
            ? manager
            : null;
    private float _startTime;
    private float _endTime;
    private float _releaseAt;
    private float _tweenSeconds;
    private float _motionSpeed = 1f;
    private bool _isSwitchIdle;
    private int _swingSequence;

    public string parameterName;
    public string motionName;





}
