using UnityEngine;

/// <summary>
/// Manages the Interlude weapon enchant shell (+4) and authored c_u00X effect (+7)
/// for a single equipped weapon hand. Never touches weapon or armor renderers.
/// </summary>
public sealed partial class WeaponGlowView : MonoBehaviour
{
    public const string ShellChildName = "enchant_shell";
    public const string EffectAnchorName = "enchant_effect";

    ResolvedWeaponGlow _storedState;
    bool _hasStoredState;

    GameObject _shellChild;
    GameObject _effectAnchor;
    BaseEffect _liveEffect;
    string _liveEffectName;

    public ResolvedWeaponGlow StoredState => _storedState;
    public GameObject ShellChild => _shellChild;
    public GameObject EffectAnchor => _effectAnchor;
    public BaseEffect LiveEffect => _liveEffect;

    public void Apply(ResolvedWeaponGlow state)
    {
        _storedState = state;
        _hasStoredState = true;

        if (!isActiveAndEnabled)
            return;

        ApplyInternal(state);
    }

    public void Clear()
    {
        _storedState = ResolvedWeaponGlow.None;
        _hasStoredState = false;
        HideOwnChildren();
        DestroyLiveEffect();
    }

    void OnEnable()
    {
        if (_hasStoredState)
            ApplyInternal(_storedState);
    }

    void OnDisable()
    {
        HideOwnChildren();
    }

    void OnDestroy()
    {
        DestroyLiveEffect();
    }

    void ApplyInternal(ResolvedWeaponGlow state)
    {
        if (!state.HasAny)
        {
            HideOwnChildren();
            DestroyLiveEffect();
            return;
        }

        ApplyShell(state);
        ApplyEffect(state);
    }

    void HideOwnChildren()
    {
        if (_shellChild != null)
            _shellChild.SetActive(false);
        if (_effectAnchor != null)
            _effectAnchor.SetActive(false);
    }

    void DestroyLiveEffect()
    {
        _liveEffectName = null;
        _liveEnchantLevel = -1;
        if (_liveEffect != null)
        {
            if (Application.isPlaying)
                Destroy(_liveEffect.gameObject);
            else
                DestroyImmediate(_liveEffect.gameObject);
            _liveEffect = null;
        }
    }

    partial void ApplyShell(ResolvedWeaponGlow state);
    partial void ApplyEffect(ResolvedWeaponGlow state);
}
