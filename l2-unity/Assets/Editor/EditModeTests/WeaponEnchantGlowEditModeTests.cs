using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 12 EditMode tests for FIN-482 (Interlude weapon enchant glow parity).
/// </summary>
public sealed class WeaponEnchantGlowEditModeTests
{
    readonly List<UnityEngine.Object> _cleanup = new List<UnityEngine.Object>();

    [SetUp]
    public void SetUp()
    {
        string envPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Env_EnchantEffect_interlude.txt");
        Assert.IsTrue(EnchantEffectTable.TryLoadFile(envPath), "Missing verbatim Env.int [EnchantEffect] at " + envPath);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                UnityEngine.Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();
        WeapongrpTable.UnloadForEditModeTests();
    }

    // Test 1: Colour space is Gamma.
    [Test]
    public void Test01_ColorSpace_is_Gamma()
    {
        Assert.AreEqual(ColorSpace.Gamma, PlayerSettings.colorSpace, "Project must stay in Gamma colour space.");
    }

    // Test 2: Table values for +4, +15, and +21 (unnumbered Enchant fallback).
    [Test]
    public void Test02_EnvTable_matches_Interlude_bytes_and_fallback()
    {
        Assert.AreEqual(4, EnchantEffectTable.EnchantMeshShow);
        Assert.AreEqual(7, EnchantEffectTable.EnchantEffectShow);
        Assert.AreEqual("LineageEffectsTextures.Etc.Enchant_Aura001_Shader01", EnchantEffectTable.CubeTexName);

        Assert.IsTrue(EnchantEffectTable.TryGetRow(4, out EnchantEffectRow lv4));
        Assert.AreEqual(30, lv4.R1); Assert.AreEqual(30, lv4.G1); Assert.AreEqual(40, lv4.B1);
        Assert.AreEqual(20, lv4.R2); Assert.AreEqual(20, lv4.G2); Assert.AreEqual(30, lv4.B2);

        Assert.IsTrue(EnchantEffectTable.TryGetRow(15, out EnchantEffectRow lv15));
        Assert.AreEqual(0, lv15.R1); Assert.AreEqual(30, lv15.G1); Assert.AreEqual(255, lv15.B1);
        Assert.AreEqual(0, lv15.R2); Assert.AreEqual(40, lv15.G2); Assert.AreEqual(215, lv15.B2);

        Assert.IsTrue(EnchantEffectTable.TryGetRow(21, out EnchantEffectRow lv21));
        EnchantEffectRow fb = EnchantEffectTable.FallbackRow;
        Assert.AreEqual(fb.R1, lv21.R1); Assert.AreEqual(fb.G1, lv21.G1); Assert.AreEqual(fb.B1, lv21.B1);
        Assert.AreEqual(fb.R2, lv21.R2); Assert.AreEqual(fb.G2, lv21.G2); Assert.AreEqual(fb.B2, lv21.B2);
        Assert.AreEqual(fb.Opacity, lv21.Opacity);
        Assert.AreEqual(fb.Num, lv21.Num);

        EnchantEffectModulationResult mod = EnchantEffectModulation.Resolve(lv4);
        Assert.AreEqual(1f, mod.ShellOpacityScale);
        Assert.AreEqual(1f, mod.EffectCountScale);
    }

    // Test 3: Thresholds on id 2500 (dark_legions_edge): +3 nothing, +4/+6 shell only, +7 shell + c_u004.
    [Test]
    public void Test03_Thresholds_on_id_2500()
    {
        Dictionary<int, WeaponGlowSpec> specs = LoadAllWeapongrpSpecs();
        Assert.IsTrue(specs.TryGetValue(2500, out WeaponGlowSpec spec), "Missing weapongrp row 2500.");

        ResolvedWeaponGlow lv3 = WeaponGlowResolver.Resolve(spec, 3);
        Assert.IsFalse(lv3.ShowShell);
        Assert.IsFalse(lv3.ShowEffect);

        ResolvedWeaponGlow lv4 = WeaponGlowResolver.Resolve(spec, 4);
        Assert.IsTrue(lv4.ShowShell);
        Assert.IsFalse(lv4.ShowEffect);

        ResolvedWeaponGlow lv6 = WeaponGlowResolver.Resolve(spec, 6);
        Assert.IsTrue(lv6.ShowShell);
        Assert.IsFalse(lv6.ShowEffect);

        ResolvedWeaponGlow lv7 = WeaponGlowResolver.Resolve(spec, 7);
        Assert.IsTrue(lv7.ShowShell);
        Assert.IsTrue(lv7.ShowEffect);
        Assert.AreEqual("LineageEffect.c_u004", lv7.EffectName);
        Assert.AreEqual("Data/Effects/c_u004/c_u004", lv7.EffectResourcesPath);
    }

    // Test 4: Empty effA: ids 1, 2, 5, 11, 13 have no effect at +7, +16, +20.
    [Test]
    public void Test04_Empty_effA_weapons_have_no_effect_at_7_16_20()
    {
        Dictionary<int, WeaponGlowSpec> specs = LoadAllWeapongrpSpecs();
        int[] ids = { 1, 2, 5, 11, 13 };
        int[] levels = { 7, 16, 20 };

        foreach (int id in ids)
        {
            Assert.IsTrue(specs.TryGetValue(id, out WeaponGlowSpec spec), "Missing weapongrp row " + id);
            foreach (int lvl in levels)
            {
                ResolvedWeaponGlow r = WeaponGlowResolver.Resolve(spec, lvl);
                Assert.IsTrue(r.ShowShell, $"id {id} +{lvl} should have shell.");
                Assert.IsFalse(r.ShowEffect, $"id {id} +{lvl} has empty effA and must have no effect.");
            }
        }
    }

    // Test 5: Whole table counts: 1,191 shell mesh, 242 c_u effect, 11 hero rows, 938 shell mesh & no effA.
    [Test]
    public void Test05_Whole_weapongrp_table_counts()
    {
        Dictionary<int, WeaponGlowSpec> specs = LoadAllWeapongrpSpecs();
        int withShell = 0;
        int withCuEffect = 0;
        int heroRows = 0;
        int shellWithoutEffA = 0;

        foreach (WeaponGlowSpec spec in specs.Values)
        {
            if (spec.Right.HasShellMesh)
                withShell++;
            if (spec.IsHero)
                heroRows++;
            if (!spec.IsHero && spec.Right.HasEffectName &&
                spec.Right.EffectName.IndexOf("c_u", StringComparison.OrdinalIgnoreCase) >= 0)
                withCuEffect++;
            if (spec.Right.HasShellMesh && !spec.Right.HasEffectName)
                shellWithoutEffA++;
        }

        Assert.AreEqual(1191, withShell, "Rows with shell mesh (rangeA).");
        Assert.AreEqual(242, withCuEffect, "Non-hero rows with c_u effect.");
        Assert.AreEqual(11, heroRows, "Hero rows (is_hero=1).");
        Assert.AreEqual(938, shellWithoutEffA, "Rows with shell mesh and no effA.");
    }

    // Test 6: Dual id 2516: hand A and hand B both have scale (1, 0.6, 0.6) and offset (10, -1.5, 0).
    [Test]
    public void Test06_Dual_id_2516_both_hands_scale_and_offset()
    {
        Dictionary<int, WeaponGlowSpec> specs = LoadAllWeapongrpSpecs();
        Assert.IsTrue(specs.TryGetValue(2516, out WeaponGlowSpec spec), "Missing weapongrp row 2516.");

        Vector3 expectedScale = new Vector3(1f, 0.6f, 0.6f);
        Vector3 expectedOffset = new Vector3(10f, -1.5f, 0f);

        AssertVec3(expectedScale, spec.Right.ShellScale, 1e-4f, "Hand A scale");
        AssertVec3(expectedOffset, spec.Right.ShellOffset, 1e-4f, "Hand A offset");
        AssertVec3(expectedScale, spec.Left.ShellScale, 1e-4f, "Hand B scale");
        AssertVec3(expectedOffset, spec.Left.ShellOffset, 1e-4f, "Hand B offset");
    }

    // Test 7: rangesample imported mesh bounds: 0.4947 x 0.4935 x 0.5020 m (+-0.001), centred on origin.
    [Test]
    public void Test07_Rangesample_mesh_bounds_and_prefab_cleanup()
    {
        GameObject prefab = Resources.Load<GameObject>(WeaponGlowView.RangesampleResourcesPath);
        Assert.IsNotNull(prefab, "Missing rangesample prefab.");
        Assert.IsNull(prefab.transform.Find("Sword_Tip"), "Stale Sword_Tip child must be removed from rangesample.prefab.");
        Assert.IsNull(prefab.transform.Find("Sword_Base"), "Stale Sword_Base child must be removed from rangesample.prefab.");

        Mesh mesh = WeaponGlowView.LoadShellMesh();
        Assert.IsNotNull(mesh, "Missing rangesample mesh.");

        Bounds b = mesh.bounds;
        Debug.Log($"[FIN-482] rangesample bounds: size=({b.size.x:F4}, {b.size.y:F4}, {b.size.z:F4}), center=({b.center.x:F4}, {b.center.y:F4}, {b.center.z:F4})");
        Assert.AreEqual(0.4947f, b.size.x, 0.001f, "rangesample bounds.size.x");
        Assert.AreEqual(0.4935f, b.size.y, 0.001f, "rangesample bounds.size.y");
        Assert.AreEqual(0.5020f, b.size.z, 0.001f, "rangesample bounds.size.z");
        AssertVec3(Vector3.zero, b.center, 0.001f, "rangesample bounds.center");

        // Also log long_sword_m00_wp imported bounds to confirm 1/52.5 scale and axis direction.
        GameObject swordPrefab = Resources.Load<GameObject>("Data/Animations/LineageWeapons/long_sword_m00_wp");
        if (swordPrefab != null)
        {
            MeshFilter smf = swordPrefab.GetComponentInChildren<MeshFilter>(true);
            if (smf != null && smf.sharedMesh != null)
            {
                Bounds sb = smf.sharedMesh.bounds;
                Debug.Log($"[FIN-482] long_sword_m00_wp bounds: min=({sb.min.x:F4},{sb.min.y:F4},{sb.min.z:F4}) max=({sb.max.x:F4},{sb.max.y:F4},{sb.max.z:F4}) size=({sb.size.x:F4},{sb.size.y:F4},{sb.size.z:F4})");
            }
        }
    }

    // Test 8: Placement matches table (+-0.001 m).
    [Test]
    public void Test08_Shell_placement_matches_Interlude_table()
    {
        Dictionary<int, WeaponGlowSpec> specs = LoadAllWeapongrpSpecs();
        Mesh mesh = WeaponGlowView.LoadShellMesh();
        Assert.IsNotNull(mesh);
        Vector3 baseSize = mesh.bounds.size;

        var cases = new (int id, string name, Vector3 size, Vector3 pos)[]
        {
            (1, "small_sword", new Vector3(0.470f, 0.271f, 0.276f), new Vector3(0.199f, 0f, 0f)),
            (2, "long_sword", new Vector3(0.618f, 0.296f, 0.301f), new Vector3(0.274f, 0f, 0f)),
            (5, "mace", new Vector3(0.297f, 0.296f, 0.301f), new Vector3(0.229f, 0f, 0f)),
            (13, "short_bow", new Vector3(0.544f, 0.395f, 0.402f), new Vector3(-0.052f, 0f, 0f)),
            (81, "dragon_slayer", new Vector3(1.039f, 0.666f, 0.678f), new Vector3(0.400f, 0.026f, 0f)),
            (2500, "dark_legions_edge", new Vector3(0.742f, 0.395f, 0.402f), new Vector3(0.329f, 0f, 0f)),
        };

        foreach (var c in cases)
        {
            Assert.IsTrue(specs.TryGetValue(c.id, out WeaponGlowSpec spec), "Missing row " + c.id);
            WeaponGlowAxis.ComputeShellPose(
                spec.Right.ShellScale,
                spec.Right.ShellOffset,
                out Vector3 uePosMeters,
                out Vector3 unityLocalPos,
                out _,
                out Vector3 localScale);

            Vector3 worldSize = Vector3.Scale(baseSize, localScale);
            AssertVec3(c.size, worldSize, 0.001f, $"{c.name} (id {c.id}) size");
            AssertVec3(c.pos, uePosMeters, 0.001f, $"{c.name} (id {c.id}) pos");
            AssertVec3(WeaponGlowAxis.UeMetersToUnity(c.pos), unityLocalPos, 0.001f, $"{c.name} (id {c.id}) unity local pos");
        }
    }

    // Test 9: Particle travel at scale 1, before start offset: v0=4 -> 13.68 UU, v0=16 -> 24.05 UU after 2 s (+-2%).
    [Test]
    public void Test09_Particle_drag_travel_matches_closed_form()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Data/Effects/c_u004/SpriteEmitter5.mat");
        Assert.IsNotNull(mat, "Missing c_u004/SpriteEmitter5.mat");

        float a = mat.GetVector("_AccelerationUc").x;
        float k = mat.GetVector("_VelocityLossRangeUc").x;
        Vector4 vRange = mat.GetVector("_StartVelocityRangeXUc");
        float life = mat.GetVector("_LifetimeRange").x;

        Assert.AreEqual(9f, a, 1e-4f, "c_u004 acceleration X");
        Assert.AreEqual(1f, k, 1e-4f, "c_u004 velocity loss X");
        Assert.AreEqual(4f, vRange.x, 1e-4f, "c_u004 v0 min");
        Assert.AreEqual(16f, vRange.y, 1e-4f, "c_u004 v0 max");
        Assert.AreEqual(2f, life, 1e-4f, "c_u004 lifetime");

        float d4 = WeaponGlowResolver.ComputeDragDisplacementUu(vRange.x, a, k, life);
        float d16 = WeaponGlowResolver.ComputeDragDisplacementUu(vRange.y, a, k, life);

        Assert.AreEqual(13.68f, d4, 13.68f * 0.02f, "v0=4 travel after 2 s");
        Assert.AreEqual(24.05f, d16, 24.05f * 0.02f, "v0=16 travel after 2 s");
    }

    // Test 10: Baked c_u000..c_u008 prefabs: 12 emitters, max 8, 4/s, 2 s life; velocity loss (1,0,0) on c_u003 & c_u008, (1,1,1) on rest.
    [Test]
    public void Test10_Baked_cu000_to_cu008_prefabs_match_Interlude_emitters()
    {
        FieldInfo fMaxCount = typeof(ParticleGroupV2).GetField("_maxCount", BindingFlags.Instance | BindingFlags.NonPublic);
        FieldInfo fRate = typeof(ParticleGroupV2).GetField("_countPerSecond", BindingFlags.Instance | BindingFlags.NonPublic);
        FieldInfo fDuration = typeof(ParticleGroupV2).GetField("_duration", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(fMaxCount); Assert.IsNotNull(fRate); Assert.IsNotNull(fDuration);

        int totalEmitters = 0;
        for (int i = 0; i <= 8; i++)
        {
            string name = "c_u00" + i;
            GameObject prefab = Resources.Load<GameObject>("Data/Effects/" + name + "/" + name);
            Assert.IsNotNull(prefab, "Missing prefab " + name);

            ParticleGroupV2[] groups = prefab.GetComponentsInChildren<ParticleGroupV2>(true);
            Assert.Greater(groups.Length, 0, name + " has no ParticleGroupV2.");

            Vector3 expectedLoss = (i == 3 || i == 8) ? new Vector3(1f, 0f, 0f) : new Vector3(1f, 1f, 1f);
            foreach (ParticleGroupV2 g in groups)
            {
                totalEmitters++;
                Assert.AreEqual(8, (int)fMaxCount.GetValue(g), name + " maxCount");
                Assert.AreEqual(4, (int)fRate.GetValue(g), name + " countPerSecond");
                Assert.AreEqual(2f, (float)fDuration.GetValue(g), 1e-4f, name + " duration");

                MeshRenderer mr = g.GetComponentInChildren<MeshRenderer>(true);
                Assert.IsNotNull(mr, name + " emitter renderer missing.");
                Material mat = mr.sharedMaterial;
                Assert.IsNotNull(mat, name + " emitter material missing.");

                Vector4 loss = mat.GetVector("_VelocityLossRangeUc");
                AssertVec3(expectedLoss, new Vector3(loss.x, loss.y, loss.z), 1e-4f, name + " velocity loss");
                Assert.AreEqual(0.5f, mat.GetFloat("_Opacity"), 1e-4f, name + " opacity");
                Assert.AreEqual(1f, mat.GetFloat("_CoordinateSystem"), 1e-4f, name + " PTCS_Relative");
                Assert.AreEqual(1f, mat.GetFloat("_OrientationMode"), 1e-4f, name + " PTDU_Up");
                Assert.AreEqual(2f, mat.GetFloat("_MotionMode"), 1e-4f, name + " Drag motion mode");
            }
        }

        Assert.AreEqual(12, totalEmitters, "c_u000..c_u008 must contain exactly 12 emitters.");
    }

    // Test 11: Lifecycle: disable then enable restores the glow. Armor clear keeps an unrelated property set by another system.
    [Test]
    public void Test11_Lifecycle_disable_enable_and_armor_clear_preserves_other_properties()
    {
        // 11a. WeaponGlowView disable -> enable restores shell and effect.
        Dictionary<int, WeaponGlowSpec> specs = LoadAllWeapongrpSpecs();
        ResolvedWeaponGlow state = WeaponGlowResolver.Resolve(specs[2500], 10);

        var weaponGo = new GameObject("test-weapon-lifecycle");
        _cleanup.Add(weaponGo);
        WeaponGlowView view = weaponGo.AddComponent<WeaponGlowView>();
        view.Apply(state);
        Assert.IsTrue(view.ShellChild != null && view.ShellChild.activeSelf, "Shell should be active after Apply.");
        Assert.IsTrue(view.EffectAnchor != null && view.EffectAnchor.activeSelf, "Effect should be active after Apply.");

        MethodInfo onDisable = typeof(WeaponGlowView).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo onEnable = typeof(WeaponGlowView).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(onDisable);
        Assert.IsNotNull(onEnable);

        weaponGo.SetActive(false);
        onDisable.Invoke(view, null);
        Assert.IsFalse(view.ShellChild.activeSelf, "Shell must hide on OnDisable.");
        Assert.IsFalse(view.EffectAnchor.activeSelf, "Effect must hide on OnDisable.");

        weaponGo.SetActive(true);
        onEnable.Invoke(view, null);
        Assert.IsTrue(view.ShellChild.activeSelf, "Shell must restore on OnEnable.");
        Assert.IsTrue(view.EffectAnchor.activeSelf, "Effect must restore on OnEnable.");

        // 11b. ArmorEnchantEmissionView clear restores _EmissionColor and preserves unrelated property.
        var armorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _cleanup.Add(armorGo);
        MeshRenderer mr = armorGo.GetComponent<MeshRenderer>();
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Assert.IsNotNull(urpLit);
        var sharedMat = new Material(urpLit);
        _cleanup.Add(sharedMat);
        Color baseEmission = new Color(0.1f, 0.2f, 0.3f, 1f);
        sharedMat.SetColor("_EmissionColor", baseEmission);
        mr.sharedMaterial = sharedMat;

        int unrelatedId = Shader.PropertyToID("_CustomOtherSystemParam");
        var block = new MaterialPropertyBlock();
        block.SetFloat(unrelatedId, 42.5f);
        mr.SetPropertyBlock(block);

        ArmorEnchantEmissionView armorView = armorGo.AddComponent<ArmorEnchantEmissionView>();
        armorView.Apply(10);
        armorView.Clear();

        var after = new MaterialPropertyBlock();
        mr.GetPropertyBlock(after);
        Assert.AreEqual(42.5f, after.GetFloat(unrelatedId), 1e-4f, "Unrelated property set by another system must survive ArmorEnchantEmissionView.Clear().");
        Color restored = after.GetColor("_EmissionColor");
        Assert.AreEqual(baseEmission.r, restored.r, 1e-4f);
        Assert.AreEqual(baseEmission.g, restored.g, 1e-4f);
        Assert.AreEqual(baseEmission.b, restored.b, 1e-4f);

        // 11c. Verify cubemap row-flipping with a labelled test texture (top row red, bottom row blue).
        var faces = new Texture2D[6];
        for (int f = 0; f < 6; f++)
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            _cleanup.Add(tex);
            for (int y = 0; y < 4; y++)
            {
                Color c = y == 3 ? Color.red : (y == 0 ? Color.blue : Color.green);
                for (int x = 0; x < 4; x++)
                    tex.SetPixel(x, y, c);
            }
            tex.Apply();
            faces[f] = tex;
        }
        Cubemap cube = WeaponGlowView.BuildCubemapFromFaces(faces, "TestFlippedCube");
        _cleanup.Add(cube);
        Assert.IsNotNull(cube);
        // Cubemap.GetPixels row 0 is top of face (which came from Texture2D row 3 = red).
        Color[] facePixels = cube.GetPixels(CubemapFace.PositiveX);
        Assert.AreEqual(Color.red, facePixels[0], "Cubemap top row (index 0) must come from Texture2D top row (y=height-1).");
        Assert.AreEqual(Color.blue, facePixels[3 * 4], "Cubemap bottom row must come from Texture2D bottom row (y=0).");
    }

    // Test 12: GPU (skipped under -nographics): source 0.5 over bg 0.4 gives 0.90 +- 2/255 (OB_Translucent = One/One in D3DDrv.dll); six-colour cubemap shows face 1 at shell centre.
    [Test]
    public void Test12_GPU_Blend_and_Cubemap_Face1_at_Shell_Centre()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Skipped under -nographics (no GPU device).");

        Shader shader = Shader.Find(WeaponGlowView.EnchantAuraShaderName);
        Assert.IsNotNull(shader, "Missing shader " + WeaponGlowView.EnchantAuraShaderName);

        // Build six-colour cubemap (+X=R, -X=G (face 1), +Y=B, -Y=Y, +Z=M, -Z=C)
        Color[] faceColors =
        {
            new Color(1f, 0f, 0f, 1f), // 0: +X
            new Color(0f, 1f, 0f, 1f), // 1: -X (expected at shell centre after -90 deg pitch)
            new Color(0f, 0f, 1f, 1f), // 2: +Y
            new Color(1f, 1f, 0f, 1f), // 3: -Y
            new Color(1f, 0f, 1f, 1f), // 4: +Z
            new Color(0f, 1f, 1f, 1f), // 5: -Z
        };
        var cube = new Cubemap(4, TextureFormat.RGBA32, false);
        _cleanup.Add(cube);
        CubemapFace[] order = { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
        for (int f = 0; f < 6; f++)
        {
            Color[] px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = faceColors[f];
            cube.SetPixels(px, order[f]);
        }
        cube.Apply();

        // Render a sphere at origin from camera at (0, 0, -3) looking at +Z
        var camGo = new GameObject("test-gpu-cam");
        _cleanup.Add(camGo);
        Camera cam = camGo.AddComponent<Camera>();
        cam.transform.position = new Vector3(0f, 0f, -3f);
        cam.transform.LookAt(Vector3.zero);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.4f, 0.4f, 0.4f, 1f);
        cam.cullingMask = 1 << 30;

        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        _cleanup.Add(sphere);
        sphere.layer = 30;
        sphere.transform.position = Vector3.zero;
        var mat = new Material(shader);
        _cleanup.Add(mat);
        mat.SetTexture("_Cube", cube);
        mat.SetColor("_Color1", new Color(0.5f, 0.5f, 0.5f, 1f));
        mat.SetColor("_Color2", new Color(0.5f, 0.5f, 0.5f, 1f));
        mat.SetFloat("_FadePeriod", 1f);
        sphere.GetComponent<MeshRenderer>().sharedMaterial = mat;

        var rt = new RenderTexture(64, 64, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        _cleanup.Add(rt);
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        var readback = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        _cleanup.Add(readback);
        readback.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
        readback.Apply();
        RenderTexture.active = prev;
        cam.targetTexture = null;
        rt.Release();

        Color center = readback.GetPixel(32, 32);
        // Face 1 is pure green (0, 1, 0), multiplied by fade (0.5, 0.5, 0.5) => src = (0, 0.5, 0).
        // Blend One One (D3DDrv.dll OB_Translucent: SRCBLEND=ONE, DESTBLEND=ONE) over bg (0.4, 0.4, 0.4) => (0.4, 0.5 + 0.4 = 0.90, 0.4).
        float tol = 2f / 255f;
        Assert.AreEqual(0.4f, center.r, tol, "R channel should remain background 0.4 (face 1 has R=0).");
        Assert.AreEqual(0.90f, center.g, tol, "G channel should be 0.5 + 0.4 = 0.90 (face 1 at shell centre).");
        Assert.AreEqual(0.4f, center.b, tol, "B channel should remain background 0.4 (face 1 has B=0).");
    }

    // Test 13: vertex-matched UE->Unity mapping. Weapon meshes are imported as Unity = (-UE.x, UE.y, UE.z) (det -1).
    // A non-zero Z offset must keep its sign; effect orientation must be right-handed (det +1).
    [Test]
    public void Test13_Axis_mapping_matches_vertex_verified_reflection_with_nonzero_Z_offset()
    {
        float uu = L2WorldUnits.UuToUnity;
        Vector3 ue = new Vector3(10f, 2f, 3f);
        Vector3 expected = new Vector3(-10f * uu, 2f * uu, 3f * uu);

        AssertVec3(expected, WeaponGlowAxis.UeUuToUnityMeters(ue), 1e-6f, "UE (10,2,3) UU -> Unity (-10,2,3) * UuToUnity m");
        Assert.Greater(WeaponGlowAxis.UeUuToUnityMeters(ue).z, 0f, "Z offset must not be flipped");

        // Shell: offset * scale, then reflection on position only.
        WeaponGlowAxis.ComputeShellPose(
            new Vector3(1f, 1f, 1f),
            ue,
            out _,
            out Vector3 shellPos,
            out Quaternion shellRot,
            out _);
        AssertVec3(expected, shellPos, 1e-6f, "shell local position for offset (10,2,3) UU");
        Vector3 sr = shellRot * Vector3.right, su = shellRot * Vector3.up, sf = shellRot * Vector3.forward;
        Assert.Greater(Vector3.Dot(Vector3.Cross(sr, su), sf), 0.999f, "shell rotation must be right-handed (det +1)");

        // Effect offset is mapped by the same reflection.
        WeaponGlowAxis.ComputeEffectPose(ue, 1f, out Vector3 effectPos, out Quaternion effectRot, out _);
        AssertVec3(expected, effectPos, 1e-6f, "effect local position for offset (10,2,3) UU");

        // Effect sprites live in Unity object space (UE x, UE z, UE y). After the anchor rotation they must
        // land where the weapon mesh maps the same UE vector: (-x, y, z).
        Vector3[] ueDirs = { Vector3.right, Vector3.up, Vector3.forward, new Vector3(10f, 2f, 3f) };
        foreach (Vector3 d in ueDirs)
        {
            Vector3 effectSpace = new Vector3(d.x, d.z, d.y);
            Vector3 weaponSpace = new Vector3(-d.x, d.y, d.z);
            AssertVec3(weaponSpace, effectRot * effectSpace, 1e-4f, "effect direction " + d + " mapped into weapon space");
        }
        Vector3 er = effectRot * Vector3.right, eu = effectRot * Vector3.up, ef = effectRot * Vector3.forward;
        Assert.Greater(Vector3.Dot(Vector3.Cross(er, eu), ef), 0.999f, "effect rotation must be right-handed (det +1)");

        // Non-uniform shell scale: offset (10,-1.5,0) * scale (1,0.6,0.6) on dual id 2516 -> X negated, Z stays 0.
        WeaponGlowAxis.ComputeShellPose(new Vector3(1f, 0.6f, 0.6f), new Vector3(10f, -1.5f, 0f), out _, out Vector3 dualPos, out _, out _);
        AssertVec3(new Vector3(-10f * uu, -0.9f * uu, 0f), dualPos, 1e-6f, "dual hand shell position");
    }

    static Dictionary<int, WeaponGlowSpec> LoadAllWeapongrpSpecs()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Weapongrp_interlude.txt");
        Assert.IsTrue(File.Exists(path), "Missing Weapongrp_interlude.txt at " + path);
        var map = new Dictionary<int, WeaponGlowSpec>();
        using (var reader = new StreamReader(path))
        {
            reader.ReadLine(); // header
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

    static void AssertVec3(Vector3 expected, Vector3 actual, float tol, string label)
    {
        Assert.AreEqual(expected.x, actual.x, tol, label + ".x");
        Assert.AreEqual(expected.y, actual.y, tol, label + ".y");
        Assert.AreEqual(expected.z, actual.z, tol, label + ".z");
    }
}
