using System;
using UnityEngine;
using static UnityEngine.EventSystems.EventTrigger;

public partial class Entity : MonoBehaviour, IWorldEntity, IPawnLifeState
{
    bool IPawnLifeState.IsPawnDead => IsDead();

    public Transform[] GetSwordBasePoints()
    {
        if (_gear == null)
            return null;
        return _gear.GetAllTransformByRightHand(SwordBladePointNames);
    }

    public Vector3 GetPositionRightHand()
    {
        if (_gear == null)
            return transform.position;
        return _gear.GetPositionRightHand();
    }

    public float GetWeaponRage() { return _gear.GetWeaponRange(); }

    public void ReplaceTargetEffects(System.Collections.Generic.IList<EffectHolder> effects)
    {
        TargetEffects.Clear();
        if (effects != null)
        {
            for (int i = 0; i < effects.Count; i++)
                TargetEffects.Add(effects[i]);
        }

        EntityAbnormalVisuals visuals = GetComponent<EntityAbnormalVisuals>();
        if (visuals == null && TargetEffects.Count > 0)
            visuals = gameObject.AddComponent<EntityAbnormalVisuals>();
        if (visuals != null)
            visuals.SyncNow();
    }

    /// <summary>Applies an Interlude abnormal visual effect wire bitmask (normal + optional special mask).</summary>
    public void SetAbnormalEffectMask(uint normalMask, uint specialMask = 0u)
    {
        AbnormalEffectMask = normalMask;
        SpecialAbnormalEffectMask = specialMask;

        EntityAbnormalVisuals visuals = GetComponent<EntityAbnormalVisuals>();
        if (visuals == null && (normalMask != 0u || specialMask != 0u))
            visuals = gameObject.AddComponent<EntityAbnormalVisuals>();
        if (visuals != null)
            visuals.SyncNow();
    }

    /// <summary>Clears all abnormal effects and detaches visuals (for despawn / pool reuse).</summary>
    public void ClearAbnormalState()
    {
        TargetEffects.Clear();
        AbnormalEffectMask = 0u;
        SpecialAbnormalEffectMask = 0u;

        EntityAbnormalVisuals visuals = GetComponent<EntityAbnormalVisuals>();
        if (visuals != null)
            visuals.ClearAllVisuals();
    }
}
