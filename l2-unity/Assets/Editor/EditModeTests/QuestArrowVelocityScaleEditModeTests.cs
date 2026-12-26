using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2890: Quest compass (e_u088_a) VelocityScale export, parsing, baked material curves/lifetimes,
/// bobbing synchrony without long-run drift, and repository-wide UseVelocityScale audit.
/// </summary>
public sealed class QuestArrowVelocityScaleEditModeTests
{
    private const string EffectFolder = "Assets/Resources/Data/Effects/e_u088_a";
    private const string UcAssetPath = EffectFolder + "/e_u088_a.uc";

    private static readonly string[] VelocityScaleEmitterNames =
    {
        "MeshEmitter12",   // Ar00
        "MeshEmitter15",   // ArRing
        "SpriteEmitter11", // Core
        "MeshEmitter16",   // Ar00_I
        "MeshEmitter18",   // ArRing_I
    };

    // .uc files with no emitter blocks (parser: "No emitter blocks found"), so they contain no emitters to audit.
    private static readonly HashSet<string> UnparseableUcAllowlist = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Assets/Resources/Data/Effects/m_u006_d_v24/s_u003_d.uc",
        "Assets/Resources/Data/Effects/s_u003_d_v101/s_u003_d.uc",
        "Assets/Resources/Data/Effects/s_u003_d_v19/s_u003_d.uc",
        "Assets/Resources/Data/Effects/s_u003_d_v314/s_u003_d.uc",
        "Assets/Resources/Data/Effects/s_u003_d_v343/s_u003_d.uc",
        "Assets/Resources/Data/Effects/s_u003_d_v369/s_u003_d.uc",
        "Assets/Resources/Data/Effects/s_u003_d_v56/s_u003_d.uc",
    };

    private static readonly float[] ExpectedTimes = { 0.0f, 0.25f, 0.5f, 0.75f, 1.0f };
    private static readonly float[] ExpectedZScales = { 0.0f, 1.0f, 0.0f, -1.0f, 0.0f };

    // Legacy .uc files exported before ExportPackageProperties.java decoded UE2 struct arrays.
    // Tracked for follow-up re-export; no new UseVelocityScale=True emitter may lack keys.
    private static readonly HashSet<string> LegacyMissingVelocityScaleAllowlist = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Assets/Resources/Data/Effects/wh_heal_v1036/wh_magic_barrier_ta.uc",
        "Assets/Resources/Data/Effects/m_u800_a_v1362/m_u800_b.uc",
        "Assets/Resources/Data/Effects/sp_decay_v102/ph_zero_g_ta.uc",
        "Assets/Resources/Data/Effects/imported-missing/e_u829_ta/e_u829_ta/e_u829_ta.uc",
        "Assets/Resources/Data/Effects/imported-missing/e_u831_b/e_u831_b/e_u831_b.uc",
        "Assets/Resources/Data/Effects/imported-missing/mu_lilim_drain_boss_ta/mu_lilim_drain_boss_ta/mu_lilim_drain_boss_ta.uc",
        "Assets/Resources/Data/Effects/imported-missing/mb_valakas_tail_ca/mb_valakas_tail_ca/mb_valakas_tail_ca.uc",
    };

    [Test]
    public void QuestArrow_uc_and_parser_contain_exported_VelocityScale_keys_for_all_five_layers()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFile(UcAssetPath, out List<UcEmitterDefinition> emitters, out string err),
            "Failed to parse e_u088_a.uc: " + err);

        var byName = emitters.ToDictionary(e => e.EmitterName, StringComparer.Ordinal);
        foreach (string emitterName in VelocityScaleEmitterNames)
        {
            Assert.IsTrue(byName.TryGetValue(emitterName, out UcEmitterDefinition def),
                $"Missing emitter {emitterName} in {UcAssetPath}");
            Assert.IsTrue(def.UseVelocityScale, $"{emitterName} should have UseVelocityScale=True");
            Assert.AreEqual(5, def.VelocityScaleKeys.Count, $"{emitterName} should have 5 VelocityScale keys");

            for (int i = 0; i < 5; i++)
            {
                UcVectorScaleKey k = def.VelocityScaleKeys[i];
                Assert.AreEqual(ExpectedTimes[i], k.RelativeTime, 1e-5f, $"{emitterName} key {i} RelativeTime");
                Assert.AreEqual(0f, k.RelativeValue.x, 1e-5f, $"{emitterName} key {i} X");
                Assert.AreEqual(0f, k.RelativeValue.y, 1e-5f, $"{emitterName} key {i} Y");
                Assert.AreEqual(ExpectedZScales[i], k.RelativeValue.z, 1e-5f, $"{emitterName} key {i} Z");
            }
        }

        Assert.AreEqual(0f, byName["MeshEmitter12"].VelocityScaleRepeats, 1e-5f, "Ar00 repeats");
        Assert.AreEqual(1f, byName["MeshEmitter15"].VelocityScaleRepeats, 1e-5f, "ArRing repeats");
        Assert.AreEqual(1f, byName["SpriteEmitter11"].VelocityScaleRepeats, 1e-5f, "Core repeats");
        Assert.AreEqual(0f, byName["MeshEmitter16"].VelocityScaleRepeats, 1e-5f, "Ar00_I repeats");
        Assert.AreEqual(1f, byName["MeshEmitter18"].VelocityScaleRepeats, 1e-5f, "ArRing_I repeats");
    }

    [Test]
    public void QuestArrow_rebaked_materials_have_VelocityScale_keys_and_exact_lifetimes()
    {
        foreach (string emitterName in VelocityScaleEmitterNames)
        {
            string matPath = $"{EffectFolder}/{emitterName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Assert.IsNotNull(mat, $"Missing material {matPath}");

            Assert.AreEqual(1f, mat.GetFloat("_UseVelocityScale"), 1e-5f, $"{emitterName} _UseVelocityScale");
            Assert.AreEqual(5f, mat.GetFloat("_VelocityScaleCount"), 1e-5f, $"{emitterName} _VelocityScaleCount");

            for (int i = 0; i < 5; i++)
            {
                Vector4 key = mat.GetVector($"_VelocityScaleKey{i}");
                Assert.AreEqual(ExpectedTimes[i], key.x, 1e-5f, $"{emitterName} _VelocityScaleKey{i}.x (time)");
                Assert.AreEqual(0f, key.y, 1e-5f, $"{emitterName} _VelocityScaleKey{i}.y (X)");
                Assert.AreEqual(0f, key.z, 1e-5f, $"{emitterName} _VelocityScaleKey{i}.z (Y)");
                Assert.AreEqual(ExpectedZScales[i], key.w, 1e-5f, $"{emitterName} _VelocityScaleKey{i}.w (Z)");
            }
        }

        // Lifetimes: Ar00 stays 2s; ArRing, Ar01, Core use UE2 default 4s.
        AssertMaterialLifetime("MeshEmitter12", 2f);   // Ar00
        AssertMaterialLifetime("MeshEmitter14", 4f);   // Ar01
        AssertMaterialLifetime("MeshEmitter15", 4f);   // ArRing
        AssertMaterialLifetime("SpriteEmitter11", 4f); // Core
        AssertMaterialLifetime("MeshEmitter16", 0.3f); // Ar00_I
        AssertMaterialLifetime("MeshEmitter18", 0.3f); // ArRing_I
    }

    [Test]
    public void Effects_audit_every_UseVelocityScale_emitter_has_non_empty_keys_unless_legacy_allowlisted()
    {
        string effectsRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "Resources/Data/Effects"));
        string[] ucFiles = Directory.GetFiles(effectsRoot, "*.uc", SearchOption.AllDirectories);
        var unexpectedMissing = new List<string>();
        var staleAllowlist = new List<string>();
        var unparseable = new List<string>();
        var staleUnparseableAllowlist = new List<string>(UnparseableUcAllowlist);

        foreach (string fullPath in ucFiles)
        {
            string assetPath = "Assets/" + Path.GetRelativePath(Application.dataPath, fullPath).Replace('\\', '/');
            if (!L2EffectUcEmitterParser.TryParseFile(assetPath, out List<UcEmitterDefinition> emitters, out string parseError))
            {
                if (!staleUnparseableAllowlist.Remove(assetPath))
                    unparseable.Add($"{assetPath}: {parseError}");
                continue;
            }

            var missingEmitters = emitters
                .Where(e => e.UseVelocityScale && e.VelocityScaleKeys.Count == 0)
                .Select(e => e.EmitterName)
                .ToList();

            if (missingEmitters.Count > 0)
            {
                if (!LegacyMissingVelocityScaleAllowlist.Contains(assetPath))
                    unexpectedMissing.Add($"{assetPath} ({string.Join(", ", missingEmitters)})");
            }
            else if (LegacyMissingVelocityScaleAllowlist.Contains(assetPath))
            {
                staleAllowlist.Add(assetPath);
            }
        }

        Assert.IsEmpty(unexpectedMissing,
            "Found .uc files with UseVelocityScale=True but empty VelocityScale keys:\n" + string.Join("\n", unexpectedMissing));
        Assert.IsEmpty(staleAllowlist,
            "Remove fixed .uc files from LegacyMissingVelocityScaleAllowlist:\n" + string.Join("\n", staleAllowlist));
        Assert.IsEmpty(staleUnparseableAllowlist,
            "Remove now-parseable .uc files from UnparseableUcAllowlist:\n" + string.Join("\n", staleUnparseableAllowlist));
        Assert.IsEmpty(unparseable,
            "Unparseable .uc files under Assets/Resources/Data/Effects (audit cannot check them):\n" + string.Join("\n", unparseable));
    }

    [Test]
    public void VelocityScale_integral_curve_is_non_negative_peaks_at_half_cycle_and_matches_between_Ar00_and_ArRing()
    {
        const float startVz = 1.0f;
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;
        float maxTime = 0f;

        for (int i = 0; i <= 200; i++)
        {
            float t = 2.0f * (i / 200f);
            float zAr00 = IntegrateZMidpoint16(startVz, t, lifetime: 2.0f, repeats: 0.0f);
            float zArRing = IntegrateZMidpoint16(startVz, t, lifetime: 4.0f, repeats: 1.0f);

            Assert.GreaterOrEqual(zAr00, -1e-5f, $"Displacement must not go below start height at t={t}");
            Assert.AreEqual(zAr00, zArRing, 1e-4f, $"Ar00 (2s, repeats=0) and ArRing/Core (4s, repeats=1) must match at t={t}");

            if (zAr00 < minZ) minZ = zAr00;
            if (zAr00 > maxZ) { maxZ = zAr00; maxTime = t; }
        }

        Assert.AreEqual(0.0f, minZ, 1e-4f, "Minimum displacement should be start height (0)");
        Assert.AreEqual(0.5f, maxZ, 1e-3f, "Peak displacement for vz=1, 2s triangle wave should be 0.5 UE units (~0.95 cm)");
        Assert.AreEqual(1.0f, maxTime, 0.02f, "Peak displacement should occur at half cycle (t=1.0s)");

        float zEnd = IntegrateZMidpoint16(startVz, 2.0f, lifetime: 2.0f, repeats: 0.0f);
        Assert.AreEqual(0.0f, zEnd, 1e-4f, "Displacement must return to start height at end of cycle (t=2.0s)");
    }

    /// <summary>
    /// Drives the real ParticleGroupV2 emitters of e_u088_a.prefab (host-owned, as QuestArrowEffect binds it)
    /// with uneven frame times for 10 simulated minutes and compares the real shader _StartTime
    /// (particle birth) of Ar00, ArRing and Core. Respawn happens on the first frame after death, so
    /// layers may differ by at most one frame; a respawn that loses phase would accumulate drift.
    /// </summary>
    [Test]
    public void Real_emitters_Ar00_ArRing_Core_cycle_positions_stay_within_one_frame_over_10_minutes()
    {
        GameObject prefab = Resources.Load<GameObject>("Data/Effects/e_u088_a/e_u088_a");
        Assert.IsNotNull(prefab, "Resources/Data/Effects/e_u088_a/e_u088_a");
        GameObject instance = UnityEngine.Object.Instantiate(prefab);
        try
        {
            L2Particle particle = instance.GetComponent<L2Particle>();
            Assert.IsNotNull(particle);
            particle.BindLifetimeToHost();
            // Edit mode instantiates renderer materials on slot activation (known editor warning).
            LogAssert.ignoreFailingMessages = true;
            float playAt = Time.realtimeSinceStartup;
            particle.Play();

            ParticleGroupV2 ar00 = FindGroup(instance, "Ar00");
            ParticleGroupV2 arRing = FindGroup(instance, "ArRing");
            ParticleGroupV2 core = FindGroup(instance, "Core");

            float[] frameDts = { 0.007f, 0.016f, 0.033f };
            const float simulatedSeconds = 600f;
            const float bobPeriod = 2f;
            const float MaxFrameDt = 0.033f;
            int startId = Shader.PropertyToID("_StartTime");

            float now = playAt;
            int frame = 0;
            int samples = 0;
            int respawnsAr00 = 0;
            float prevBirthAr00 = float.NaN;
            float maxBirthSpread = 0f;
            float maxPhaseDiff = 0f;
            float worstAt = 0f;

            while (now - playAt < simulatedSeconds)
            {
                float dt = frameDts[frame % frameDts.Length];
                now += dt;
                frame++;
                ar00.TickAt(now);
                arRing.TickAt(now);
                core.TickAt(now);

                if (now - playAt < 1f)
                    continue; // initial delay 0.3s + first spawn

                float b0 = ReadBirth(ar00, startId);
                float b1 = ReadBirth(arRing, startId);
                float b2 = ReadBirth(core, startId);
                Assert.IsFalse(float.IsNaN(b0) || float.IsNaN(b1) || float.IsNaN(b2),
                    $"A bobbing layer has no active particle at t={now - playAt:F3}s");

                if (!float.IsNaN(prevBirthAr00) && Mathf.Abs(b0 - prevBirthAr00) > 1e-4f)
                    respawnsAr00++;
                prevBirthAr00 = b0;

                float spread = Mathf.Max(b0, Mathf.Max(b1, b2)) - Mathf.Min(b0, Mathf.Min(b1, b2));
                // Birth times of ArRing/Core (4s life) may lag Ar00 (2s life) by whole lifetimes only if
                // respawn shifts phase; compare bobbing cycle positions (period 2s) instead.
                float p0 = Mathf.Repeat(now - b0, bobPeriod);
                float p1 = Mathf.Repeat(now - b1, bobPeriod);
                float p2 = Mathf.Repeat(now - b2, bobPeriod);
                float phaseDiff = Mathf.Max(CycleDistance(p0, p1, bobPeriod), CycleDistance(p0, p2, bobPeriod));
                if (phaseDiff > maxPhaseDiff) { maxPhaseDiff = phaseDiff; worstAt = now - playAt; }
                if (spread > maxBirthSpread) maxBirthSpread = spread;
                samples++;

                Assert.LessOrEqual(phaseDiff, MaxFrameDt + 1e-4f,
                    $"Cycle positions diverged by {phaseDiff * 1000f:F1} ms (> one frame {dt * 1000f:F0} ms) at t={now - playAt:F3}s: " +
                    $"birth Ar00={b0:F4} ArRing={b1:F4} Core={b2:F4}");
            }

            Assert.Greater(samples, 10000);
            Assert.Greater(respawnsAr00, 250, "Ar00 should have respawned about every 2s over 10 minutes");
            Debug.Log($"[QuestArrowDrift] frames={frame} samples={samples} Ar00 respawns={respawnsAr00} " +
                      $"maxCycleDiff={maxPhaseDiff * 1000f:F2}ms at t={worstAt:F2}s maxBirthSpread={maxBirthSpread:F4}s");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    private static ParticleGroupV2 FindGroup(GameObject root, string slotName)
    {
        var names = new Dictionary<string, string> { { "Ar00", "MeshEmitter12" }, { "ArRing", "MeshEmitter15" }, { "Core", "SpriteEmitter11" } };
        foreach (ParticleGroupV2 g in root.GetComponentsInChildren<ParticleGroupV2>(true))
        {
            if (g.name == names[slotName])
                return g;
        }
        Assert.Fail("Missing ParticleGroupV2 '" + slotName + "' in e_u088_a");
        return null;
    }

    private static float ReadBirth(ParticleGroupV2 group, int startId)
    {
        foreach (Renderer r in group.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.gameObject.activeInHierarchy)
                continue;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            if (block.HasFloat(startId))
                return block.GetFloat(startId);
        }
        return float.NaN;
    }

    private static float CycleDistance(float a, float b, float period)
    {
        float d = Mathf.Abs(a - b) % period;
        return Mathf.Min(d, period - d);
    }

    private static void AssertMaterialLifetime(string emitterName, float expectedSeconds)
    {
        string matPath = $"{EffectFolder}/{emitterName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        Assert.IsNotNull(mat, $"Missing material {matPath}");
        Vector4 range = mat.GetVector("_LifetimeRange");
        Assert.AreEqual(expectedSeconds, range.x, 1e-5f, $"{emitterName} _LifetimeRange.x");
        Assert.AreEqual(expectedSeconds, range.y, 1e-5f, $"{emitterName} _LifetimeRange.y");
    }

    // Mirrors L2FxHE_VectorScale.hlsl::L2FxHE_VectorScale_IntegrateVelocityMidpoint16.
    private static float IntegrateZMidpoint16(float startVz, float ageSeconds, float lifetime, float repeats)
    {
        if (ageSeconds <= 0f) return 0f;
        const int steps = 16;
        float dt = ageSeconds / steps;
        float disp = 0f;
        for (int s = 0; s < steps; s++)
        {
            float t = (s + 0.5f) * dt;
            float lifeNorm = Mathf.Clamp01(t / Mathf.Max(lifetime, 1e-4f));
            float phase = ((repeats + 1f) * lifeNorm) % 1f;
            disp += startVz * SamplePhaseZ(phase) * dt;
        }
        return disp;
    }

    private static float SamplePhaseZ(float phase)
    {
        float p = Mathf.Clamp01(phase);
        int next = 0;
        while (next < ExpectedTimes.Length && ExpectedTimes[next] < p)
            next++;
        if (next >= ExpectedTimes.Length) return ExpectedZScales[ExpectedZScales.Length - 1];
        if (next == 0) return ExpectedZScales[0];
        float t0 = ExpectedTimes[next - 1];
        float t1 = ExpectedTimes[next];
        float denom = t1 - t0;
        if (Mathf.Abs(denom) <= 1e-6f) return ExpectedZScales[next];
        return Mathf.Lerp(ExpectedZScales[next - 1], ExpectedZScales[next], (p - t0) / denom);
    }
}
