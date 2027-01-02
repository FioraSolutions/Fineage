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
#if UNITY_EDITOR
            // receiveGI is editor-only; at runtime lightProbeUsage selects probes vs lightmaps.
            renderer.receiveGI = ReceiveGI.LightProbes;
#endif
        }
        else
        {
            renderer.lightProbeUsage = LightProbeUsage.Off;
#if UNITY_EDITOR
            renderer.receiveGI = ReceiveGI.Lightmaps;
#endif
        }

        // Instance materials so per-actor flags do not mutate shared world assets.
        Material[] materials = renderer.materials;
        bool wantVertexLight = flags.hasStaticMeshInstance && !flags.bUnlit;
        for (int m = 0; m < materials.Length; m++)
        {
            Material mat = materials[m];
            if (mat == null || !mat.HasProperty(UseVertexLightId))
                continue;
            mat.SetFloat(UseVertexLightId, wantVertexLight ? 1f : 0f);
        }
    }
}