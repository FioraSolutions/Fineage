using UnityEngine;

/// <summary>
/// Detaches and destroys skill visuals parented on a pawn skeleton (outliving composite shot parts).
/// Abnormal AVE visuals are torn down via <see cref="Entity.ClearAbnormalState"/> separately.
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
            if (effect == null || !CarriesSkillCastVisualTag(effect.gameObject))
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

    static bool CarriesSkillCastVisualTag(GameObject go)
    {
        if (go == null)
        {
            return false;
        }

        if (go.GetComponent<SkillCastVisualTag>() != null)
        {
            return true;
        }

        return SkillCastVisualTag.GenerationOf(go, 0) != 0;
    }
}