using System;
using UnityEngine;
using VContainer;

public partial class TargetManager
{
    public void SetTarget(ObjectData target , string hexColor)
    {
        SetTargetInternal(target, hexColor, TargetNameColorResolver.NoServerColorHint);
    }

    /// <summary>Own-target selection from zone with Interlude level-diff hint.</summary>
    public void SetTargetWithServerColorHint(ObjectData target, int serverColorHint)
    {
        SetTargetInternal(
            target,
            ColorFromHintOrDefault(serverColorHint),
            serverColorHint);
    }

    static string ColorFromHintOrDefault(int serverColorHint)
    {
        if (serverColorHint == TargetNameColorResolver.NoServerColorHint)
            return "#ffffff";
        return MyTargetSelectDto.ColorFromInterludeHint(serverColorHint);
    }

    void RememberLevelDiffSnapshotAtSelection(Entity entity, int serverColorHint)
    {
        if (serverColorHint == TargetNameColorResolver.NoServerColorHint)
        {
            _targetPlayerLevelAtSelection = 0;
            _targetLevelAtSelection = 0;
            return;
        }

        PlayerEntity player = DomainPacketServices.LocalPlayer;
        _targetPlayerLevelAtSelection = player?.Stats != null ? player.Stats.Level : 0;
        _targetLevelAtSelection = entity?.Stats != null ? entity.Stats.Level : 0;
    }

    void SetTargetInternal(ObjectData target, string hexColor, int serverColorHint)
    {
        if (target == null)
        {
            ClearTarget();
            return;
        }

        // New select is Target (blue) until AttackDto/AutoAttackStart marks attack target again.
        int newId = -1;
        Entity newEntity = target.Entity;
        if (newEntity == null && target.ObjectTransform != null)
        {
            newEntity = target.ObjectTransform.GetComponent<Entity>();
        }

        if (newEntity != null && newEntity.Identity != null)
        {
            newId = newEntity.Identity.Id;
        }

        if (_target != null && _target.Identity != null && _target.Identity.Id != newId)
        {
            ClearAttackTarget();
        }

        _target = new TargetData(target);
        _targetServerColorHint = serverColorHint;
        RememberLevelDiffSnapshotAtSelection(newEntity, serverColorHint);
        _target.SetColor(hexColor);

        if (_target.Identity == null)
        {
            Debug.LogError(
                "[TargetManager] SetTarget: entity '" + (target.ObjectTransform != null ? target.ObjectTransform.name : "?")
                + "' has no Identity; cannot mirror selection on the local player.");
            return;
        }

        PlayerEntity local = DomainPacketServices.LocalPlayer;
        if (local == null)
        {
            Debug.LogError(
                "[TargetManager] SetTarget: LocalPlayer is not bound; cannot mirror selection for objectId="
                + _target.Identity.Id);
            return;
        }

        local.TargetId = _target.Identity.Id;
        local.Target = _target.Data.ObjectTransform;
    }


    /// <summary>
    /// Ensures <paramref name="target"/> is selected without overwriting an already-selected
    /// target's server-authored name colour (e.g. from <c>MyTargetSelected</c>) when a local
    /// <c>Attack</c> packet or intention enters combat (#2458).
    /// </summary>
    public void EnsureTarget(ObjectData target, string fallbackHexColor = "#ffffff")
    {
        if (target == null)
        {
            ClearTarget();
            return;
        }

        int newId = -1;
        Entity newEntity = target.Entity;
        if (newEntity == null && target.ObjectTransform != null)
            newEntity = target.ObjectTransform.GetComponent<Entity>();
        if (newEntity != null && newEntity.Identity != null)
            newId = newEntity.Identity.Id;

        if (_target != null &&
            _target.Identity != null &&
            newId > 0 &&
            _target.Identity.Id == newId &&
            _target.Data != null &&
            _target.Data.ObjectTransform != null)
        {
            if (DomainPacketServices.LocalPlayer != null)
            {
                DomainPacketServices.LocalPlayer.TargetId = _target.Identity.Id;
                DomainPacketServices.LocalPlayer.Target = _target.Data.ObjectTransform;
            }
            return;
        }

        SetTarget(target, string.IsNullOrEmpty(fallbackHexColor) ? defaultHexColor : fallbackHexColor);
    }

    public void SetAttackTarget()
    {
        _attackTarget = _target;
    }

    public void ClearAttackTarget()
    {
        _attackTarget = null;
    }

    public bool IsAttackTargetSet()
    {
        if (_target == null || _attackTarget == null)
        {
            return false;
        }

        if (_target.Identity == null || _attackTarget.Identity == null)
        {
            return _target == _attackTarget;
        }

        return _target.Identity.Id == _attackTarget.Identity.Id;
    }
}
