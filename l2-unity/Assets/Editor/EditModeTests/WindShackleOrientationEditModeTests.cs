using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Wind Shackle (skill 1206): m_u009_a / m_u009_c circles use PTDU_Normal (UseDirectionAs=4) and must lie
/// horizontally; BlackParticle must spawn on the polar ring. Fixed constants, no generator calls.
/// </summary>
public sealed class WindShackleOrientationEditModeTests
{
    const string Root = "Assets/Resources/Data/Effects/m_u009_a_v1206/";
    const string CastCircle = Root + "m_u009_a/SpriteEmitter0.mat";
    const string BlackParticle = Root + "m_u009_c/SpriteEmitter7.mat";
    const string Smoke = Root + "m_u009_c/SpriteEmitter8.mat";
    const string Ring = Root + "m_u009_c/SpriteEmitter9.mat";

    const float PtduNormal = 2f;
    const float SpinParticles = 1f;

    static Material Load(string path)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Assert.IsNotNull(m, "missing material " + path);
        return m;
    }

    static void AssertHorizontalNormal(string path)
    {
        Material m = Load(path);
        Assert.AreEqual(PtduNormal, m.GetFloat("_OrientationMode"), 1e-4f, path + " _OrientationMode (PTDU_Normal)");
        Vector4 n = m.GetVector("_SurfaceNormals");
        Assert.AreEqual(0f, n.x, 1e-4f, path + " _SurfaceNormals.x");
        Assert.AreEqual(1f, n.y, 1e-4f, path + " _SurfaceNormals.y");
        Assert.AreEqual(0f, n.z, 1e-4f, path + " _SurfaceNormals.z");
    }

    static void AssertSpinning(string path)
    {
        Material m = Load(path);
        Assert.AreEqual(SpinParticles, m.GetFloat("_SpinMode"), 1e-4f, path + " _SpinMode");
        Vector4 sps = m.GetVector("_SpriteSpinSpsRangeUc");
        Assert.IsTrue(Mathf.Abs(sps.x) > 1e-6f || Mathf.Abs(sps.y) > 1e-6f,
            path + " spin speed must be non-zero, got " + sps);
    }

    [Test]
    public void Cast_circle_lies_on_PTDU_Normal_and_spins()
    {
        AssertHorizontalNormal(CastCircle);
        AssertSpinning(CastCircle);
    }

    [Test]
    public void Target_smoke_lies_on_PTDU_Normal()
    {
        AssertHorizontalNormal(Smoke);
    }

    [Test]
    public void Target_ring_lies_on_PTDU_Normal_and_spins()
    {
        AssertHorizontalNormal(Ring);
        AssertSpinning(Ring);
    }

    [Test]
    public void Target_black_particles_spawn_on_polar_ring()
    {
        Material m = Load(BlackParticle);
        Assert.AreEqual(3f, m.GetFloat("_SpawnMode"), 1e-4f, "_SpawnMode (full TLS)");
        Assert.AreEqual(1f, m.GetFloat("_FullTlsShape"), 1e-4f, "_FullTlsShape (polar)");
        Assert.AreEqual(2f, m.GetFloat("_PtvdMode"), 1e-4f, "_PtvdMode (OwnerAndStart)");
        Vector4 phi = m.GetVector("_PolarPhiRangeUc");
        Assert.AreEqual(80f, phi.x, 1e-3f, "phi min");
        Assert.AreEqual(100f, phi.y, 1e-3f, "phi max");
    }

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
    public void Skill_1206_places_cast_at_caster_feet_and_shot_on_target_center()
    {
        SkillVisualResolution r = LoadCatalog().Resolve(1206, 1, _ => true);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status, "skill 1206 status");

        SkillVisualAction cast = null;
        SkillVisualAction shot = null;
        foreach (SkillVisualAction a in r.Actions)
        {
            if (a.Phase == "casting" && a.AssetKey == "m_u009_a") cast = a;
            if (a.Phase == "shot" && a.AssetKey == "m_u009_c") shot = a;
        }
        Assert.IsNotNull(cast, "skill 1206 casting m_u009_a");
        Assert.IsNotNull(shot, "skill 1206 shot m_u009_c");

        Assert.AreEqual(EffectAttachmentPoint.CasterTrail, cast.Attachment, "casting attachment");
        Assert.IsFalse(cast.OnTarget, "casting on caster");
        Assert.IsTrue(cast.Follow, "casting follow");
        Assert.IsTrue(cast.RelativeToCylinder, "casting relative-to-cylinder");
        Assert.AreEqual(0f, cast.OffsetX, 1e-4f, "casting offset x");
        Assert.AreEqual(0f, cast.OffsetY, 1e-4f, "casting offset y");
        Assert.AreEqual(-1f, cast.OffsetZ, 1e-4f, "casting offset z (cylinder units)");

        Assert.AreEqual(EffectAttachmentPoint.TargetCenter, shot.Attachment, "shot _ta ring at target cylinder center");
        Assert.AreEqual(0f, shot.OffsetX, 1e-4f, "shot offset x");
        Assert.AreEqual(0f, shot.OffsetY, 1e-4f, "shot offset y");
        Assert.AreEqual(0f, shot.OffsetZ, 1e-4f, "shot offset z");
        Assert.AreEqual(CompositePartSpawnTiming.OnAnimationShoot, shot.Timing, "shot timing");
    }
}
