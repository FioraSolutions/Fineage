using UnityEngine;

/// <summary>
/// Spawns the persistent Interlude hero-weapon LineageEffect from weapongrp <c>effA</c>/<c>effB</c>
/// on the equipped weapon mesh (separate from enchant +4..+16 glow).
/// </summary>
public sealed class ItemWeaponHeroGlowView : MonoBehaviour
{
    public const string AnchorName = "hero_weapon_glow";

    GameObject _anchor;
    BaseEffect _liveEffect;
    string _liveEffectKey;

    public void Apply(WeaponHeroHandEffect handEffect, int itemId)
    {
        if (!handEffect.Present)
        {
            Clear();
            return;
        }

        string resourcesPath = WeaponHeroEffect.ResourcesPrefabPath(handEffect.LineageEffectName);
        string effectKey = handEffect.LineageEffectName + "|" + resourcesPath;
        if (_liveEffect != null && _liveEffectKey == effectKey)
        {
            ApplyAttach(_anchor != null ? _anchor.transform : transform, handEffect.Attach, transform);
            return;
        }

        Clear();
        if (string.IsNullOrEmpty(resourcesPath))
        {
            WeaponHeroEffectLog.MissingEffectNameOnce(itemId);
            return;
        }

        BaseEffect prefab = LoadPrefab(resourcesPath);
        if (prefab == null)
        {
            WeaponHeroEffectLog.MissingPrefabOnce(itemId, handEffect.LineageEffectName, resourcesPath);
            return;
        }

        EnsureAnchor();
        BaseEffect instance = Instantiate(prefab, _anchor.transform);
        instance.gameObject.name = "HeroGlow_" + WeaponHeroEffect.ShortClassName(handEffect.LineageEffectName);
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;
        instance.gameObject.SetActive(true);
        instance.BindLifetimeToHost();
        instance.Setup(null, null, _anchor.transform);
        instance.Play();

        _liveEffect = instance;
        _liveEffectKey = effectKey;
        ApplyAttach(_anchor.transform, handEffect.Attach, transform);
    }

    public void Clear()
    {
        _liveEffectKey = null;
        _liveEffect = null;
        if (_anchor != null)
        {
            if (Application.isPlaying)
                Destroy(_anchor);
            else
                DestroyImmediate(_anchor);
            _anchor = null;
        }
    }

    void OnDisable() => Clear();

    void EnsureAnchor()
    {
        if (_anchor != null)
            return;

        Transform existing = transform.Find(AnchorName);
        _anchor = existing != null ? existing.gameObject : new GameObject(AnchorName);
        _anchor.transform.SetParent(transform, false);
        _anchor.transform.localRotation = Quaternion.identity;
        _anchor.transform.localScale = Vector3.one;
    }

    static void ApplyAttach(Transform anchor, WeaponHeroAttach attach, Transform weaponRoot)
    {
        if (anchor == null)
            return;

        WeaponHeroEffect.TryComputeAnchorLocalPose(
            attach,
            weaponRoot,
            out Vector3 localPosition,
            out Quaternion localRotation,
            out Vector3 localScale);

        anchor.localPosition = localPosition;
        anchor.localRotation = localRotation;
        anchor.localScale = localScale;
    }

    static BaseEffect LoadPrefab(string resourcesPath)
    {
        BaseEffect typed = Resources.Load<BaseEffect>(resourcesPath);
        if (typed != null)
            return typed;

        GameObject go = Resources.Load<GameObject>(resourcesPath);
        return go != null ? go.GetComponentInChildren<BaseEffect>(true) : null;
    }
}