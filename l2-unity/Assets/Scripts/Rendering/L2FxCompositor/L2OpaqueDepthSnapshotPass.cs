using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.Universal.Internal;

/// <summary>
/// #2929: copies the camera depth at <see cref="RenderPassEvent.BeforeRenderingTransparents"/> (after opaque geometry,
/// terrain, characters, weapons and the sky layers, all of which are either opaque or ZWrite Off) into a depth texture
/// with the same size, depth format and MSAA sample count. Nameplates flushed after post-processing depth-test against
/// this snapshot, so transparent objects that write depth (enchant glow shell, queue 3001) no longer cut them, while
/// opaque walls and terrain still hide them.
/// </summary>
public sealed class L2OpaqueDepthSnapshotPass : ScriptableRenderPass
{
    readonly L2NameplateDepthSnapshotStore _store;
    readonly CopyDepthPass _copyDepth;

    public L2OpaqueDepthSnapshotPass(L2NameplateDepthSnapshotStore store)
    {
        _store = store;
        renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
        Shader copyDepthShader = Shader.Find("Hidden/Universal Render Pipeline/CopyDepth");
        if (copyDepthShader == null)
            Debug.LogError("[L2OpaqueDepthSnapshotPass] Missing shader Hidden/Universal Render Pipeline/CopyDepth; nameplates keep testing against live camera depth.");
        _copyDepth = new CopyDepthPass(RenderPassEvent.BeforeRenderingTransparents, copyDepthShader, false, true,
            customPassName: "L2 Nameplate Opaque Depth Snapshot");
    }

    public void Dispose()
    {
        _copyDepth?.Dispose();
    }

    static bool ShouldSnapshot(Camera camera)
    {
        if (camera == null)
            return false;
        if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.VR)
            return false;
        // Nameplates are enqueued at beginCameraRendering, before any render pass of this camera runs.
        return L2NameplateOverlayQueue.HasQueuedFor(camera);
    }

    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        Camera camera = renderingData.cameraData.camera;
        if (_store == null || camera == null)
            return;

        int cameraId = camera.GetInstanceID();
        _store.Invalidate(cameraId);

        if (!ShouldSnapshot(camera))
            return;

        RTHandle cameraDepth = renderingData.cameraData.renderer.cameraDepthTargetHandle;
        if (cameraDepth == null || cameraDepth.rt == null)
            return;

        RenderTextureDescriptor descriptor = cameraDepth.rt.descriptor;
        if (descriptor.depthStencilFormat == UnityEngine.Experimental.Rendering.GraphicsFormat.None)
            return;

        RTHandle snapshot = _store.GetOrAllocate(cameraId, descriptor);
        if (snapshot == null || snapshot.rt == null)
            return;

        CommandBuffer cmd = CommandBufferPool.Get("L2 Nameplate Opaque Depth Snapshot");
        _copyDepth.Setup(cameraDepth, snapshot);
        _copyDepth.OnCameraSetup(cmd, ref renderingData);
        context.ExecuteCommandBuffer(cmd);
        cmd.Clear();
        _copyDepth.Execute(context, ref renderingData);
        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
        _store.MarkWritten(cameraId, Time.frameCount);
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
        Camera camera = cameraData.camera;
        L2NameplateDepthFrameData snapshotData = frameData.GetOrCreate<L2NameplateDepthFrameData>();
        snapshotData.Reset();

        if (!ShouldSnapshot(camera))
            return;

        UniversalResourceData resources = frameData.Get<UniversalResourceData>();
        TextureHandle depth = resources.activeDepthTexture;
        if (!depth.IsValid())
            return;

        TextureDesc desc = depth.GetDescriptor(renderGraph);
        desc.name = "_L2NameplateOccluderDepth";
        desc.clearBuffer = false;
        desc.filterMode = FilterMode.Point;
        TextureHandle snapshot = renderGraph.CreateTexture(desc);

        _copyDepth.Render(renderGraph, frameData, snapshot, depth, false, "L2 Nameplate Opaque Depth Snapshot");

        snapshotData.Snapshot = snapshot;
        snapshotData.CameraId = camera.GetInstanceID();
        snapshotData.Frame = Time.frameCount;
    }
}
