using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Refs #2902: weapon EnchantAura must not facet or wash out c_u +7 waves.
/// </summary>
public sealed class WeaponEnchantGlow2902EditModeTests
{
    readonly List<Object> _cleanup = new List<Object>();

    [SetUp]
    public void SetUp()
    {
        string envPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Env_EnchantEffect_interlude.txt");
        Assert.IsTrue(EnchantEffectTable.TryLoadFile(envPath), "Missing Env_EnchantEffect_interlude.txt");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in _cleanup)
            if (o != null)
                Object.DestroyImmediate(o);
        _cleanup.Clear();
    }

    [Test]
    public void EnchantAura_shader_samples_camera_env_map_per_pixel()
    {
        string shaderPath = "Assets/Resources/Data/Shaders/Effects/EnchantAura.shader";
        string text = File.ReadAllText(shaderPath);
        StringAssert.Contains("EnchantAuraCameraEnv", text);
        StringAssert.Contains("float3 env = EnchantAuraCameraEnv", text);
        StringAssert.DoesNotContain("OUT.env", text, "env coords must not be computed only in the vertex stage");
    }

    [Test]
    public void WeaponGlowView_raises_c_u_render_queue_above_shell_on_apply()
    {
        Dictionary<int, WeaponGlowSpec> specs = LoadWeapongrpSpecs();
        Assert.IsTrue(specs.TryGetValue(2500, out WeaponGlowSpec spec));
        ResolvedWeaponGlow state = WeaponGlowResolver.Resolve(spec, 10);
        Assert.IsTrue(state.ShowEffect && state.ShowShell);

        var go = new GameObject("weapon-glow-2902");
        _cleanup.Add(go);
        WeaponGlowView view = go.AddComponent<WeaponGlowView>();
        view.Apply(state);

        Assert.IsNotNull(view.LiveEffect);
        foreach (Renderer r in view.LiveEffect.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material m in r.materials)
            {
                if (m == null)
                    continue;
                Assert.AreEqual(
                    WeaponGlowView.EffectRenderQueue,
                    m.renderQueue,
                    r.name + " material " + m.name);
                Assert.AreEqual(0f, m.GetFloat("_ZWrite"), 1e-4f, r.name + " ZWrite off");
                Assert.AreEqual((float)BlendMode.One, m.GetFloat("_SrcBlend"), 1e-4f);
                Assert.AreEqual((float)BlendMode.One, m.GetFloat("_DstBlend"), 1e-4f);
            }
        }

        Material shellMat = view.ShellChild.GetComponent<MeshRenderer>().sharedMaterial;
        Assert.AreEqual(WeaponGlowView.ShellRenderQueue, shellMat.renderQueue);
        Assert.Less(shellMat.renderQueue, WeaponGlowView.EffectRenderQueue);
    }

    [Test]
    public void Mirrored_dual_shell_poses_yield_matching_camera_env_on_symmetric_normals()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Skipped under -nographics (no GPU device).");

        Shader shader = Shader.Find(WeaponGlowView.EnchantAuraShaderName);
        Assert.IsNotNull(shader);

        Assert.IsNotNull(WeaponGlowView.GetOrBuildAuraCubemap());

        var camGo = new GameObject("dual-env-cam");
        _cleanup.Add(camGo);
        Camera cam = camGo.AddComponent<Camera>();
        cam.transform.position = new Vector3(0f, 1.2f, -2.5f);
        cam.transform.LookAt(new Vector3(0f, 0f, 0.4f));
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 1 << 30;

        Assert.IsTrue(EnchantEffectTable.TryGetRow(10, out EnchantEffectRow row));
        Material mat = WeaponGlowView.GetOrCreateSharedShellMaterial(10, EnchantEffectModulation.Resolve(row));
        Assert.IsNotNull(mat);

        Color leftCenter = RenderShellCenter(cam, mat, new Vector3(-0.35f, 0f, 0f), Quaternion.identity);
        Color rightCenter = RenderShellCenter(
            cam,
            mat,
            new Vector3(0.35f, 0f, 0f),
            Quaternion.Euler(0f, 180f, 0f));

        const float tol = 3f / 255f;
        Assert.AreEqual(leftCenter.r, rightCenter.r, tol, "dual shell env R should match at symmetric poses");
        Assert.AreEqual(leftCenter.g, rightCenter.g, tol, "dual shell env G should match at symmetric poses");
        Assert.AreEqual(leftCenter.b, rightCenter.b, tol, "dual shell env B should match at symmetric poses");
    }

    static Dictionary<int, WeaponGlowSpec> LoadWeapongrpSpecs()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Weapongrp_interlude.txt");
        Assert.IsTrue(File.Exists(path), "Missing Weapongrp_interlude.txt at " + path);
        var map = new Dictionary<int, WeaponGlowSpec>();
        using (var reader = new StreamReader(path))
        {
            reader.ReadLine();
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                string[] cols = line.Split('\t');
                if (WeaponGlowSpec.TryParseInterludeRow(cols, out WeaponGlowSpec spec) && spec.ItemId > 0)
                    map[spec.ItemId] = spec;
            }
        }
        return map;
    }

    static Color RenderShellCenter(Camera cam, Material mat, Vector3 position, Quaternion rotation)
    {
        Mesh mesh = WeaponGlowView.LoadShellMesh();
        Assert.IsNotNull(mesh);

        var go = new GameObject("rangesample-probe");
        go.layer = 30;
        go.transform.SetPositionAndRotation(position, rotation);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;

        var rt = new RenderTexture(64, 64, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture prev = RenderTexture.active;
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var read = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
            read.Apply();
            Color c = read.GetPixel(32, 32);
            Object.DestroyImmediate(read);
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(rt);
            cam.targetTexture = null;
            return c;
        }
        finally
        {
            RenderTexture.active = prev;
        }
    }
}