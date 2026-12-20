using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>#2258 — FlyingTime=0 with Speed=1000 (Bleed 4204 / 4088): derive flight from distance.</summary>
public sealed class SkillProjectileFlyingTimeEditModeTests
{
    const int Bleed = 4204;
    const int BleedDescVariant = 4088;
    const int WindStrike = 1177;

    [Test]
    public void Bleed_skills_resolve_projectile_with_zero_flying_time_and_speed_1000()
    {
        SkillVisualCatalog catalog = LoadCatalog();
        AssertBleedProjectile(catalog.Resolve(Bleed, 1, _ => true));
        AssertBleedProjectile(catalog.Resolve(BleedDescVariant, 1, _ => true));
    }

    static void AssertBleedProjectile(SkillVisualResolution resolution)
    {
        Assert.AreEqual(SkillVisualStatus.Ready, resolution.Status);
        Assert.AreEqual(0f, resolution.FlyingTime, 0.0001f);

        SkillVisualAction projectile = null;
        for (int i = 0; i < resolution.Actions.Count; i++)
        {
            if (resolution.Actions[i].AssetKey == "el_ice_dagger_fl")
            {
                projectile = resolution.Actions[i];
                break;
            }
        }

        Assert.NotNull(projectile, "el_ice_dagger_fl shot must be present");
        Assert.AreEqual(SkillVisualPartKind.Projectile, projectile.Kind);
        Assert.AreEqual(1000f, projectile.Speed, 0.01f);
        CollectionAssert.DoesNotContain(
            resolution.MissingAssets,
            "phase:shot missing field=FlyingTime effect=el_ice_dagger_fl");
    }

    [Test]
    public void ResolveSkillProjectileFlightTime_uses_authored_flying_time_when_positive()
    {
        float distance = 15f;
        Assert.AreEqual(
            0.4f,
            ProjectileFlightTimeCalculator.ResolveSkillProjectileFlightTimeSeconds(distance, 0.4f, 1000f, 0f),
            0.0001f);
    }

    [Test]
    public void ResolveSkillProjectileFlightTime_derives_from_distance_and_speed_when_flying_time_zero()
    {
        float distanceUnity = 1f / VectorUtils.L2UuToUnity;
        float speedUu = 1000f;
        float expected = distanceUnity / ProjectileFlightTimeCalculator.ConvertSpeedUuPerSecToUnity(speedUu);
        Assert.AreEqual(
            expected,
            ProjectileFlightTimeCalculator.ResolveSkillProjectileFlightTimeSeconds(distanceUnity, 0f, speedUu, 3000f),
            0.0001f);
        Assert.IsTrue(ProjectileFlightTimeCalculator.UsesLinearJourney(0f, speedUu));
    }

    [Test]
    public void ResolveSkillProjectileFlightTime_zero_distance_uses_minimum_floor()
    {
        Assert.AreEqual(
            ProjectileFlightTimeCalculator.MinFlightTimeSeconds,
            ProjectileFlightTimeCalculator.ResolveSkillProjectileFlightTimeSeconds(0f, 0f, 1000f, 0f),
            0.0001f);
        Assert.AreEqual(
            ProjectileFlightTimeCalculator.MinFlightTimeSeconds,
            ProjectileFlightTimeCalculator.CalculateL2ConstantSpeedFlightTimeSeconds(0f, 1000f),
            0.0001f);
    }

    [Test]
    public void Wind_strike_keeps_authored_flying_time_path()
    {
        SkillVisualCatalog catalog = LoadCatalog();
        SkillVisualResolution wind = catalog.Resolve(WindStrike, 1, _ => true);
        Assert.AreEqual(0.4f, wind.FlyingTime, 0.0001f);
        float distance = 20f;
        Assert.AreEqual(
            0.4f,
            ProjectileFlightTimeCalculator.ResolveSkillProjectileFlightTimeSeconds(distance, wind.FlyingTime, 1000f, 0f),
            0.0001f);
        Assert.IsFalse(ProjectileFlightTimeCalculator.UsesLinearJourney(wind.FlyingTime, 1000f));
    }

    static SkillVisualCatalog LoadCatalog()
    {
        string docs = Path.Combine(Application.dataPath, "..", "docs", "interlude-ref");
        docs = Path.GetFullPath(docs);
        string error;
        bool ok = SkillVisualCatalog.TryParse(
            File.ReadAllText(Path.Combine(docs, "dats", "skillgrp.tsv")),
            File.ReadAllText(Path.Combine(
                Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-effect-placement.txt")),
            File.ReadAllText(Path.Combine(
                Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-visual-table.txt")),
            File.ReadAllText(Path.Combine(
                Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-effects-h5-placement.txt")),
            out SkillVisualCatalog catalog,
            out error);
        Assert.IsTrue(ok, error);
        return catalog;
    }
}