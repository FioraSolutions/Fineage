using UnityEngine;

/// <summary>
/// VisibilityManager culls pawns via <see cref="Renderer.forceRenderingOff"/>; pooled instances
/// must not respawn with that flag still set (#2518).
/// </summary>
public static class PooledNpcRendererVisibility
{
    public static void ResetForSpawn(GameObject root)
    {
        if (root == null)
            return;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || !r.forceRenderingOff)
                continue;
            if (IsClickAreaRenderer(r))
                continue;
            r.forceRenderingOff = false;
        }
    }

    static bool IsClickAreaRenderer(Renderer renderer)
    {
        string n = renderer.name;
        return !string.IsNullOrEmpty(n)
            && n.IndexOf("click_area", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }
}