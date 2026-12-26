using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine;

public sealed partial class L2YebisPostRenderPass
{
    public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
    {
        EnsureTargets(renderingData.cameraData);
    }

    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        if (_material == null)
        {
            L2NameplateOverlayQueue.FlushImmediateFallback();
            L2YebisPostRuntime.WillFlushNameplates = false;
            return;
        }

        EnsureTargets(renderingData.cameraData);
        if (_temp == null)
        {
            L2NameplateOverlayQueue.FlushImmediateFallback();
            L2YebisPostRuntime.WillFlushNameplates = false;
            return;
        }

        RTHandle cameraColor = renderingData.cameraData.renderer.cameraColorTargetHandle;
        if (cameraColor == null)
        {
            L2NameplateOverlayQueue.FlushImmediateFallback();
            L2YebisPostRuntime.WillFlushNameplates = false;
            return;
        }

        CommandBuffer cmd = CommandBufferPool.Get("L2 Yebis Post");
        using (new ProfilingScope(cmd, Sampler))
            ExecuteYebis(cmd, cameraColor, renderingData.cameraData, renderingData.cameraData.renderer.cameraDepthTargetHandle);
        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
        L2YebisPostRuntime.WillFlushNameplates = false;
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        if (_material == null)
        {
            L2NameplateOverlayQueue.FlushImmediateFallback();
            L2YebisPostRuntime.WillFlushNameplates = false;
            return;
        }

        UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
        UniversalResourceData resources = frameData.Get<UniversalResourceData>();
        EnsureTargets(cameraData);

        TextureHandle color = resources.activeColorTexture;
        if (!color.IsValid() || _temp == null)
        {
            L2NameplateOverlayQueue.FlushImmediateFallback();
            L2YebisPostRuntime.WillFlushNameplates = false;
            return;
        }

        TextureHandle depth = resources.activeDepthTexture;
        using (IUnsafeRenderGraphBuilder builder =
               renderGraph.AddUnsafePass<YebisPassData>("L2 Yebis Post", out YebisPassData passData, Sampler))
        {
            passData.color = color;
            passData.depth = depth;
            passData.hasDepth = depth.IsValid();
            passData.pass = this;
            passData.cameraData = cameraData;
            TextureHandle nameplateDepth = depth;
            Camera snapshotCamera = cameraData.camera;
            if (snapshotCamera != null && frameData.Contains<L2NameplateDepthFrameData>())
            {
                L2NameplateDepthFrameData snapshot = frameData.Get<L2NameplateDepthFrameData>();
                int cameraId = snapshotCamera.GetInstanceID();
                nameplateDepth = L2NameplateDepthSource.Resolve(
                    depth, snapshot.Snapshot, snapshot.CameraId, snapshot.Frame, cameraId, Time.frameCount);
            }
            passData.nameplateDepth = nameplateDepth;
            passData.hasNameplateDepth = nameplateDepth.IsValid();

            builder.UseTexture(color, AccessFlags.ReadWrite);
            if (passData.hasDepth)
                builder.UseTexture(depth, AccessFlags.ReadWrite);
            if (passData.hasNameplateDepth && !nameplateDepth.Equals(depth))
                builder.UseTexture(nameplateDepth, AccessFlags.Read);
            // Persistent working buffers are written via RTHandle fields inside ExecuteYebis.
            builder.AllowPassCulling(false);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (YebisPassData data, UnsafeGraphContext context) =>
            {
                CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                RTHandle depthRt = data.hasDepth ? (RTHandle)data.depth : null;
                RTHandle nameplateDepthRt = data.hasNameplateDepth ? (RTHandle)data.nameplateDepth : null;
                data.pass.ExecuteYebis(cmd, data.color, data.cameraData, depthRt, nameplateDepthRt);
            });
        }

        L2YebisPostRuntime.WillFlushNameplates = false;
    }
}
