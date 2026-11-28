
using UnityEngine;

public abstract partial class AbstractAttackEvents : StateBase
{
    public AbstractAttackEvents(int objectId , Animation[] specialsBows, PlayerStateMachine stateMachine = null ) : base(stateMachine)
    {
        _specialsBows = specialsBows;
        _events = ControllerPacketServices.Animations.GetAnimationEvents(objectId);
    }

    public override void Enter()
    {
        base.Enter();
        if (_isSubscribed) return;
        _isSubscribed = true;

        if (_events != null)
        {
            _events.OnAnimationFinished += CallBackAnimationFinish;
            _events.OnAnimationStartShoot += CallBackStartShoot;
            _events.OnAnimationFinishedHit += CallBackFinishedHit;
            _events.OnAnimationStartLoadArrow += CallBackLoadArrow;
            // Melee and bow hits are not clip events here: AnimNotifyPlayback fires the official
            // AnimNotify_AttackShot / AttackPreShot rows into HitManager and the combat pipeline.
        }

        if (ProjectilePacketServices.Projectiles != null)
        {
            SkillExecutor executor = SkillExecutorPacketServices.Executor;
            if (executor != null)
                executor.OnAllAnimationFinished += OnAllAnimationFinishedFromExecutor;
        }
    }
}
