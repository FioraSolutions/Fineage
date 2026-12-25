using UnityEngine;

public static partial class L2FxCompositorLayers
{
    public static int ResolveSkillEffectLayer()
    {
        int layer = LayerMask.NameToLayer(SkillEffectName);
        return layer >= 0 ? layer : SkillEffect;
    }

    public static int SkillEffectLayerBit => 1 << ResolveSkillEffectLayer();

    /// <summary>ORs only the SkillEffect layer into a camera culling mask (lobby CharSelect cams bake without it).</summary>
    public static int EnsureCullingMaskIncludesSkillEffect(int cullingMask) =>
        cullingMask | SkillEffectLayerBit;

    public static int ResolveL2CloudsLayer()
    {
        int layer = LayerMask.NameToLayer(L2CloudsName);
        return layer >= 0 ? layer : L2Clouds;
    }

    public static void ApplyL2CloudsLayer(GameObject go)
    {
        if (go == null)
            return;

        SetLayerRecursive(go, ResolveL2CloudsLayer());
    }

    public static void ApplySkillEffectLayer(GameObject go)
    {
        if (go == null)
            return;

        SetLayerRecursive(go, ResolveSkillEffectLayer());
    }

    public static void SetLayerRecursive(GameObject go, int layer)
    {
        if (go == null)
            return;

        go.layer = layer;
        Transform t = go.transform;
        for (int i = 0; i < t.childCount; i++)
            SetLayerRecursive(t.GetChild(i).gameObject, layer);
    }
}
