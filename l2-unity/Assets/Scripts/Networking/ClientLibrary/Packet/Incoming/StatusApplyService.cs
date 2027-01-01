using System.Collections.Generic;
using UnityEngine;
using VContainer;

/// <summary>
/// Status effect/penalty applies, constructed by the container instead of reached
/// through static facades (#142 slice 3). <see cref="BufferPanel"/> arrives through
/// <see cref="ILateBound{T}"/> (#142 slice 4).
/// Owns EnterWorld pending snapshots so restored buffs are not dropped before the tray binds.
/// </summary>
public sealed class StatusApplyService
{
    readonly ILateBound<BufferPanel> _buffer;
    AbnormalStatusUpdateDto _pendingSelf;
    EtcStatusUpdateDto _etcStatus;
    bool _etcWaitingForBuffer;
    readonly Dictionary<int, AbnormalStatusUpdateDto> _pendingPeers = new();
    List<EffectHolder> _pendingSelfVisualEffects;

    [Inject]
    public StatusApplyService(ILateBound<BufferPanel> buffer)
    {
        _buffer = buffer;
    }

    public void ApplyAbnormalStatusUpdate(AbnormalStatusUpdateDto packet) =>
        QueueApplyIncomingPacketServices.Queue(() => ApplySelf(packet));

    /// <summary>Called when <see cref="BufferPanel"/> binds so a queued enter snapshot can paint.</summary>
    public void FlushPendingSelfAbnormals() =>
        QueueApplyIncomingPacketServices.Queue(() =>
        {
            if (_pendingSelf != null)
            {
                AbnormalStatusUpdateDto pending = _pendingSelf;
                _pendingSelf = null;
                ApplySelf(pending);
            }

            FlushEtcStatus();
            FlushPendingSelfTargetEffects();
        });

    public void ApplyPeerAbnormalStatusUpdate(AbnormalStatusUpdateDto packet) =>
        QueueApplyIncomingPacketServices.Queue(() => ApplyPeer(packet));

    /// <summary>Mobius <c>EtcStatusUpdate</c> — weight, grade, death, and force-charge icons on the buffer tray.</summary>
    public void ApplyEtcStatusUpdate(EtcStatusUpdateDto packet) =>
        QueueApplyIncomingPacketServices.Queue(() =>
        {
            if (packet == null)
                return;
            _etcStatus = packet;
            _etcWaitingForBuffer = true;
            FlushEtcStatus();
        });

    /// <summary>Replay a PartySpelled snapshot that arrived before the entity was spawned.</summary>
    public void FlushPendingPeerAbnormals(int objectId) =>
        QueueApplyIncomingPacketServices.Queue(() =>
        {
            if (objectId <= 0 || !_pendingPeers.TryGetValue(objectId, out AbnormalStatusUpdateDto pending))
                return;
            _pendingPeers.Remove(objectId);
            ApplyPeer(pending);
        });

    public void ClearPeerPending(int objectId)
    {
        if (objectId > 0)
            _pendingPeers.Remove(objectId);
    }

  public void ClearAllSessionPending()
    {
        _pendingPeers.Clear();
        _pendingSelf = null;
        _pendingSelfVisualEffects = null;
        _etcStatus = null;
        _etcWaitingForBuffer = false;
    }

    void ApplySelf(AbnormalStatusUpdateDto packet)
    {
        if (packet == null)
            return;

        // The hero's own abnormal visuals / movement state (petrification restored on EnterWorld, sleep, …) must
        // not wait for the buff tray: apply them even while BufferPanel is not bound yet. Only the tray paint
        // is deferred below.
        ApplySelfTargetEffects(packet);

        BufferPanel buffer = ResolveBuffer();
        if (buffer == null)
        {
            _pendingSelf = packet;
            Debug.LogWarning(
                $"[buffs] AbnormalStatusUpdate deferred — BufferPanel not ready " +
                $"(effects={packet.ListEffect?.Count ?? 0}, objectId={packet.ObjectId})");
            return;
        }

        if (packet.FullEffectSnapshot)
            buffer.RemoveAllEffects();

        // Mobius AbnormalStatusUpdate *is* the whole abnormal row (fineage zone re-sends it on every apply and on
        // every toggle switch), so the toggle set is replaced, never merged — merging would leave a switched-off
        // toggle shining forever.
        SkillToggleState.Replace(packet.ListEffect);

        ApplySelfTargetEffects(packet);

        if (packet.ListEffect != null)
        {
            foreach (var item in packet.ListEffect)
                buffer.AddDataCellToTime(item.Id, item.Value, item.Duration);
        }

        // AbnormalStatusUpdate replaces the abnormal row. RemoveAllEffects clears the tray, including
        // the force-charge icon, which is EtcStatusUpdate and not part of that row.
        if (packet.FullEffectSnapshot && _etcStatus != null)
            buffer.RefreshPenalty(_etcStatus);
    }

    void FlushEtcStatus()
    {
        if (!_etcWaitingForBuffer || _etcStatus == null)
            return;

        BufferPanel buffer = ResolveBuffer();
        if (buffer == null)
        {
            Debug.LogWarning(
                "[buffs] EtcStatusUpdate deferred — BufferPanel not ready charges=" +
                (_etcStatus.ForceCharge != null && _etcStatus.ForceCharge.Length > 1
                    ? _etcStatus.ForceCharge[1].ToString()
                    : "?"));
            return;
        }

        buffer.RefreshPenalty(_etcStatus);
        _etcWaitingForBuffer = false;
    }

    /// <summary>
    /// Mobius updateEffectIcons for self must drive <see cref="EntityAbnormalVisuals"/> (AVE_STEALTH, sleep FX, …),
    /// not only the buff tray. Peers already go through <see cref="ApplyPeer"/>.
    /// </summary>
    void ApplySelfTargetEffects(AbnormalStatusUpdateDto packet)
    {
        IList<EffectHolder> effects = packet?.ListEffect;
        PlayerEntity local = DomainPacketServices.LocalPlayer;
        if (local == null)
        {
            QueuePendingSelfVisualEffects(effects);
            return;
        }

        local.ReplaceTargetEffects(effects);
        _pendingSelfVisualEffects = null;
        LocalMovementReconcile.OnSelfAbnormalEffectsUpdated();
    }

    void QueuePendingSelfVisualEffects(IList<EffectHolder> effects)
    {
        if (effects == null || effects.Count == 0)
        {
            _pendingSelfVisualEffects = null;
            return;
        }

        var copy = new List<EffectHolder>(effects.Count);
        for (int i = 0; i < effects.Count; i++)
            copy.Add(effects[i]);
        _pendingSelfVisualEffects = copy;
    }

    /// <summary>Replay self abnormal rows that arrived while <see cref="DomainPacketServices.LocalPlayer"/> was not spawned yet.</summary>
    public void FlushPendingSelfTargetEffects()
    {
        if (_pendingSelfVisualEffects == null || _pendingSelfVisualEffects.Count == 0)
            return;

        PlayerEntity local = DomainPacketServices.LocalPlayer;
        if (local == null)
            return;

        local.ReplaceTargetEffects(_pendingSelfVisualEffects);
        _pendingSelfVisualEffects = null;
        LocalMovementReconcile.OnSelfAbnormalEffectsUpdated();
    }

    void ApplyPeer(AbnormalStatusUpdateDto packet)
    {
        if (packet == null || packet.ObjectId <= 0)
            return;

        World world = WorldApplyIncomingPacketServices.GameWorld;
        Entity entity = world != null ? world.GetEntityNoLockSync(packet.ObjectId) : null;
        if (entity == null)
        {
            _pendingPeers[packet.ObjectId] = packet;
            return;
        }

        entity.ReplaceTargetEffects(packet.ListEffect);
        TargetWindow target = HudCorePacketServices.Target;
        if (target != null)
            target.RefreshEffectsIfSelected(packet.ObjectId);
    }

    BufferPanel ResolveBuffer()
    {
        if (_buffer != null && _buffer.Value != null)
            return _buffer.Value;
        return LocatorApplyIncomingPacketServices.Buffer;
    }
}
