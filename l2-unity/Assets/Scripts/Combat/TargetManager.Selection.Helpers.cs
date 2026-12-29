using System;
using UnityEngine;
using VContainer;

public partial class TargetManager
{
    public int CurrentTargetObjectId
    {
        get
        {
            if (_target != null && _target.Identity != null)
                return _target.Identity.Id;
            PlayerEntity local = DomainPacketServices.LocalPlayer;
            if (local != null && local.TargetId > 0)
                return local.TargetId;
            return -1;
        }
    }

    public bool HasTarget()
    {
        return _target != null && _target.Data != null && _target.Data.ObjectTransform != null;
    }

    public bool HasAttackTarget()
    {
        return _attackTarget != null;
    }

    public void ClearTarget()
    {
        PlayerEntity local = DomainPacketServices.LocalPlayer;
        bool hadSelection = _target != null || (local != null && local.TargetId != -1);
        if (!hadSelection)
            return;

        if (local != null && local.TargetId != -1)
        {
            IZoneTransport game = ZoneCommands.Transport;
            if (game != null)
                ZoneCommands.Send(new RequestTargetCanceldCommand());
            local.TargetId = -1;
            local.Target = null;
        }

        _target = null;
        _attackTarget = null;
        _targetServerColorHint = TargetNameColorResolver.NoServerColorHint;
        _targetPlayerLevelAtSelection = 0;
        _targetLevelAtSelection = 0;
    }

    public void ClearTargetSilently()
    {
        if (DomainPacketServices.LocalPlayer != null)
        {
            DomainPacketServices.LocalPlayer.TargetId = -1;
            DomainPacketServices.LocalPlayer.Target = null;
        }

        _target = null;
        _attackTarget = null;
        _targetServerColorHint = TargetNameColorResolver.NoServerColorHint;
        _targetPlayerLevelAtSelection = 0;
        _targetLevelAtSelection = 0;
    }

    /// <summary>
    /// Applies a zone <c>TargetUnselected</c> ack without echoing <c>RequestTargetCanceld</c>.
    /// </summary>
    public bool TryClearTargetSilentlyIfMatches(int clearedTargetObjectId)
    {
        if (clearedTargetObjectId == 0)
            return false;

        if (clearedTargetObjectId < 0)
        {
            Debug.LogError(
                "[TargetManager] TargetUnselected ignored: cleared target object id "
                + clearedTargetObjectId
                + " is invalid.");
            return false;
        }

        int current = CurrentTargetObjectId;
        if (current > 0 && current != clearedTargetObjectId)
            return false;

        ClearTargetSilently();
        return true;
    }
}