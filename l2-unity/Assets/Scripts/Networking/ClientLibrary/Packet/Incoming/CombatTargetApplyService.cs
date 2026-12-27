using System;
using VContainer;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Own-target selection apply, constructed by the container instead of reached through the
/// static facade (#142 slice 3). <see cref="TargetManager"/> lives in Input.prefab and
/// appears after the scope, so it is read through <see cref="ILateBound{T}"/> (#142 slice 4).
/// </summary>
public sealed class CombatTargetApplyService
{
    private readonly ILateBound<TargetManager> _targets;

    [Inject]
    public CombatTargetApplyService(ILateBound<TargetManager> targets)
    {
        _targets = targets;
    }

    public void ApplyMyTargetSelected(MyTargetSelectDto packet) =>
        QueueApplyIncomingPacketServices.Queue(() =>
        {
            TargetManager targets = _targets != null ? _targets.Value : null;
            if (targets == null)
                return;

            if (packet.ObjectId == DomainPacketServices.LocalPlayer.Identity.Id)
            {
                targets.SetTarget(
                    new ObjectData(DomainPacketServices.LocalPlayer.transform.gameObject),
                    "#ffffff");
            }
            else
            {
                targets.NextTargetById(packet.ObjectId, packet.Color);
                QueueApplyIncomingPacketServices.ApplyWorld(apply => apply.SendArrivedPosition());
            }
        });

    /// <summary>
    /// The zone dropped the selection (Mobius <c>TargetUnselected</c>). Clear locally without sending
    /// another <c>RequestTargetCanceld</c>: this packet is the answer to that request.
    /// </summary>
    public void ClearTargetFromZone(int clearedTargetObjectId, int selectionSerialAtReceive) =>
        QueueApplyIncomingPacketServices.Queue(() =>
        {
            TargetManager targets = _targets != null ? _targets.Value : null;
            if (targets != null)
                targets.TryClearTargetSilentlyIfMatches(clearedTargetObjectId, selectionSerialAtReceive);
        });
}
