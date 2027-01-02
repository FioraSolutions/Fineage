using NUnit.Framework;
using UnityEditor;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Original L2 Interlude (UE2) has no screen-space ambient occlusion. URP SSAO on skinned
/// characters produced grainy dark halos and bright outlines when the camera zoomed in (#3553).
/// </summary>
public sealed class UrpSsaoDisabled3553EditModeTests
{
    const string RendererFolder = "Assets/Rendering/URP";

    [Test]
    public void Active_Urp_renderer_assets_keep_ScreenSpaceAmbientOcclusion_disabled()
    {
        string[] guids = AssetDatabase.FindAssets("t:UniversalRendererData", new[] { RendererFolder });
        Assert.IsNotEmpty(guids, "expected UniversalRendererData assets under " + RendererFolder);

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            Assert.IsNotNull(renderer, path);

            for (int i = 0; i < renderer.rendererFeatures.Count; i++)
            {
                ScriptableRendererFeature feature = renderer.rendererFeatures[i];
                if (feature == null)
                    continue;

                if (feature.GetType().Name != "ScreenSpaceAmbientOcclusion")
                    continue;

                Assert.IsFalse(
                    feature.isActive,
                    "Interlude parity (#3553): ScreenSpaceAmbientOcclusion must stay disabled on "
                        + path
                        + " (renderer feature m_Active = 0).");
            }
        }
    }
}