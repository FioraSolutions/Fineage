using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class CompositePrefabEffect : TimedCompositeEffectBase
{
    protected virtual void PlayV2()
    {
    }

    public override void SetProgress(float normalizedTime)
    {
    }

    public void SetImpactHit(Vector3 hitPoint, Vector3 hitDirection)
    {
        if (_context == null)
        {
            _context = CompositeEffectUtilities.BuildContext(_owner, _castData);
        }

        CompositeEffectUtilities.ApplyImpactHit(_context, hitPoint, hitDirection);
    }

    /// <summary>Melee hit impacts are not skill-cast visuals; they must not require <see cref="SkillCastVisualTag"/>.</summary>
    public void BindStandaloneMeleeImpactPlayback() =>
        _visualOwnership = CompositeEffectVisualOwnership.StandaloneMeleeImpact;

    protected bool TryBeginCompositePlayback()
    {
        if (_visualOwnership == CompositeEffectVisualOwnership.StandaloneMeleeImpact)
            return true;
        return SkillCastVisualTag.TryRequireForPlayback(gameObject, out _, out _);
    }

}
