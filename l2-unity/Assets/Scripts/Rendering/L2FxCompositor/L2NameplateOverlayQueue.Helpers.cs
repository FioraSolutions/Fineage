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

    static void DrawNow(Item item)
    {
        if (item.Material == null || item.IndexBuffer == null || item.IndexCount <= 0 || item.Camera == null)
            return;

        item.Material.SetFloat("_ZTest", (float)(int)CompareFunction.Always);
        item.Material.SetBuffer("_GlyphBuffer", item.GlyphBuffer);
        var cmd = new CommandBuffer { name = "L2NameplateOverlayFallback" };
        RenderTexture target = item.Camera.targetTexture;
        if (target != null)
            cmd.SetRenderTarget(target);
        cmd.DrawProcedural(
            item.IndexBuffer,
            Matrix4x4.identity,
            item.Material,
            0,
            MeshTopology.Triangles,
            item.IndexCount,
            1);
        Graphics.ExecuteCommandBuffer(cmd);
    }
}
