using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class L2NameplateScreenBatch : IDisposable
{
    /// <summary>
    /// Clip-space NDC z for a world point, pulled slightly toward the camera so
    /// the label does not z-fight the owner's mesh.
    /// <para>
    /// The value is written straight into <c>SV_POSITION.z</c>, so it has to be the platform's clip z, not the
    /// GL-style one <see cref="Camera.projectionMatrix"/> returns: on D3D/Vulkan/Metal the buffer is reversed-Z and
    /// the range is [0,1] with 1 at the near plane. <see cref="GL.GetGPUProjectionMatrix"/> applies that conversion;
    /// feeding the raw matrix made every label pass or fail depth against a value the depth buffer never holds.
    /// </para>
    /// </summary>
    public static float ClipNdcZ(Camera cam, Vector3 world)
    {
        if (cam == null)
            return 0.5f;

        Vector3 camPos = cam.transform.position;
        Vector3 toCam = camPos - world;
        float dist = toCam.magnitude;
        if (dist > 0.01f)
            world += toCam * (WorldGrounding.NameplateDepthBiasMeters / dist);

        Matrix4x4 viewProjection = GL.GetGPUProjectionMatrix(cam.projectionMatrix, renderIntoTexture: false)
                                   * cam.worldToCameraMatrix;
        Vector4 clip = viewProjection * new Vector4(world.x, world.y, world.z, 1f);
        if (Mathf.Abs(clip.w) < 1e-5f)
            return 0.5f;
        return clip.z / clip.w;
    }

    /// <summary>
    /// Depth comparison the nameplate overlay needs against the scene depth target.
    /// <para>
    /// ShaderLab's <c>ZTest</c> is a semantic comparison — <see cref="CompareFunction.LessEqual"/> means "nearer than
    /// or level with what is already there" — and Unity rewrites it to the native comparison the bound depth buffer
    /// needs (it becomes GEqual on a reversed-Z Metal/D3D/Vulkan buffer). Picking the compare by hand from
    /// <see cref="SystemInfo.usesReversedZBuffer"/> therefore flipped it a second time: on Metal <c>GreaterEqual</c>
    /// turned into a raw LEqual, which keeps the label only where the world is *behind* it. Names disappeared in clear
    /// view and came back only inside solid geometry (where the depth target holds the near clear value). The clip z
    /// in <see cref="ClipNdcZ"/> is the GPU-convention value the engine already flips against, so the compare must stay
    /// the plain semantic near test on every platform.
    /// </para>
    /// </summary>
    public static CompareFunction DepthCompareFunction => CompareFunction.LessEqual;

    public void BeginFrame()
    {
        _pixelVerts.Clear();
        _uvs.Clear();
        _colors.Clear();
        _indices.Clear();
        _glyphs.Clear();
        _drawIndexCount = 0;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ReleaseBuffers();

        if (_material != null)
        {
            UnityEngine.Object.Destroy(_material);
            _material = null;
        }
    }
}
