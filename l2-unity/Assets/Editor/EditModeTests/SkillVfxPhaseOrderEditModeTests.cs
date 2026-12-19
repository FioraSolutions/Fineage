using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2569 / #2566: skillgrp/H5 visual resolution and cast-phase spawn timing (cast → server shoot → fly → hit).
/// </summary>
public sealed class SkillVfxPhaseOrderEditModeTests
{
    static bool Present(string _) => true;

    static SkillVisualCatalog LoadCatalog()
    {
        string root = Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual");
        string error;
        SkillVisualCatalog catalog;
        Assert.IsTrue(SkillVisualCatalog.TryParse(
            File.ReadAllText(Path.Combine(root, "skillgrp-desc.txt")),
            File.ReadAllText(Path.Combine(root, "skill-effect-placement.txt")),
            File.ReadAllText(Path.Combine(root, "skill-visual-table.txt")),
            File.ReadAllText(Path.Combine(root, "skill-effects-h5-placement.txt")),
            out catalog,
            out error), error);
        return catalog;
    }

    [Test]
    public void Sonic_blaster_6_and_storm_7_resolve_flying_visuals()
    {
        SkillVisualCatalog catalog = LoadCatalog();
        Assert.IsTrue(catalog.ExpectsAuthoredVisual(6));
        Assert.IsTrue(catalog.ExpectsAuthoredVisual(7));

        SkillVisualResolution blaster = catalog.Resolve(6, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, blaster.Status, "skill 6");
        Assert.AreEqual(0.4f, blaster.FlyingTime, 0.0001f, "skill 6 flight");
        Assert.AreEqual(CompositePartSpawnTiming.Immediate, blaster.Actions[0].Timing, "casting");
        Assert.AreEqual(CompositePartSpawnTiming.OnAnimationShoot, blaster.Actions[1].Timing, "shot");
        Assert.AreEqual(SkillVisualPartKind.Projectile, blaster.Actions[1].Kind, "fly");
        Assert.AreEqual(CompositePartSpawnTiming.OnHitCollider, blaster.Actions[2].Timing, "explosion");

        SkillVisualResolution storm = catalog.Resolve(7, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, storm.Status, "skill 7");
        Assert.AreEqual("at_sonic_blast_fl", storm.Actions[1].AssetKey);
        Assert.AreEqual(SkillVisualPartKind.Projectile, storm.Actions[1].Kind);
    }

    [Test]
    public void Sonic_rage_345_and_raging_force_346_resolve_from_skillgrp_desc()
    {
        SkillVisualCatalog catalog = LoadCatalog();
        Assert.IsTrue(catalog.ExpectsAuthoredVisual(345));
        Assert.IsTrue(catalog.ExpectsAuthoredVisual(346));

        SkillVisualResolution rage = catalog.Resolve(345, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, rage.Status);
        Assert.AreEqual("skill.at.345", rage.VisualKey);
        Assert.AreEqual("at_sonic_rage_fl", rage.Actions[1].AssetKey);
        Assert.AreEqual(SkillVisualPartKind.Projectile, rage.Actions[1].Kind);

        SkillVisualResolution force = catalog.Resolve(346, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, force.Status);
        Assert.AreEqual("skill.oa.346", force.VisualKey);
        Assert.AreEqual("oa_force_rage_fl", force.Actions[1].AssetKey);
    }

    [Test]
    public void Flying_mix_cast_defers_shot_until_server_wall_not_hit_time()
    {
        var cast = new MagicCastData();
        cast.SkillId = 7;
        float hitMs = 1900f;
        float flightMs = 400f;
        var timing = new SkillPlanTiming(hitMs, flightMs, SkillPlanPhaseLength.Clips(new[] { 0.8f }), 0.44f, 10, true, 99, 0);
        cast.Setup(timing, false);

        Assert.AreEqual(1.9f, cast.HitTime, 0.001f);
        Assert.AreEqual(0.4f, cast.FlightTime, 0.001f);
        Assert.AreEqual(1.5f, cast.serverTimeToShoot, 0.001f);
        Assert.Less(cast.serverTimeToShoot, cast.HitTime - 0.01f,
            "Interlude fly release is hitTime − flightTime, not cast start or raw hitTime");
        Assert.Greater(cast.AnimationShotAtSeconds, 0.1f);
        Assert.AreNotEqual(cast.serverTimeToShoot, 0f);
    }

    [Test]
    public void Sonic_blaster_no_flight_pins_shot_to_hit_wall()
    {
        var cast = new MagicCastData();
        cast.SkillId = 6;
        var timing = new SkillPlanTiming(1596, 0f, SkillPlanPhaseLength.Clips(new[] { 0.8f }), 0.44f, 10, true, 99, 0);
        cast.Setup(timing, false);

        Assert.AreEqual(0f, cast.FlightTime, 0.001f);
        Assert.AreEqual(cast.HitTime, cast.serverTimeToShoot, 0.001f);
    }
}