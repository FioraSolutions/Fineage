using System;

/// <summary>
/// Unified exactly-once delivery gate: fires once at <c>max(impact/notify, rowsReceived)</c> when both signals are present,
/// with timeout, cancel and preempt rules shared by melee, projectile and server-impact skills.
/// </summary>
public sealed class SkillDamageGate : ISkillDamageGate
{
    public SkillCastId CastId { get; }
    public bool IsDelivered => _delivered;
    public bool IsCanceled => _canceled && !IsAuthorizedPending;

    readonly SkillDeliveryPlan _delivery;
    readonly SkillTimeoutPolicy _timeout;
    readonly int _impactGateMs;
    readonly Action<SkillCastId, int> _onDeliver;

    bool _rowsSeen;
    bool _impactSeen;
    int _rowsAtMs = -1;
    int _impactAtMs = -1;
    bool _delivered;
    bool _canceled;
    int _deadlineMs = -1;

    public SkillDamageGate(
        SkillCastId castId,
        SkillTimelinePlan plan,
        Action<SkillCastId, int> onDeliver)
    {
        if (plan == null)
            throw new ArgumentNullException(nameof(plan));
        _onDeliver = onDeliver ?? throw new ArgumentNullException(nameof(onDeliver));
        CastId = castId;
        _delivery = plan.Delivery;
        _timeout = plan.Timeout;
        _impactGateMs = plan.Release.ImpactGateMs;
    }

    public bool IsAuthorizedPending => _rowsSeen && _impactSeen && !_delivered;

    public void NotifyRowsReceived(int atMs)
    {
        if (_delivered)
            return;
        if (_canceled && !IsAuthorizedPending)
            return;
        _rowsSeen = true;
        _rowsAtMs = atMs;
        TryDeliver();
        ArmDeadline(atMs);
    }

    public void NotifyReleaseOrImpact(int atMs)
    {
        if (_delivered)
            return;
        if (_canceled && !IsAuthorizedPending)
            return;
        _impactSeen = true;
        _impactAtMs = atMs;
        TryDeliver();
        ArmDeadline(atMs);
    }

    public void Cancel()
    {
        if (_delivered)
            return;
        if (IsAuthorizedPending)
            return;
        _canceled = true;
    }

    public void Preempt()
    {
        if (_delivered)
            return;
    }

    public void TickTimeout(int nowMs)
    {
        if (_delivered || _deadlineMs < 0)
            return;
        if (nowMs < _deadlineMs)
            return;
        if (IsAuthorizedPending)
        {
            TryDeliver();
            return;
        }
        _canceled = true;
    }

    void ArmDeadline(int signalAtMs)
    {
        int candidate = Math.Max(_impactGateMs, signalAtMs) + _timeout.RowsAfterImpactMs;
        _deadlineMs = _deadlineMs < 0 ? candidate : Math.Max(_deadlineMs, candidate);
    }

    void TryDeliver()
    {
        if (_delivered)
            return;

        if (_delivery.Shape == SkillDeliveryShape.Instant)
        {
            if (_rowsSeen || _impactSeen)
                Fire(Math.Max(0, Math.Max(_rowsAtMs, _impactAtMs)));
            return;
        }

        if (!_rowsSeen || !_impactSeen)
            return;

        int fireAt = Math.Max(_impactAtMs, _rowsAtMs);
        if (fireAt < _impactGateMs)
            fireAt = _impactGateMs;
        Fire(fireAt);
    }

    void Fire(int atMs)
    {
        if (_delivered)
            return;
        _delivered = true;
        _onDeliver(CastId, atMs);
    }
}