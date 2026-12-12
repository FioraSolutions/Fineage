using UnityEngine;

public partial class NewIdleState : StateBase
{
    public NewIdleState(PlayerStateMachine stateMachine) : base(stateMachine) { }

    public override void Update() { }

    public override void HandleEvent(Event evt, object payload = null)
    {
        switch (evt)
        {
            case Event.ENTER_WORLD:
                HandleEnterWorld();
                break;
            case Event.ARRIVED:
                HandleArrival();
                break;
            case Event.WAIT_RETURN:
                HandleWaitReturn(payload);
                break;
            case Event.RIDE:
                PlayAnimation(ForRide(AnimationNames.WAIT));
                break;
        }
    }

    private void HandleEnterWorld()
    {
        PlayAnimation(ForRide(AnimationNames.WAIT));
    }

    /// <summary>
    /// Equipment changed while standing is not an event in Interlude: the stand pose is resolved from the final
    /// equipment when the inventory batch is applied (<see cref="PlayerLocomotionPoseSync"/>), so there is exactly
    /// one place that can pose the pawn after a swap.
    /// </summary>
    private void HandleArrival()
    {
        bool useAtkWait = _stateMachine.Player != null && _stateMachine.Player.isAutoAttack;
        var animation = useAtkWait ? AnimationNames.ATK_WAIT : AnimationNames.WAIT;
        PlayAnimation(ForRide(animation));
    }
}
