using UnityEngine;

/// <summary>
/// Detaches and destroys runtime-attached effect roots on a pawn skeleton (hit flashes, outliving
/// composite shot parts, etc.). Abnormal AVE visuals are torn down via
/// <see cref="Entity.ClearAbnormalState"/> separately. Not used on <see cref="Entity.SetDead"/> —
/// killing blows must leave impact VFX visible until despawn / pool reuse.
/// </summary>
public static class EntityPawnAttachedSkillEffectCleanup
{
    public static void ClearUnderPawn(Transform pawnRoot)
    {
        if (pawnRoot == null)
        {
            return;
        }

        BaseEffect[] effects = pawnRoot.GetComponentsInChildren<BaseEffect>(true);
        for (int i = 0; i < effects.Length; i++)
        {
            BaseEffect effect = effects[i];
            if (effect == null || effect.transform == pawnRoot)
            {
                continue;
            }

            ParticleEmitterV2.StopAll(effect);
            GameObject go = effect.gameObject;
            if (go == null)
            {
                continue;
            }

            go.transform.SetParent(null, false);
            go.SetActive(false);

            if (Application.isPlaying)
            {
                Object.Destroy(go);
            }
            else
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}