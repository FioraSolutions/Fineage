using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// #2929: the enchant glow shell (L2/Effects/EnchantAura, ZWrite On, queue 3001) is transparent but writes depth.
/// Nameplates are flushed after the transparent pass and depth-test against camera depth, so the shell's depth
/// cuts the nameplate text of NPCs/characters standing behind it. Nameplates must test against the scene depth
/// as it was before transparent objects: visible through the glow, still hidden behind opaque walls.
/// </summary>
public sealed class NameplateOpaqueDepth2929EditModeTests
{
    const int Size = 128;
    readonly List<Object> _cleanup = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        L2FxCompositorRuntime.SetPreferGpuQueue(false);
        L2FxGpuDrawQueue.Clear();
        L2NameplateOverlayQueue.Clear();
        foreach (Object o in _cleanup)
            if (o != null)
                Object.DestroyImmediate(o);
        _cleanup.Clear();
    }

    [Test]
    public void EnchantAura_keeps_world_depth_write_and_queue_3001()
    {
        Shader shader = Shader.Find(WeaponGlowView.EnchantAuraShaderName);
        Assert.IsNotNull(shader, "Missing shader " + WeaponGlowView.EnchantAuraShaderName);
        var mat = new Material(shader);
        _cleanup.Add(mat);
        Assert.AreEqual(3001, mat.renderQueue, "EnchantAura shader queue must stay Transparent+1 (3001)");
        Assert.AreEqual(3001, WeaponGlowView.ShellRenderQueue, "WeaponGlowView shell queue must stay 3001");
    }

    [Test]
    public void Nameplate_is_visible_through_transparent_zwrite_glow_and_hidden_behind_opaque_wall()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Skipped under -nographics (no GPU device).");

        Color32[] control = RenderScene(occluders: false);
        Color32 ctl = control[(Size / 2) * Size + 3 * Size / 4];
        Assert.Greater(ctl.g, 192, "control: nameplate with no occluder in front must be drawn, got " + ctl);

        Color32[] px = RenderScene(occluders: true);

        // Left half: opaque wall in front of the nameplate anchor -> nameplate must stay hidden.
        Color32 behindWall = px[(Size / 2) * Size + Size / 4];
        // Right half: EnchantAura-style transparent ZWrite quad in front of the anchor -> nameplate must be visible.
        Color32 behindGlow = px[(Size / 2) * Size + 3 * Size / 4];

        Assert.Less(behindWall.g, 64,
            "nameplate behind the opaque wall must stay occluded, got " + behindWall);
        Assert.Greater(behindGlow.g, 192,
            "nameplate behind the transparent ZWrite glow must be fully visible, got " + behindGlow);
    }

    // EnchantAura keeps ZWrite On: proven on the GPU. The shell is drawn with colour writes off, so it only writes
    // depth; geometry drawn after it (queue 3002, ZTest LEqual) behind the shell must be rejected by that depth.
    [Test]
    public void EnchantAura_writes_depth_that_occludes_later_geometry_behind_it()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Skipped under -nographics (no GPU device).");

        Shader auraShader = Shader.Find(WeaponGlowView.EnchantAuraShaderName);
        Assert.IsNotNull(auraShader, "Missing shader " + WeaponGlowView.EnchantAuraShaderName);

        float withoutShell = RenderLaterQuadBehind(null);
        Material aura = new Material(auraShader);
        _cleanup.Add(aura);
        aura.renderQueue = WeaponGlowView.ShellRenderQueue;
        aura.SetColor("_Color1", new Color(0.25f, 0.35f, 0.55f, 1f));
        aura.SetColor("_Color2", new Color(0.25f, 0.35f, 0.55f, 1f));
        aura.SetFloat("_Opacity", 1f);
        float withShell = RenderLaterQuadBehind(aura);

        Assert.Greater(withoutShell, 0.75f, "control: later quad visible without the shell, green=" + withoutShell);
        Assert.Less(withShell, 0.25f,
            "EnchantAura must write depth so later geometry behind the shell is occluded, green=" + withShell);
    }

    float RenderLaterQuadBehind(Material shell)
    {
        var camGo = new GameObject("np2929-zwrite-cam");
        _cleanup.Add(camGo);
        Camera cam = camGo.AddComponent<Camera>();
        cam.transform.position = Vector3.zero;
        cam.transform.rotation = Quaternion.identity;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 1 << 30;
        var rt = new RenderTexture(64, 64, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        _cleanup.Add(rt);
        cam.targetTexture = rt;

        GameObject shellGo = null;
        if (shell != null)
        {
            shellGo = MakeQuad("np2929-zwrite-shell", new Vector3(0f, 0f, 5f), new Vector3(20f, 20f, 1f), shell);
        }

        Material later = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        _cleanup.Add(later);
        later.SetColor("_BaseColor", Color.green);
        later.renderQueue = WeaponGlowView.ShellRenderQueue + 1;
        MakeQuad("np2929-zwrite-later", new Vector3(0f, 0f, 8f), new Vector3(20f, 20f, 1f), later);

        cam.Render();

        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false, true);
        tex.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        float g = tex.GetPixel(32, 32).g;
        Object.DestroyImmediate(tex);
        cam.targetTexture = null;
        if (shellGo != null)
            shellGo.SetActive(false);
        return g;
    }

    // Unit tests for the depth-source choice: only a snapshot of the same camera and the same frame may be used.
    [Test]
    public void Resolve_uses_snapshot_of_same_camera_and_same_frame()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Skipped under -nographics (no GPU device).");
        RTHandle live = AllocDepth("np2929-live");
        RTHandle snap = AllocDepth("np2929-snap");
        Assert.AreSame(snap, L2NameplateDepthSource.Resolve(live, snap, 11, 100, 11, 100));
    }

    [Test]
    public void Resolve_falls_back_to_camera_depth_without_snapshot()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Skipped under -nographics (no GPU device).");
        RTHandle live = AllocDepth("np2929-live");
        Assert.AreSame(live, L2NameplateDepthSource.Resolve(live, null, 11, 100, 11, 100));
    }

    [Test]
    public void Resolve_rejects_snapshot_of_another_camera()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Skipped under -nographics (no GPU device).");
        RTHandle live = AllocDepth("np2929-live");
        RTHandle snap = AllocDepth("np2929-snap");
        Assert.AreSame(live, L2NameplateDepthSource.Resolve(live, snap, 12, 100, 11, 100));
    }

    [Test]
    public void Resolve_rejects_snapshot_from_a_stale_frame()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Skipped under -nographics (no GPU device).");
        RTHandle live = AllocDepth("np2929-live");
        RTHandle snap = AllocDepth("np2929-snap");
        Assert.AreSame(live, L2NameplateDepthSource.Resolve(live, snap, 11, 99, 11, 100));
    }

    RTHandle AllocDepth(string name)
    {
        var rt = new RenderTexture(16, 16, 24, RenderTextureFormat.Depth) { name = name };
        RTHandle h = RTHandles.Alloc(rt);
        _cleanup.Add(h.rt);
        _handles.Add(h);
        return h;
    }

    readonly List<RTHandle> _handles = new List<RTHandle>();

    [Test]
    public void Nameplate_depth_snapshot_matches_msaa_camera_target(
        [Values(2, 4, 8)] int msaa)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Skipped under -nographics (no GPU device).");
        var probe = new RenderTextureDescriptor(Size, Size, RenderTextureFormat.ARGB32, 24) { msaaSamples = msaa };
        int supported = SystemInfo.GetRenderTextureSupportedMSAASampleCount(probe);
        if (supported < msaa)
            Assert.Ignore("MSAA " + msaa + "x is not supported on this device (max " + supported + "x).");

        Color32[] control = RenderScene(occluders: false, msaa: msaa);
        Color32 ctl = control[(Size / 2) * Size + 3 * Size / 4];
        Assert.Greater(ctl.g, 192, "control MSAA " + msaa + ": nameplate must be drawn, got " + ctl);

        Color32[] px = RenderScene(occluders: true, msaa: msaa);
        Color32 behindWall = px[(Size / 2) * Size + Size / 4];
        Color32 behindGlow = px[(Size / 2) * Size + 3 * Size / 4];
        Assert.Less(behindWall.g, 64, "MSAA " + msaa + ": nameplate behind opaque wall must stay occluded, got " + behindWall);
        Assert.Greater(behindGlow.g, 192, "MSAA " + msaa + ": nameplate behind transparent ZWrite glow must be visible, got " + behindGlow);
    }

    Color32[] RenderScene(bool occluders, int msaa = 1)
    {
        var camGo = new GameObject("np2929-cam");
        _cleanup.Add(camGo);
        Camera cam = camGo.AddComponent<Camera>();
        cam.transform.position = Vector3.zero;
        cam.transform.rotation = Quaternion.identity;
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 1 << 30;
        cam.allowMSAA = msaa > 1;

        var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
        {
            antiAliasing = msaa
        };
        _cleanup.Add(rt);
        cam.targetTexture = rt;

        // Opaque wall on the left half, 5 m in front of the camera.
        Material opaque = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        _cleanup.Add(opaque);
        opaque.SetColor("_BaseColor", new Color(0.2f, 0f, 0f, 1f));
        if (occluders)
        MakeQuad("np2929-wall", new Vector3(-2.5f, 0f, 5f), new Vector3(5f, 10f, 1f), opaque);

        // Enchant glow shell: real EnchantAura shader (additive, ZWrite On), queue 3001, on the right half.
        Shader auraShader = Shader.Find(WeaponGlowView.EnchantAuraShaderName);
        Assert.IsNotNull(auraShader, "Missing shader " + WeaponGlowView.EnchantAuraShaderName);
        Material aura = new Material(auraShader);
        _cleanup.Add(aura);
        aura.SetColor("_Color1", new Color(0.25f, 0.35f, 0.55f, 1f));
        aura.SetColor("_Color2", new Color(0.25f, 0.35f, 0.55f, 1f));
        aura.SetFloat("_Opacity", 1f);
        aura.renderQueue = WeaponGlowView.ShellRenderQueue;
        if (occluders)
        MakeQuad("np2929-glow", new Vector3(2.5f, 0f, 5f), new Vector3(5f, 10f, 1f), aura);

        // Nameplate: one green quad across the whole screen, anchored 10 m away (behind wall and glow).
        var batch = new L2NameplateScreenBatch();
        Texture2D white = Texture2D.whiteTexture;
        batch.EnsureMaterial(white);
        batch.BeginFrame();
        float depth = L2NameplateScreenBatch.ClipNdcZ(cam, new Vector3(0f, 0f, 10f));
        batch.AppendQuad(0f, 0f, Size, Size, depth, Size, Color.green, snapPixels: false);

        System.Action<ScriptableRenderContext, Camera> OnBegin = null;
        OnBegin = (ctx, c) =>
        {
            if (c != cam)
                return;
            L2FxCompositorRuntime.SetPreferGpuQueue(true);
            batch.UploadAndDraw(cam);
        };
        RenderPipelineManager.beginCameraRendering += OnBegin;
        try
        {
            cam.Render();
        }
        finally
        {
            RenderPipelineManager.beginCameraRendering -= OnBegin;
        }

        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
        tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        Color32[] pixels = tex.GetPixels32();
        Object.DestroyImmediate(tex);
        // batch.Dispose() calls Object.Destroy on its material, which is invalid in EditMode; drop the reference.
        cam.targetTexture = null;
        return pixels;
    }

    GameObject MakeQuad(string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        _cleanup.Add(go);
        go.name = name;
        go.layer = 30;
        go.transform.position = pos;
        go.transform.localScale = scale;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }
}
