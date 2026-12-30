using Fineage.Net.Contract;

/// <summary>
/// Tracks the last outbound <see cref="NetOpcode.AttackRequest"/> for correlating
/// <see cref="NetOpcode.AttackRefused"/> (Refs #2990). Does not mirror server force rules.
/// </summary>
static class OutboundAttackRequestTracker
{
    static bool _hasLast;
    static int _targetObjectId;
    static bool _forced;

    public static void NoteOutbound(int targetObjectId, bool forced)
    {
        _hasLast = true;
        _targetObjectId = targetObjectId;
        _forced = forced;
    }

    internal static void Reset()
    {
        _hasLast = false;
        _targetObjectId = 0;
        _forced = false;
    }

    /// <summary>
    /// Applies attack-click latch rules on inbound <see cref="AttackRefusedNetMsg"/>.
    /// Clears only <see cref="TargetManager.ClearAttackTarget"/>; selection is unchanged.
    /// </summary>
    public static void OnAttackRefused(AttackRefusedNetMsg refused)
    {
        if (refused == null)
            return;

        if (!ShouldClearAttackLatch(refused))
            return;

        TargetManager targets = ControllerPacketServices.Targets;
        targets?.ClearAttackTarget();
    }

    static bool ShouldClearAttackLatch(AttackRefusedNetMsg refused)
    {
        if (refused.AttackActive == 1)
            return false;

        byte outboundForced = _forced ? (byte)1 : (byte)0;
        if (!_hasLast ||
            refused.TargetObjectId != _targetObjectId ||
            refused.Forced != outboundForced)
        {
            return false;
        }

        PlayerEntity local = DomainPacketServices.LocalPlayer;
        if (local == null || local.TargetId != refused.TargetObjectId)
            return false;

        return true;
    }
}