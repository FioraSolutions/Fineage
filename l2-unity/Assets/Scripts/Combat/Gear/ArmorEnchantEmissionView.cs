using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Applies enchant emission tint to worn armor renderers via MaterialPropertyBlock.
/// Kept separate from WeaponGlowView so neither can leave state on the other.
/// </summary>
public sealed class ArmorEnchantEmissionView : MonoBehaviour
{
    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    readonly List<Renderer> _modifiedRenderers = new List<Renderer>();
    readonly HashSet<Renderer> _currentSet = new HashSet<Renderer>();
    MaterialPropertyBlock _block;

    int _storedEnchantLevel;
    bool _hasStoredState;

    // Preserved legacy armor emission table (armor glow has no Interlude original evidence;
    // changing or removing it is a separate decision).
    static readonly (float r, float g, float b, float intensity)[] ArmorLevels =
    {
        (0.1176f, 0.1176f, 0.1569f, 0.25f), // +4
        (0.1373f, 0.1765f, 0.2353f, 0.28f), // +5
        (0.1373f, 0.2549f, 0.3529f, 0.32f), // +6
        (0.1569f, 0.3412f, 0.4941f, 0.36f), // +7
        (0.1176f, 0.3137f, 0.5294f, 0.40f), // +8
        (0.0784f, 0.2745f, 0.5686f, 0.44f), // +9
        (0.0392f, 0.2353f, 0.6275f, 0.48f), // +10
        (0.0000f, 0.1961f, 0.7059f, 0.52f), // +11
        (0.0000f, 0.1569f, 0.7843f, 0.56f), // +12
        (0.0000f, 0.1176f, 0.8627f, 0.60f), // +13
        (0.0000f, 0.1176f, 0.9412f, 0.64f), // +14
        (0.0000f, 0.1176f, 1.0000f, 0.68f), // +15
        (0.6275f, 0.0784f, 0.0784f, 0.72f), // +16
        (0.7059f, 0.0392f, 0.0392f, 0.76f), // +17
        (0.7843f, 0.0000f, 0.0000f, 0.80f), // +18
        (0.8235f, 0.0000f, 0.0000f, 0.84f), // +19
        (0.8627f, 0.0000f, 0.0000f, 0.88f), // +20+
    };

    public static bool TryGetArmorEmission(int enchantLevel, out Color emission)
    {
        if (enchantLevel < EnchantEffectTable.EnchantMeshShow)
        {
            emission = Color.black;
            return false;
        }

        int idx = Mathf.Clamp(enchantLevel - 4, 0, ArmorLevels.Length - 1);
        var row = ArmorLevels[idx];
        emission = new Color(row.r, row.g, row.b, 1f) * row.intensity;
        return true;
    }

    public void Apply(int enchantLevel)
    {
        _storedEnchantLevel = enchantLevel;
        _hasStoredState = true;

        if (!isActiveAndEnabled)
            return;

        ApplyInternal(enchantLevel);
    }

    public void Clear()
    {
        _storedEnchantLevel = 0;
        _hasStoredState = false;
        ClearModifiedRenderers();
    }

    void OnEnable()
    {
        if (_hasStoredState && _storedEnchantLevel > 0)
            ApplyInternal(_storedEnchantLevel);
    }

    void OnDisable()
    {
        ClearModifiedRenderers();
    }

    void ApplyInternal(int enchantLevel)
    {
        if (!TryGetArmorEmission(enchantLevel, out Color emission))
        {
            ClearModifiedRenderers();
            return;
        }

        if (_block == null)
            _block = new MaterialPropertyBlock();

        // Collect renderers fresh on every Apply.
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        _currentSet.Clear();

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
                continue;
            if (r.GetComponentInParent<ArmorEnchantEmissionView>() != this)
                continue;
            if (r.GetComponentInParent<WeaponGlowView>() != null)
                continue;
            Material shared = r.sharedMaterial;
            if (shared == null || !shared.HasProperty(EmissionColorId))
                continue;

            _currentSet.Add(r);
        }

        // Restore any previously modified renderers that are no longer in the current set.
        for (int i = _modifiedRenderers.Count - 1; i >= 0; i--)
        {
            Renderer prev = _modifiedRenderers[i];
            if (prev == null || !_currentSet.Contains(prev))
            {
                if (prev != null)
                    RestoreRendererEmission(prev);
                _modifiedRenderers.RemoveAt(i);
            }
        }

        foreach (Renderer r in _currentSet)
        {
            r.GetPropertyBlock(_block);
            _block.SetColor(EmissionColorId, emission);
            r.SetPropertyBlock(_block);
            if (!_modifiedRenderers.Contains(r))
                _modifiedRenderers.Add(r);
        }
    }

    void ClearModifiedRenderers()
    {
        if (_modifiedRenderers.Count == 0)
            return;

        if (_block == null)
            _block = new MaterialPropertyBlock();

        for (int i = 0; i < _modifiedRenderers.Count; i++)
        {
            Renderer r = _modifiedRenderers[i];
            if (r != null)
                RestoreRendererEmission(r);
        }

        _modifiedRenderers.Clear();
    }

    void RestoreRendererEmission(Renderer r)
    {
        // Read current block, restore _EmissionColor to the shared material's value, and write back.
        // Never call SetPropertyBlock(null) so unrelated properties set by other systems are preserved.
        r.GetPropertyBlock(_block);
        Material shared = r.sharedMaterial;
        Color sharedEmission = (shared != null && shared.HasProperty(EmissionColorId))
            ? shared.GetColor(EmissionColorId)
            : Color.black;
        _block.SetColor(EmissionColorId, sharedEmission);
        r.SetPropertyBlock(_block);
    }
}
