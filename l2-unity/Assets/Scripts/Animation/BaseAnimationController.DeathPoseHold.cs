using UnityEngine;

public partial class BaseAnimationController
{
    bool _holdDeathPoseRequested;
    bool _deathPoseHoldApplied;
    bool _spawnMissingGraphLogged;

    /// <summary>Clears controller-side death-hold bookkeeping for a new life or a new death clip.</summary>
    public void ClearDeathPoseHoldForNewDeath()
    {
        _deathPoseHoldApplied = false;
        _holdDeathPoseRequested = false;
    }

    public void RequestHoldDeathPose()
    {
        if (_deathPoseHoldApplied)
            return;
        _holdDeathPoseRequested = true;
    }

    void ProcessDeathPoseHoldRequest()
    {
        if (!_holdDeathPoseRequested || _deathPoseHoldApplied)
            return;
        _holdDeathPoseRequested = false;
        if (!TryGetAnimator() || !_animator.isActiveAndEnabled)
            return;

        Entity entity = GetComponent<Entity>();
        if (entity == null)
            entity = GetComponentInParent<Entity>();
        if (entity == null || !entity.GetDead())
            return;

        VisibleLayerState visible = GetVisibleState(0);
        if (visible.Current.fullPathHash == 0)
            return;
        if (!visible.Current.IsName(MonsterAnim.Death))
            return;

        float holdNorm = MonsterStateDeath.HoldNorm;
        int hash = visible.Current.fullPathHash;
        if (entity.ActionSlot != null)
            entity.ActionSlot.DeathPoseHeld = true;

        NpcCorpseCharacterControllerLifeSync.OnCorpseLanded(entity);

        _animator.Play(hash, 0, holdNorm);
        _animator.Update(0f);
        _castPlayable?.SnapToState(hash, holdNorm);
        SetAnimatorSpeed(0f);

        _deathPoseHoldApplied = true;
    }

    /// <summary>
    /// Binds the cast motion graph after <c>SetActive(true)</c> once spawn idle (weapon wait) is committed.
    /// </summary>
    public void OnSpawnActivated()
    {
        _spawnMissingGraphLogged = false;
        ClearDeathPoseHoldForNewDeath();
        BindCastPlayableWhenActive();
    }

    /// <summary>
    /// Pooled corpse or already-dead spawn: re-snap Death at the held frame once the hierarchy is active (#2124).
    /// </summary>
    public void SnapCorpseDeathPoseAfterSpawnActivate(Entity entity)
    {
        if (entity == null || !entity.GetDead())
            return;
        if (!TryGetAnimator() || !_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null)
            return;

        int deathHash = Animator.StringToHash(MonsterAnim.Death);
        if (!_animator.HasState(0, deathHash))
            return;

        bool holdRequested = entity.ActionSlot != null && entity.ActionSlot.DeathPoseHeld;
        bool alreadyInDeath = _animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death);
        if (!holdRequested && !alreadyInDeath)
            return;

        float holdNorm = MonsterStateDeath.HoldNorm;
        _animator.Play(deathHash, 0, holdNorm);
        _animator.Update(0f);
        _castPlayable?.SnapToState(deathHash, holdNorm);
        if (entity.ActionSlot != null)
            entity.ActionSlot.DeathPoseHeld = true;
        SetAnimatorSpeed(0f);
        _deathPoseHoldApplied = true;
    }
}