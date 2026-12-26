using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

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

        foreach (string fullPath in ucFiles)
        {
            string assetPath = "Assets/" + Path.GetRelativePath(Application.dataPath, fullPath).Replace('\\', '/');
            if (!L2EffectUcEmitterParser.TryParseFile(assetPath, out List<UcEmitterDefinition> emitters, out _))
                continue;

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

    [Test]
    public void VelocityScale_Ar00_and_ArRing_do_not_drift_apart_over_30_seconds()
    {
        const float startVz = 1.0f;
        const float initialDelay = 0.3f;
        const float durationSeconds = 36.0f;
        const float step = 0.05f;

        float maxAnalyticalDiff = 0f;
        float maxMidpoint16DiffFirstPeriod = 0f;
        float maxMidpoint16DiffLastPeriod = 0f;

        int totalSteps = Mathf.RoundToInt(durationSeconds / step);
        for (int i = 0; i <= totalSteps; i++)
        {
            float elapsed = i * step;
            float worldT = initialDelay + elapsed;
            float ageAr00 = elapsed % 2.0f;
            float ageArRing = elapsed % 4.0f;

            // Exact piecewise-linear integral (matches native UE2 per-tick integration): zero drift.
            float zExactAr00 = IntegrateZExact(startVz, ageAr00, lifetime: 2.0f, repeats: 0.0f);
            float zExactArRing = IntegrateZExact(startVz, ageArRing, lifetime: 4.0f, repeats: 1.0f);
            float exactDiff = Mathf.Abs(zExactAr00 - zExactArRing);
            if (exactDiff > maxAnalyticalDiff) maxAnalyticalDiff = exactDiff;
            Assert.Less(exactDiff, 1e-5f,
                $"Exact bobbing integral drifted at worldT={worldT:F2}s (Ar00={zExactAr00:F5}, ArRing={zExactArRing:F5})");

            // GPU 16-step midpoint rule (L2FxHE_VectorScale_IntegrateVelocityMidpoint16):
            // small bounded quadrature difference (<0.02 UE = <0.4mm) when ArRing spans >1 cycle, zero cumulative drift.
            float zGpuAr00 = IntegrateZMidpoint16(startVz, ageAr00, lifetime: 2.0f, repeats: 0.0f);
            float zGpuArRing = IntegrateZMidpoint16(startVz, ageArRing, lifetime: 4.0f, repeats: 1.0f);
            float gpuDiff = Mathf.Abs(zGpuAr00 - zGpuArRing);
            Assert.Less(gpuDiff, 0.03f,
                $"GPU Midpoint16 bobbing diverged at worldT={worldT:F2}s (Ar00={zGpuAr00:F5}, ArRing={zGpuArRing:F5})");

            if (elapsed <= 4.0f && gpuDiff > maxMidpoint16DiffFirstPeriod) maxMidpoint16DiffFirstPeriod = gpuDiff;
            if (elapsed >= durationSeconds - 4.0f && gpuDiff > maxMidpoint16DiffLastPeriod) maxMidpoint16DiffLastPeriod = gpuDiff;
        }

        Assert.Less(maxAnalyticalDiff, 1e-5f);
        Assert.AreEqual(maxMidpoint16DiffFirstPeriod, maxMidpoint16DiffLastPeriod, 1e-4f,
            "Midpoint16 quadrature error must stay periodic with zero cumulative drift over 36s");
    }

    // Exact integral of the piecewise-linear VelocityScale triangle wave [0, +1, 0, -1, 0].
    private static float IntegrateZExact(float startVz, float ageSeconds, float lifetime, float repeats)
    {
        if (ageSeconds <= 0f) return 0f;
        float cycleDuration = lifetime / (repeats + 1f);
        float tInCycle = ageSeconds % cycleDuration;
        // Full cycles integrate to 0; within one cycle, integrate piecewise linear triangle wave.
        float p = tInCycle / cycleDuration;
        float areaPhase;
        if (p <= 0.25f)
            areaPhase = 2f * p * p;                         // integral of 4*u from 0..p
        else if (p <= 0.5f)
            areaPhase = 0.25f - 2f * (0.5f - p) * (0.5f - p);
        else if (p <= 0.75f)
            areaPhase = 0.25f - 2f * (p - 0.5f) * (p - 0.5f);
        else
            areaPhase = 2f * (1f - p) * (1f - p);
        return startVz * areaPhase * cycleDuration;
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
