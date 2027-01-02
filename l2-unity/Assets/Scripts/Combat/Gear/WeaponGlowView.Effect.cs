using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class WeaponGlowView
{
    static readonly HashSet<int> LoggedZeroScaleWeaponIds = new HashSet<int>();
    static readonly HashSet<string> LoggedMissingEffectPaths = new HashSet<string>();

    partial void ApplyEffect(ResolvedWeaponGlow state)
    {
        if (!state.ShowEffect)
        {
            if (_effectAnchor != null)
                _effectAnchor.SetActive(false);
            DestroyLiveEffect();
            return;
        }

        if (Mathf.Approximately(state.EffectScale, 0f))
        {
            if (LoggedZeroScaleWeaponIds.Add(state.ItemId))
            {
                Debug.Log("[WeaponGlowView] Weapon itemId=" + state.ItemId +
                          " (" + state.EffectName + ") has junk1A/B effect scale 0; applying literal scale 0.");
            }
        }

        if (_liveEffect != null && string.Equals(_liveEffectName, state.EffectName, System.StringComparison.Ordinal))
        {
            EnsureEffectAnchor();
            ApplyEffectTransform(_effectAnchor.transform, state);
            SetLayerRecursively(_effectAnchor, gameObject.layer);

            // OnDisable hid the anchor; ParticleGroupV2.OnDisable stopped (drained) its emitters.
            // Reactivating the anchor does not restart them, so replay the kept effect.
            bool wasHidden = !_effectAnchor.activeSelf || !_liveEffect.gameObject.activeSelf;
            _effectAnchor.SetActive(true);
            _liveEffect.gameObject.SetActive(true);
            ApplyEnchantEffectModulation(_liveEffect.gameObject, state.Modulation);
            ApplyEnchantEffectDrawOrder(_liveEffect.gameObject);
            if (wasHidden)
                _liveEffect.Play();
            return;
        }

        DestroyLiveEffect();

        if (string.IsNullOrEmpty(state.EffectResourcesPath))
        {
            Debug.LogError("[WeaponGlowView] Empty Resources path for effect '" + state.EffectName + "' on itemId=" + state.ItemId + ". Drawing nothing.");
            return;
        }

        BaseEffect prefab = Resources.Load<BaseEffect>(state.EffectResourcesPath);
        if (prefab == null)
        {
            if (LoggedMissingEffectPaths.Add(state.EffectResourcesPath))
            {
                Debug.LogError("[WeaponGlowView] Missing effect prefab at Resources/" + state.EffectResourcesPath +
                               " for '" + state.EffectName + "' (itemId=" + state.ItemId + "). Drawing nothing.");
            }
            if (_effectAnchor != null)
                _effectAnchor.SetActive(false);
            return;
        }

        EnsureEffectAnchor();
        ApplyEffectTransform(_effectAnchor.transform, state);

        BaseEffect instance = Instantiate(prefab, _effectAnchor.transform);
        instance.gameObject.name = "EnchantEffect_" + state.EffectName;
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;
        SetLayerRecursively(_effectAnchor, gameObject.layer);
        _effectAnchor.SetActive(true);
        instance.gameObject.SetActive(true);
        instance.BindLifetimeToHost();
        ApplyEnchantEffectModulation(instance.gameObject, state.Modulation);
        instance.Setup(null, null, _effectAnchor.transform);
        ApplyEnchantEffectDrawOrder(instance.gameObject);
        instance.Play();

        _liveEffect = instance;
        _liveEffectName = state.EffectName;
    }

    /// <summary>
    /// Raised render queue for weapon-attached c_u instances only (baked prefabs stay at default Transparent).
    /// </summary>
    /// <summary>
    /// Applies <c>Env.int</c> [EnchantEffect] <c>Num</c> to weapon-attached c_u emission after instantiate.
    /// </summary>
    public static void ApplyEnchantEffectModulation(GameObject effectRoot, EnchantEffectModulationResult modulation)
    {
        if (effectRoot == null)
            return;

        ParticleGroupV2[] groups = effectRoot.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i] != null)
                groups[i].ApplyWeaponEnchantNumScale(modulation.EffectCountScale);
        }
    }

    public static void ApplyEnchantEffectDrawOrder(GameObject effectRoot)
    {
        if (effectRoot == null)
            return;

        foreach (Renderer r in effectRoot.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null)
                    continue;
                m.renderQueue = EffectRenderQueue;
                if (m.HasProperty("_ZWrite"))
                    m.SetFloat("_ZWrite", 0f);
                if (m.HasProperty("_SrcBlend"))
                    m.SetFloat("_SrcBlend", (float)BlendMode.One);
                if (m.HasProperty("_DstBlend"))
                    m.SetFloat("_DstBlend", (float)BlendMode.One);
            }
        }
    }

    void EnsureEffectAnchor()
    {
        if (_effectAnchor != null)
            return;

        Transform existing = transform.Find(EffectAnchorName);
        _effectAnchor = existing != null ? existing.gameObject : new GameObject(EffectAnchorName);
        _effectAnchor.transform.SetParent(transform, false);
        _effectAnchor.layer = gameObject.layer;
    }

    static void ApplyEffectTransform(Transform anchor, ResolvedWeaponGlow state)
    {
        Transform weaponRoot = anchor.parent;
        WeaponGlowAxis.ComputeEffectPose(
            weaponRoot,
            state.EffectOffsetUe,
            state.EffectScale,
            out Vector3 localPos,
            out Quaternion localRot,
            out Vector3 localScale);

        anchor.localPosition = localPos;
        anchor.localRotation = localRot;
        anchor.localScale = WeaponAttachedLineageEffectScalePolicy.AnchorLocalScaleFromAuthoredDrawScale(
            weaponRoot,
            localScale);
    }

    static void SetLayerRecursively(GameObject root, int layer)
    {
        if (root == null)
            return;
        root.layer = layer;
        Transform t = root.transform;
        for (int i = 0; i < t.childCount; i++)
            SetLayerRecursively(t.GetChild(i).gameObject, layer);
    }
}
