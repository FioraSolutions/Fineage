using UnityEngine;

public class AttackAction : L2Action
{
    private TargetManager _targets;

    public void Bind(TargetManager targets)
    {
        _targets = targets;
    }

    private TargetManager Targets
    {
        get { return _targets != null ? _targets : ActionPacketServices.Targets; }
    }

    public AttackAction() : base() { }

    public override void UseAction() => UseAction(wireForceAttack: GameCtrl.IsHeld);

    public void UseAction(bool wireForceAttack)
    {
        // Mobius: no swing while a cast is being presented (the cast owns the animator and the rooted window).
        if (MagicSkillPresentation.IsLocalCastLocked)
            return;

        if (ConnectionHealth.BlocksActions)
            return;

        TargetManager targets = Targets;
        if (targets == null || !targets.HasTarget())
            return;

        // Do not gate on IsAttack: that latch used to stick after the first swing (#522), which
        // blocked the attack hotkey until a second entity click. Zone ignores redundant AttackRequest
        // while already swinging the same target.
        if (PlayerStatePacketServices.PlayerState != null &&
            PlayerStatePacketServices.PlayerState.State == PlayerState.DEAD)
            return;

        TargetData target = targets.Target;
        if (target == null || target.IsDead())
            return;

        Entity entity = target.GetEntity();
        // Attack hotkey / Ctrl: force swing on players and NPCs, not only monsters.
        if (entity is MonsterEntity || entity is PlayerEntity || entity is NpcEntity || GameCtrl.IsHeld)
            targets.SetAttackTarget();

        var l2jpos = target.Identity.GetL2jPos();
        if (ZoneCommands.Transport != null)
            ZoneCommands.Send(new ClickActionCommand(
                target.Identity.Id, (int)l2jpos.x, (int)l2jpos.y, (int)l2jpos.z, 0, wireForceAttack));
    }
}
