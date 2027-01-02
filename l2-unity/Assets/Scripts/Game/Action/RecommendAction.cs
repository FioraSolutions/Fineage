/// <summary>Mobius <c>RequestEvaluate</c> (0xB9): recommend the selected player character.</summary>
public sealed class RecommendAction : L2Action
{
    public override void UseAction()
    {
        if (PlayerStatePacketServices.PlayerState != null &&
            PlayerStatePacketServices.PlayerState.State == PlayerState.DEAD)
            return;

        NetSession session = NetSession.TryGetBound();
        if (session == null)
            return;

        int targetId = SelectedTargetId();
        if (targetId <= 0)
            return;

        _ = session.SendEvaluateRequest(targetId);
    }

    static int SelectedTargetId()
    {
        TargetManager targets = ControllerPacketServices.Targets != null
            ? ControllerPacketServices.Targets
            : ActionPacketServices.Targets;
        if (targets == null)
            return 0;
        TargetData target = targets.Target != null ? targets.Target : targets.AttackTarget;
        if (target != null && target.Identity != null)
            return target.Identity.Id;
        return 0;
    }
}