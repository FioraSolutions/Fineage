using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

/// <summary>
/// #2929: nameplates are flushed after transparent objects, and some transparent effects (the enchant glow shell,
/// drop meshes, actor env add) write depth. Testing nameplates against the live camera depth lets those effects cut
/// nameplate text. The depth of the scene as it was before transparent objects is snapshotted per camera and per frame
/// and used as the nameplate depth source instead.
/// </summary>
public static class L2NameplateDepthSource
{
    /// <summary>
    /// Picks the depth a nameplate flush depth-tests against: the pre-transparent snapshot when it belongs to the
    /// same camera and the same frame, otherwise the live camera depth (previous behaviour).
    /// </summary>
    public static RTHandle Resolve(
        RTHandle cameraDepth,
        RTHandle snapshot,
        int snapshotCameraId,
        int snapshotFrame,
        int cameraId,
        int frame)
    {
        if (snapshot == null || snapshot.rt == null)
            return cameraDepth;
        if (snapshotCameraId != cameraId || snapshotFrame != frame)
            return cameraDepth;
        return snapshot;
    }

    /// <summary>RenderGraph flavour of <see cref="Resolve"/>: same camera and same frame required.</summary>
    public static TextureHandle Resolve(
        TextureHandle cameraDepth,
        TextureHandle snapshot,
        int snapshotCameraId,
        int snapshotFrame,
        int cameraId,
        int frame)
    {
        if (!snapshot.IsValid())
            return cameraDepth;
        if (snapshotCameraId != cameraId || snapshotFrame != frame)
            return cameraDepth;
        return snapshot;
    }
}

/// <summary>
/// Per-frame RenderGraph record of the pre-transparent depth snapshot. Lives in the frame's ContextContainer,
/// which URP resets for every camera, so no camera can see another camera's snapshot.
/// </summary>
public sealed class L2NameplateDepthFrameData : ContextItem
{
    public TextureHandle Snapshot;
    public int CameraId;
    public int Frame = -1;

    public override void Reset()
    {
        Snapshot = TextureHandle.nullHandle;
        CameraId = 0;
        Frame = -1;
    }
}

/// <summary>
/// Compatibility-mode (non-RenderGraph) record of the pre-transparent depth snapshots, owned by the renderer feature.
/// One slot per camera; a slot is only used by the camera and frame that wrote it.
/// </summary>
public sealed class L2NameplateDepthSnapshotStore
{
    sealed class Slot
    {
        public RTHandle Depth;
        public int Frame = -1;
    }

    readonly System.Collections.Generic.Dictionary<int, Slot> _slots =
        new System.Collections.Generic.Dictionary<int, Slot>();

    public RTHandle GetOrAllocate(int cameraId, RenderTextureDescriptor descriptor)
    {
        if (!_slots.TryGetValue(cameraId, out Slot slot))
        {
            slot = new Slot();
            _slots.Add(cameraId, slot);
        }

        descriptor.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None;
        UnityEngine.Rendering.Universal.RenderingUtils.ReAllocateIfNeeded(
            ref slot.Depth,
            descriptor,
            FilterMode.Point,
            TextureWrapMode.Clamp,
            name: "_L2NameplateOccluderDepth");
        return slot.Depth;
    }

    public void MarkWritten(int cameraId, int frame)
    {
        if (_slots.TryGetValue(cameraId, out Slot slot))
            slot.Frame = frame;
    }

    public void Invalidate(int cameraId)
    {
        if (_slots.TryGetValue(cameraId, out Slot slot))
            slot.Frame = -1;
    }

    /// <summary>Depth the nameplate flush of <paramref name="camera"/> must test against.</summary>
    public RTHandle ResolveForNameplates(RTHandle cameraDepth, Camera camera)
    {
        if (camera == null)
            return cameraDepth;

        int cameraId = camera.GetInstanceID();
        if (!_slots.TryGetValue(cameraId, out Slot slot))
            return cameraDepth;

        return L2NameplateDepthSource.Resolve(
            cameraDepth,
            slot.Depth,
            cameraId,
            slot.Frame,
            cameraId,
            Time.frameCount);
    }

    public void Release()
    {
        foreach (Slot slot in _slots.Values)
            slot.Depth?.Release();
        _slots.Clear();
    }
}
