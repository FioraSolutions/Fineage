using UnityEngine;

/// <summary>
/// Flag a tree the way the original client flagged it: <c>UStaticMesh.bSwayObject</c> plus
/// <c>Frequency</c> from the static-mesh package (Talking Island trees ship 15.0). The bake
/// copies those two numbers here; one <see cref="L2WorldWind"/> then drives every tree on
/// the tile, so no per-tree instance data or shader variant is added.
/// </summary>
[DisallowMultipleComponent]
public sealed class L2TreeSway : MonoBehaviour
{
    public const string AmplitudeProperty = "_SwayAmplitude";
    public const string SpeedProperty = "_SwaySpeed";

    static readonly int AmplitudeId = Shader.PropertyToID(AmplitudeProperty);
    static readonly int SpeedId = Shader.PropertyToID(SpeedProperty);

    /// <summary>
    /// Crown rotation at full gust, in degrees. Original meshes only store a flag and a
    /// frequency, no amplitude, so this is the authored lean; the flag decides who gets it.
    /// </summary>
    [Range(0f, 12f)]
    public float amplitudeDegrees = 2.5f;

    /// <summary>UStaticMesh.Frequency from the package (15.0 on the shipped trees).</summary>
    public float frequency = 15f;

    /// <summary>Copies the two values into every <see cref="Renderer"/> under this object.</summary>
    public void Apply()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            Debug.LogError(
                "[L2TreeSway] " + name + " has no Renderer, so the sway flag would be lost for this tree.");
            return;
        }

        var block = new MaterialPropertyBlock();
        for (int r = 0; r < renderers.Length; r++)
        {
            Renderer renderer = renderers[r];
            if (renderer.sharedMaterial == null ||
                !renderer.sharedMaterial.shader.name.StartsWith("L2/World/Tree", System.StringComparison.Ordinal))
            {
                continue;
            }

            renderer.GetPropertyBlock(block);
            block.SetFloat(AmplitudeId, amplitudeDegrees);
            block.SetFloat(SpeedId, frequency);
            renderer.SetPropertyBlock(block);
        }
    }

    void OnEnable() => Apply();
}
