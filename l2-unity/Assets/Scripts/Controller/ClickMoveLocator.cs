using UnityEngine;

/// <summary>
/// Hosts LineageEffect.e_u093_a at the click point.
/// Only tune MarkScale / GroundLift — do not edit emitter mats by hand.
/// </summary>
[DisallowMultipleComponent]
public sealed class ClickMoveLocator : MonoBehaviour
{
    /// <summary>Root uniform scale. 1 = generated UC sizes.</summary>
    public const float MarkScale = 1f;

    /// <summary>
    /// Keep 0 so base1 (ground ring) sits on the hit. Icon height comes from
    /// emitter StartLocationOffset Z (~13 UU) on Lock/Ring/Core.
    /// </summary>
    public const float GroundLift = 0f;

    const string PrimaryPrefabPath = "Data/Effects/locator/e_u093_a/e_u093_a";
    const string CompositePrefabPath = "Data/Effects/locator/e_u093_a_composite";
    const string LegacyPrefabPath = "Data/Effects/locator/Locator";

    GameObject _visualInstance;
    GameObject _effectPrefab;

    void OnDestroy()
    {
        DestroyVisual();
    }

    public void PlaceAt(Vector3 worldPosition)
    {
        transform.position = worldPosition + Vector3.up * GroundLift;
        transform.localScale = Vector3.one * MarkScale;
        gameObject.SetActive(true);
        SpawnFreshVisualAndPlay();
    }

    void SpawnFreshVisualAndPlay()
    {
        DestroyVisual();

        if (_effectPrefab == null)
            _effectPrefab = LoadEffectPrefab();
        if (_effectPrefab == null)
            return;

        _visualInstance = Instantiate(_effectPrefab, transform);
        _visualInstance.name = "e_u093_a";
        _visualInstance.transform.localPosition = Vector3.zero;
        _visualInstance.transform.localRotation = Quaternion.identity;
        _visualInstance.transform.localScale = Vector3.one;
        _visualInstance.SetActive(false);

        BaseEffect effect = _visualInstance.GetComponentInChildren<BaseEffect>(true);
        if (effect == null)
        {
            DestroyVisual();
            return;
        }

        effect.BindLifetimeToHost();
        _visualInstance.SetActive(true);
        effect.Play();
    }

    static GameObject LoadEffectPrefab()
    {
        GameObject prefab = Resources.Load<GameObject>(PrimaryPrefabPath);
        if (prefab == null)
            prefab = Resources.Load<GameObject>(CompositePrefabPath);
        if (prefab == null)
            prefab = Resources.Load<GameObject>(LegacyPrefabPath);
        return prefab;
    }

    void DestroyVisual()
    {
        if (_visualInstance == null)
            return;

        Destroy(_visualInstance);
        _visualInstance = null;
    }
}