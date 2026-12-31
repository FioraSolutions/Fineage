using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class L2NameplateOverlayQueue
{
    public static void FlushImmediateFallback()
    {
        for (int i = 0; i < s_Items.Count; i++)
            DrawNow(s_Items[i]);
        s_Items.Clear();
    }

    /// <summary>True when a nameplate batch of <paramref name="camera"/> is queued for the late overlay flush.</summary>
    public static bool HasQueuedFor(Camera camera)
    {
        for (int i = 0; i < s_Items.Count; i++)
        {
            if (s_Items[i].Camera == camera)
                return true;
        }

        return false;
    }

    public static void Clear()
    {
        s_Items.Clear();
    }

    /// <summary>
    /// MSAA offscreen targets skip the compositor flush path; draw nameplates in the batch upload (#2929 EditMode / preview cameras).
    /// </summary>
    public static bool RequiresImmediateDraw(Camera camera)
    {
        RenderTexture rt = camera != null ? camera.targetTexture : null;
        return rt != null && rt.antiAliasing > 1;
    }

    static void DrawNow(Item item)
    {
        if (item.Material == null || item.IndexBuffer == null || item.IndexCount <= 0)
            return;

        item.Material.SetFloat("_ZTest", (float)(int)CompareFunction.Always);
        item.Material.SetBuffer("_GlyphBuffer", item.GlyphBuffer);
        var rp = new RenderParams(item.Material)
        {
            worldBounds = DrawBounds,
            camera = item.Camera,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
            layer = 0
        };
        Graphics.RenderPrimitivesIndexed(
            rp,
            MeshTopology.Triangles,
            item.IndexBuffer,
            item.IndexCount,
            0,
            1);
    }
}
