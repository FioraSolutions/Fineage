using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Maps UE2 StaticMeshActor display flags to Unity mesh renderers (#1688).</summary>
public static class L2StaticMeshRenderFlagsApply
{
    static readonly int UseVertexLightId = Shader.PropertyToID("_L2UseVertexLight");

    public static void ApplyToHierarchy(GameObject root, L2InterludeStaticMeshActorRender flags)
    {
        if (root == null || flags == null)
            return;
        var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
            Apply(renderers[i], flags);
    }

    public static void Apply(MeshRenderer renderer, L2InterludeStaticMeshActorRender flags)
    {
        if (renderer == null || flags == null)
            return;

        renderer.shadowCastingMode = flags.bShadowCast ? ShadowCastingMode.On : ShadowCastingMode.Off;
        renderer.receiveShadows = flags.bShadowCast;

        if (flags.bStaticLighting)
        {
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            renderer.receiveGI = ReceiveGI.LightProbes;
        }
        else
        {
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.receiveGI = ReceiveGI.Lightmaps;
        }

        if (!flags.bUnlit)
            return;

        // Instance materials so unlit actors do not mutate shared world assets.
        Material[] materials = renderer.materials;
        for (int m = 0; m < materials.Length; m++)
        {
            Material mat = materials[m];
            if (mat != null && mat.HasProperty(UseVertexLightId))
                mat.SetFloat(UseVertexLightId, 0f);
        }
    }
}