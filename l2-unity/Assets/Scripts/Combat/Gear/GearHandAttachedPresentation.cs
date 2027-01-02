using UnityEngine;

/// <summary>
/// Teardown and reconciliation for enchant / hero LineageEffects parented on equipped weapon and shield meshes.
/// Pool return and <see cref="Gear"/> hand swaps must not leave shell meshes or emitters on the skeleton.
/// </summary>
public static class GearHandAttachedPresentation
{
    public static void TeardownOnHandMesh(GameObject handMesh)
    {
        if (handMesh == null)
            return;

        ItemWeaponHeroGlowView hero = handMesh.GetComponent<ItemWeaponHeroGlowView>();
        if (hero != null)
            hero.Clear();

        WeaponGlowView glow = handMesh.GetComponent<WeaponGlowView>();
        if (glow != null)
            glow.Clear();

        DestroyPresentationChild(handMesh.transform, WeaponGlowView.ShellChildName);
        DestroyPresentationChild(handMesh.transform, WeaponGlowView.EffectAnchorName);
        DestroyPresentationChild(handMesh.transform, ItemWeaponHeroGlowView.AnchorName);

        BaseEffect[] effects = handMesh.GetComponentsInChildren<BaseEffect>(true);
        for (int i = 0; i < effects.Length; i++)
        {
            BaseEffect effect = effects[i];
            if (effect == null || effect.transform == handMesh.transform)
                continue;

            ParticleEmitterV2.StopAll(effect);
            if (Application.isPlaying)
                Object.Destroy(effect.gameObject);
            else
                Object.DestroyImmediate(effect.gameObject);
        }
    }

    public static void ClearStrayAnchorsOnBone(Transform bone)
    {
        if (bone == null)
            return;

        for (int i = bone.childCount - 1; i >= 0; i--)
        {
            Transform child = bone.GetChild(i);
            if (child == null || IsHandMeshRootName(child.name))
                continue;
            if (!IsPresentationAnchorName(child.name))
                continue;
            DestroyGameObject(child.gameObject);
        }
    }

    public static void ClearStrayAnchorsOnHandBones(Transform rightHand, Transform leftHand, Transform shield)
    {
        ClearStrayAnchorsOnBone(rightHand);
        ClearStrayAnchorsOnBone(leftHand);
        ClearStrayAnchorsOnBone(shield);
    }

    static bool IsHandMeshRootName(string name)
    {
        return !string.IsNullOrEmpty(name)
            && (name.StartsWith(Gear.weaponName, System.StringComparison.Ordinal)
                || name.StartsWith(Gear.shieldName, System.StringComparison.Ordinal));
    }

    static bool IsPresentationAnchorName(string name)
    {
        return name == ItemWeaponHeroGlowView.AnchorName
            || name == WeaponGlowView.ShellChildName
            || name == WeaponGlowView.EffectAnchorName;
    }

    static void DestroyPresentationChild(Transform handRoot, string childName)
    {
        if (handRoot == null || string.IsNullOrEmpty(childName))
            return;
        Transform child = handRoot.Find(childName);
        if (child != null)
            DestroyGameObject(child.gameObject);
    }

    static void DestroyGameObject(GameObject go)
    {
        if (go == null)
            return;
        if (Application.isPlaying)
            Object.Destroy(go);
        else
            Object.DestroyImmediate(go);
    }
}