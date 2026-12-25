using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Comprehensive EditMode tests for Interlude abnormal visual effects (#2263):
/// full bitmask-to-effect table, Resources asset presence, spawn/delta attach & detach,
/// animator freeze, material tint, BigHead/BigBody scale, pool/despawn cleanup, and fail-loud checks.
/// </summary>
public sealed class AbnormalVisualEffects2263EditModeTests
{
    readonly List<UnityEngine.Object> _cleanup = new List<UnityEngine.Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                UnityEngine.Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();
    }

    GameObject Track(GameObject go)
    {
        _cleanup.Add(go);
        return go;
    }

    Material Track(Material mat)
    {
        _cleanup.Add(mat);
        return mat;
    }

    [Test]
    public void AllDescriptors_have_unique_flags_sources_and_existing_resources()
    {
        var seenFlags = new HashSet<AbnormalAveFlags>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        Assert.GreaterOrEqual(AbnormalVisualCatalog.AllDescriptors.Length, 29);

        for (int i = 0; i < AbnormalVisualCatalog.AllDescriptors.Length; i++)
        {
            AbnormalVisualDescriptor desc = AbnormalVisualCatalog.AllDescriptors[i];
            Assert.AreNotEqual(AbnormalAveFlags.None, desc.Flag, "Descriptor flag must be non-zero");
            Assert.IsTrue(seenFlags.Add(desc.Flag), "Duplicate flag: " + desc.Flag);
            Assert.IsFalse(string.IsNullOrEmpty(desc.InterludeName), "Missing InterludeName for " + desc.Flag);
            Assert.IsTrue(seenNames.Add(desc.InterludeName), "Duplicate InterludeName: " + desc.InterludeName);
            Assert.IsFalse(string.IsNullOrEmpty(desc.SourceReference), "Missing SourceReference for " + desc.InterludeName);
            Assert.IsTrue(desc.NormalBitMask != 0u || desc.SpecialBitMask != 0u,
                "Descriptor must define either NormalBitMask or SpecialBitMask: " + desc.InterludeName);

            if (!string.IsNullOrEmpty(desc.ResourcePath))
            {
                UnityEngine.Object asset = Resources.Load<UnityEngine.Object>(desc.ResourcePath);
                Assert.IsNotNull(asset,
                    "Mapped Interlude asset missing in Resources for " + desc.InterludeName + ": " + desc.ResourcePath);
            }
        }
    }

    [Test]
    public void DecodeMask_maps_every_official_interlude_bit_1_to_1()
    {
        uint allNormal = 0u;
        uint allSpecial = 0u;
        AbnormalAveFlags expectedAll = AbnormalAveFlags.None;

        for (int i = 0; i < AbnormalVisualCatalog.AllDescriptors.Length; i++)
        {
            AbnormalVisualDescriptor desc = AbnormalVisualCatalog.AllDescriptors[i];
            AbnormalAveFlags decoded = AbnormalVisualCatalog.DecodeMask(desc.NormalBitMask, desc.SpecialBitMask);
            Assert.AreEqual(desc.Flag, decoded, "Bit mismatch for " + desc.InterludeName);

            List<AbnormalVisualDescriptor> resolved = AbnormalVisualCatalog.ResolveDescriptors(desc.NormalBitMask, desc.SpecialBitMask);
            Assert.AreEqual(1, resolved.Count, "Expected single descriptor for " + desc.InterludeName);
            Assert.AreEqual(desc.Flag, resolved[0].Flag);

            allNormal |= desc.NormalBitMask;
            allSpecial |= desc.SpecialBitMask;
            expectedAll |= desc.Flag;
        }

        Assert.AreEqual(expectedAll, AbnormalVisualCatalog.DecodeMask(allNormal, allSpecial));
        Assert.AreEqual(AbnormalVisualCatalog.AllDescriptors.Length,
            AbnormalVisualCatalog.ResolveDescriptors(allNormal, allSpecial).Count);
    }

    [Test]
    public void DecodeMask_and_GetDescriptorOrThrow_fail_loud_naming_unmapped_bit()
    {
        var exNormal = Assert.Throws<ArgumentOutOfRangeException>(() => AbnormalVisualCatalog.DecodeMask(0x10000000u));
        StringAssert.Contains("10000000", exNormal.Message);

        var exSpecial = Assert.Throws<ArgumentOutOfRangeException>(() => AbnormalVisualCatalog.DecodeMask(0u, 0x00000002u));
        StringAssert.Contains("00000002", exSpecial.Message);

        var exKey = Assert.Throws<KeyNotFoundException>(
            () => AbnormalVisualCatalog.GetDescriptorOrThrow((AbnormalAveFlags)(1UL << 40)));
        StringAssert.Contains("0000010000000000", exKey.Message);
    }

    [Test]
    public void ResolveFlags_maps_all_backend_visuals_and_slots()
    {
        var effects = new List<EffectHolder>
        {
            new EffectHolder(96, 1, 20, "BLEEDING", "DOT_BLEEDING"),
            new EffectHolder(129, 1, 30, "POISON", "DOT_POISON"),
            new EffectHolder(92, 1, 9, "STUN", "STUN"),
            new EffectHolder(1069, 1, 15, "SLEEP", "SLEEP"),
            new EffectHolder(1064, 1, 30, "SILENCE", "SILENCE"),
            new EffectHolder(1201, 1, 30, "ROOT_MAGICALLY", "ROOT"),
            new EffectHolder(1042, 1, 30, "PARALYZE", "PARALYZE"),
            new EffectHolder(1170, 1, 10, "PARALYZE", "FLESH_STONE"),
            new EffectHolder(4382, 1, 60, "BIG_HEAD", "BIG_HEAD"),
            new EffectHolder(441, 1, 60, "FORCE_MEDITATION", "FLOATING_ROOT"),
            new EffectHolder(221, 1, 120, "", "STEALTH"),
            new EffectHolder(110, 1, 30, "PD_UP_SPECIAL", "ULTIMATE_DEFENCE"),
            new EffectHolder(1092, 1, 10, "TURN_FLEE", "TURN_FLEE"),
            new EffectHolder(442, 1, 10, "INVINCIBILITY", "INVINCIBILITY"),
        };

        AbnormalAveFlags resolved = AbnormalVisualCatalog.ResolveFlags(effects);

        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.DotBleeding);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.DotPoison);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.Stun);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.Sleep);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.Silence);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.Root);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.Paralyze);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.FleshStone);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.BigHead);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.FloatingRoot);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.Stealth);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.UltimateDefence);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.TurnFlee);
        Assert.AreNotEqual(AbnormalAveFlags.None, resolved & AbnormalAveFlags.Invincibility);

        // Comma-separated Mobius visual strings and AVE_ prefix aliases.
        Assert.AreEqual(AbnormalAveFlags.DotFire | AbnormalAveFlags.Freezing,
            AbnormalVisualCatalog.ParseVisualName("AVE_DOT_FIRE, FREEZING"));
    }

    [Test]
    public void ResolvePose_and_TryResolveTint_follow_interlude_priority()
    {
        Assert.AreEqual(AbnormalPoseKind.Petrify,
            AbnormalVisualCatalog.ResolvePose(AbnormalAveFlags.FleshStone | AbnormalAveFlags.Freezing | AbnormalAveFlags.Stun));
        Assert.AreEqual(AbnormalPoseKind.Freeze,
            AbnormalVisualCatalog.ResolvePose(AbnormalAveFlags.Freezing | AbnormalAveFlags.Paralyze | AbnormalAveFlags.Sleep));
        Assert.AreEqual(AbnormalPoseKind.Paralyze,
            AbnormalVisualCatalog.ResolvePose(AbnormalAveFlags.Paralyze | AbnormalAveFlags.Stun));
        Assert.AreEqual(AbnormalPoseKind.Idle,
            AbnormalVisualCatalog.ResolvePose(AbnormalAveFlags.Sleep | AbnormalAveFlags.DotPoison));
        Assert.AreEqual(AbnormalPoseKind.None,
            AbnormalVisualCatalog.ResolvePose(AbnormalAveFlags.DotBleeding | AbnormalAveFlags.DotPoison));

        Assert.IsTrue(AbnormalVisualCatalog.TryResolveTint(AbnormalAveFlags.FleshStone | AbnormalAveFlags.Freezing, out Color stone));
        Assert.AreEqual(AbnormalVisualCatalog.StoneTintColor, stone);

        Assert.IsFalse(AbnormalVisualCatalog.TryResolveTint(AbnormalAveFlags.Freezing, out _));
        Assert.IsTrue(AbnormalVisualCatalog.TryResolveTint(AbnormalAveFlags.Freezing | AbnormalAveFlags.Blind, out Color blind));
        Assert.AreEqual(AbnormalVisualCatalog.BlindTintColor, blind);

        Assert.IsFalse(AbnormalVisualCatalog.TryResolveTint(AbnormalAveFlags.DotPoison | AbnormalAveFlags.Root, out _));
    }

    [Test]
    public void EntityAbnormalVisuals_handles_spawn_delta_attach_detach_tint_freeze_and_scale()
    {
        GameObject pawn = Track(new GameObject("TestPawn_2263"));
        Entity entity = pawn.AddComponent<Entity>();
        Animator animator = pawn.AddComponent<Animator>();
        AnimPlayback.SetAnimatorSpeed(animator, 1f);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "BodyMesh";
        body.transform.SetParent(pawn.transform, false);
        MeshRenderer mr = body.GetComponent<MeshRenderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = Track(new Material(shader));
        Color originalColor = new Color(0.9f, 0.8f, 0.7f, 1f);
        mat.color = originalColor;
        mr.sharedMaterial = mat;

        GameObject head = new GameObject("Bip01 Head");
        head.transform.SetParent(pawn.transform, false);
        head.transform.localScale = Vector3.one;

        // 1. Spawn with DOT_BLEEDING | DOT_POISON | BIG_HEAD
        entity.SetAbnormalEffectMask(0x00000001u | 0x00000002u | 0x00002000u);
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsNotNull(visuals);
        Assert.AreEqual(AbnormalAveFlags.DotBleeding | AbnormalAveFlags.DotPoison | AbnormalAveFlags.BigHead, visuals.ActiveFlags);
        Assert.AreEqual(2, visuals.ActiveFxCount);
        Assert.IsNotNull(pawn.transform.Find("AVE_DOT_BLEEDING"));
        Assert.IsNotNull(head.transform.Find("AVE_DOT_POISON"));
        Assert.IsTrue(visuals.IsBigHeadApplied);
        Assert.AreEqual(Vector3.one * 2.0f, head.transform.localScale);
        Assert.IsFalse(visuals.IsAnimFrozen);
        Assert.IsFalse(visuals.IsTinted);

        // 2. Delta update to FREEZING | STUN (detaches bleed/poison/bighead, attaches baked STUN + freeze pose; no persistent FREEZING prefab/tint)
        entity.SetAbnormalEffectMask(0x01000000u | 0x00000040u);
        Assert.IsFalse(visuals.TryGetActiveFx(AbnormalAveFlags.DotBleeding, out _));
        Assert.IsFalse(visuals.TryGetActiveFx(AbnormalAveFlags.DotPoison, out _));
        Assert.IsFalse(visuals.IsBigHeadApplied);
        Assert.AreEqual(Vector3.one, head.transform.localScale);
        Assert.IsNull(pawn.transform.Find("AVE_FREEZING"));
        Assert.IsNotNull(head.transform.Find("AVE_STUN"));
        Assert.AreEqual(AbnormalPoseKind.Freeze, visuals.ActivePose);
        Assert.IsTrue(visuals.IsAnimFrozen);
        Assert.AreEqual(0f, animator.speed, 0.0001f);
        Assert.IsFalse(visuals.IsTinted);

        // 3. Delta update to FLESH_STONE | BIG_BODY
        entity.SetAbnormalEffectMask(0x00000800u | 0x00010000u);
        Assert.IsNull(pawn.transform.Find("AVE_FREEZING"));
        Assert.IsNull(head.transform.Find("AVE_STUN"));
        Assert.AreEqual(0, visuals.ActiveFxCount);
        Assert.AreEqual(AbnormalPoseKind.Petrify, visuals.ActivePose);
        Assert.IsTrue(visuals.IsAnimFrozen);
        Assert.AreEqual(AbnormalVisualCatalog.StoneTintColor, mat.color);
        Assert.IsTrue(visuals.IsBigBodyApplied);
        Assert.AreEqual(Vector3.one * 1.35f, pawn.transform.localScale);

        // 4. Clear all bits -> everything cleanly restored
        entity.SetAbnormalEffectMask(0u);
        Assert.AreEqual(AbnormalAveFlags.None, visuals.ActiveFlags);
        Assert.AreEqual(AbnormalPoseKind.None, visuals.ActivePose);
        Assert.AreEqual(0, visuals.ActiveFxCount);
        Assert.IsFalse(visuals.IsAnimFrozen);
        Assert.AreEqual(1f, animator.speed, 0.0001f);
        Assert.IsFalse(visuals.IsTinted);
        Assert.AreEqual(originalColor, mat.color);
        Assert.IsFalse(visuals.IsBigBodyApplied);
        Assert.AreEqual(Vector3.one, pawn.transform.localScale);
    }

    [Test]
    public void EntityAbnormalVisuals_cleans_up_on_pool_reset_and_disable()
    {
        GameObject pawn = Track(new GameObject("TestPawn_PoolReset_2263"));
        Entity entity = pawn.AddComponent<Entity>();
        Animator animator = pawn.AddComponent<Animator>();
        AnimPlayback.SetAnimatorSpeed(animator, 1f);

        GameObject head = new GameObject("Bip01 Head");
        head.transform.SetParent(pawn.transform, false);

        // Attach multiple effects and clear via ClearAbnormalState() (despawn / pool reuse)
        entity.SetAbnormalEffectMask(0x00000001u | 0x00000800u | 0x00002000u | 0x00010000u);
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.AreEqual(1, visuals.ActiveFxCount);
        Assert.IsTrue(visuals.IsAnimFrozen);
        Assert.IsTrue(visuals.IsBigHeadApplied);
        Assert.IsTrue(visuals.IsBigBodyApplied);

        entity.ClearAbnormalState();
        Assert.AreEqual(0u, entity.AbnormalEffectMask);
        Assert.AreEqual(0, visuals.ActiveFxCount);
        Assert.IsFalse(visuals.IsAnimFrozen);
        Assert.AreEqual(1f, animator.speed, 0.0001f);
        Assert.IsFalse(visuals.IsBigHeadApplied);
        Assert.AreEqual(Vector3.one, head.transform.localScale);
        Assert.IsFalse(visuals.IsBigBodyApplied);
        Assert.AreEqual(Vector3.one, pawn.transform.localScale);

        // Re-attach and deactivate GameObject -> OnDisable must clean up visuals
        entity.SetAbnormalEffectMask(0x00000002u | 0x00000040u);
        Assert.AreEqual(2, visuals.ActiveFxCount);
        pawn.SetActive(false);
        Assert.AreEqual(0, visuals.ActiveFxCount);
        Assert.AreEqual(AbnormalAveFlags.None, visuals.ActiveFlags);
    }

    [Test]
    public void EntityAbnormalVisuals_fails_loud_on_unknown_wire_bit_and_missing_head_bone()
    {
        GameObject pawn = Track(new GameObject("TestPawn_FailLoud_2263"));
        Entity entity = pawn.AddComponent<Entity>();

        // Unknown normal bit 0x10000000 combined with valid DOT_POISON (0x00000002):
        // must log an error naming 10000000 while still applying DOT_POISON.
        LogAssert.Expect(LogType.Error, new Regex(@"[AVE].*10000000"));
        entity.SetAbnormalEffectMask(0x10000000u | 0x00000002u);

        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.AreEqual(AbnormalAveFlags.DotPoison, visuals.ActiveFlags);
        Assert.AreEqual(1, visuals.ActiveFxCount);

        // BIG_HEAD without a head bone must log an error instead of silently doing nothing.
        LogAssert.Expect(LogType.Error, new Regex(@"[AVE_BIG_HEAD].*head bone missing"));
        entity.SetAbnormalEffectMask(0x00002000u);
        Assert.IsFalse(visuals.IsBigHeadApplied);
    }
}
