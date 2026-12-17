using UnityEngine;
using UnityEngine.Rendering;

namespace Fineage.TerrainBsp
{
    /// <summary>
    /// Shadow cast mode for baked world BSP (<c>Brushes.prefab</c> / layer Brush).
    /// Meshes from <see cref="L2BspBrushMeshEmit"/> are double-sided; one-sided shadow
    /// casting culls half the triangles in the ShadowCaster pass and lets sun through seams.
    /// </summary>
    public static class L2BspBrushShadowCasting
    {
        public const ShadowCastingMode ModeForBakedMesh = ShadowCastingMode.TwoSided;

        public static void ApplyToRenderer(Renderer renderer)
        {
            if (renderer == null)
                return;
            renderer.shadowCastingMode = ModeForBakedMesh;
        }

        public static void ApplyToBspHierarchy(GameObject brushesRoot)
        {
            if (brushesRoot == null)
                return;
            MeshRenderer[] renderers = brushesRoot.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                    continue;
                if (!string.Equals(renderers[i].gameObject.name, "BSP", System.StringComparison.Ordinal))
                    continue;
                ApplyToRenderer(renderers[i]);
            }
        }
    }
}