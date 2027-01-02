using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Refs #3577: Env.int Opacity on EnchantAura shell; c_u waves keep authored emission; shell depth via clip.
/// </summary>
public sealed class WeaponEnchantGlow3577EditModeTests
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
    public void Shell_material_applies_Env_int_opacity_per_enchant_level()
    {
        Assert.IsTrue(EnchantEffectTable.TryGetRow(4, out EnchantEffectRow lv4));
        Assert.IsTrue(EnchantEffectTable.TryGetRow(10, out EnchantEffectRow lv10));

        Material m4 = WeaponGlowView.GetOrCreateSharedShellMaterial(4, EnchantEffectModulation.Resolve(lv4));
        Material m10 = WeaponGlowView.GetOrCreateSharedShellMaterial(10, EnchantEffectModulation.Resolve(lv10));
        Assert.IsNotNull(m4);
        Assert.IsNotNull(m10);
        Assert.AreEqual(0.1f, m4.GetFloat("_Opacity"), 1e-4f);
        Assert.AreEqual(0.7f, m10.GetFloat("_Opacity"), 1e-4f);
        Assert.Greater(m10.GetFloat("_Opacity"), m4.GetFloat("_Opacity"));
    }

    [Test]
    public void Shell_gpu_brightness_increases_with_Env_int_opacity_at_plus_4_7_and_16()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Skipped under -nographics (no GPU device).");

        Assert.IsNotNull(WeaponGlowView.GetOrBuildAuraCubemap());

        var camGo = new GameObject("shell-brightness-cam");
        _cleanup.Add(camGo);
        Camera cam = camGo.AddComponent<Camera>();
        cam.transform.position = new Vector3(0f, 1.2f, -2.5f);
        cam.transform.LookAt(new Vector3(0f, 0f, 0.4f));
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 1 << 30;

        float b4 = RenderShellLuma(cam, 4);
        float b7 = RenderShellLuma(cam, 7);
        float b16 = RenderShellLuma(cam, 16);

        Assert.Greater(b4, 0f, "+4 shell must still render visibly at table Opacity");
        Assert.Greater(b7, b4, "+7 shell must be brighter than +4 at table Opacity");
        Assert.Greater(b16, b7, "+16 shell must be brighter than +7 at table Opacity");
    }

    [Test]
    public void WeaponGlowView_keeps_authored_c_u_emission_when_enchant_level_changes()
    {
        Dictionary<int, WeaponGlowSpec> specs = LoadWeapongrpSpecs();
        Assert.IsTrue(specs.TryGetValue(2500, out WeaponGlowSpec spec));

        var go = new GameObject("weapon-glow-3577-level");
        _cleanup.Add(go);
        WeaponGlowView view = go.AddComponent<WeaponGlowView>();

        view.Apply(WeaponGlowResolver.Resolve(spec, 7));
        Assert.AreEqual(4, ReadEmitterCps(view), "authored c_u CPS at +7");
        Assert.AreEqual(8, ReadEmitterMax(view), "authored c_u max at +7");
        float shellOp7 = view.ShellChild.GetComponent<MeshRenderer>().sharedMaterial.GetFloat("_Opacity");

        view.Apply(WeaponGlowResolver.Resolve(spec, 16));
        Assert.AreEqual(4, ReadEmitterCps(view), "CPS unchanged after +7 -> +16");
        Assert.AreEqual(8, ReadEmitterMax(view), "max unchanged after +7 -> +16");
        float shellOp16 = view.ShellChild.GetComponent<MeshRenderer>().sharedMaterial.GetFloat("_Opacity");
        Assert.Greater(shellOp16, shellOp7);

        view.Apply(WeaponGlowResolver.Resolve(spec, 7));
        Assert.AreEqual(4, ReadEmitterCps(view), "CPS unchanged after +16 -> +7");
        Assert.AreEqual(8, ReadEmitterMax(view), "max unchanged after +16 -> +7");
        Assert.AreEqual(shellOp7, view.ShellChild.GetComponent<MeshRenderer>().sharedMaterial.GetFloat("_Opacity"), 1e-4f);
    }

    static int ReadEmitterCps(WeaponGlowView view)
    {
        ParticleGroupV2 g = view.LiveEffect.GetComponentInChildren<ParticleGroupV2>(true);
        Assert.IsNotNull(g);
        FieldInfo f = typeof(ParticleGroupV2).GetField("_countPerSecond", BindingFlags.Instance | BindingFlags.NonPublic);
        return (int)f.GetValue(g);
    }

    static int ReadEmitterMax(WeaponGlowView view)
    {
        ParticleGroupV2 g = view.LiveEffect.GetComponentInChildren<ParticleGroupV2>(true);
        Assert.IsNotNull(g);
        FieldInfo f = typeof(ParticleGroupV2).GetField("_maxCount", BindingFlags.Instance | BindingFlags.NonPublic);
        return (int)f.GetValue(g);
    }

    float RenderShellLuma(Camera cam, int level)
    {
        Assert.IsTrue(EnchantEffectTable.TryGetRow(level, out EnchantEffectRow row));
        Material mat = WeaponGlowView.GetOrCreateSharedShellMaterial(level, EnchantEffectModulation.Resolve(row));
        Assert.IsNotNull(mat);
        Assert.AreEqual(row.Opacity, mat.GetFloat("_Opacity"), 1e-4f, "must use table Opacity, not override");

        Mesh mesh = WeaponGlowView.LoadShellMesh();
        Assert.IsNotNull(mesh);

        var go = new GameObject("rangesample-brightness");
        go.layer = 30;
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;

        var rt = new RenderTexture(64, 64, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        _cleanup.Add(rt);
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
            _cleanup.Add(read);
            Object.DestroyImmediate(go);
            cam.targetTexture = null;
            return c.r + c.g + c.b;
        }
        finally
        {
            RenderTexture.active = prev;
        }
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
                if (WeaponGlowSpec.TryParseInterludeRow(cols, out WeaponGlowSpec row) && row.ItemId > 0)
                    map[row.ItemId] = row;
            }
        }
        return map;
    }
}