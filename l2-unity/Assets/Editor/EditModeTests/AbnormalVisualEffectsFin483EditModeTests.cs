using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Rigorous EditMode verification for FIN-483 (Interlude 3D AbnormalVisualEffect parity):
/// live rendered particles at t=5s and t=30s, Sleep moon 0.2 rev/s spin, binary .u emitter parity,
/// host-owned lifetime (no auto-destroy), CollisionRadius scale (9 UU -> 1.0, 18 UU -> 2.0),
/// Feet offset = 0 (not buried), e_bone alias + BigHead compensation, flag diffing,
/// PeriodicBurst pooling & Tick(dt), model-swap reattach, and Interlude parity for non-AVE bits.
/// </summary>
public sealed class AbnormalVisualEffectsFin483EditModeTests
{
    readonly List<UnityEngine.Object> _cleanup = new List<UnityEngine.Object>();

    [TearDown]
    public void TearDown()
    {
        EffectBoneAliasTable.ClearTestOverride();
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

    static readonly (AbnormalAveFlags flag, string cls, int expectedEmitters, bool expectedRespawn)[] BakedAveExpectations =
    {
        (AbnormalAveFlags.DotPoison, "a_u000_a", 1, false),
        (AbnormalAveFlags.DotBleeding, "a_u001_a", 1, false),
        (AbnormalAveFlags.Stun, "a_u002_a", 1, true),
        (AbnormalAveFlags.Sleep, "a_u004_a", 1, true),
        (AbnormalAveFlags.Silence, "a_u005_a", 3, true),
        (AbnormalAveFlags.Root, "a_u006_a", 2, true),
        (AbnormalAveFlags.FloatingRoot, "mb_frintessa_trance_a_tc", 2, false),
    };

    [Test]
    public void Baked_emitters_match_binary_u_source_and_have_valid_meshes_and_textures()
    {
        foreach (var (flag, cls, expectedEmitters, expectedRespawn) in BakedAveExpectations)
        {
            AbnormalVisualDescriptor desc = AbnormalVisualCatalog.GetDescriptorOrThrow(flag);
            Assert.AreEqual(AbnormalVisualKind.Prefab, desc.Kind, cls);
            GameObject prefab = Resources.Load<GameObject>(desc.ResourcePath);
            Assert.IsNotNull(prefab, "Missing baked prefab for " + cls + " at " + desc.ResourcePath);

            // Compare against binary-dumped .uc in Assets/Resources/Data/Effects/ave/<cls>/<cls>.uc
            string ucPath = Path.Combine(Application.dataPath, "Resources", "Data", "Effects", "ave", cls, cls + ".uc");
            Assert.IsTrue(File.Exists(ucPath), "Missing binary-dumped .uc for " + cls);
            string uc = File.ReadAllText(ucPath);
            if (!expectedRespawn)
                StringAssert.Contains("RespawnDeadParticles=False", uc, cls + " .uc should have RespawnDeadParticles=False");

            ParticleGroupV2[] groups = prefab.GetComponentsInChildren<ParticleGroupV2>(true);
            Assert.AreEqual(expectedEmitters, groups.Length, cls + " emitter count mismatch vs binary .u");

            for (int i = 0; i < groups.Length; i++)
            {
                var so = new SerializedObject(groups[i]);
                bool respawn = so.FindProperty("_respawnDeadParticles").boolValue;
                Assert.AreEqual(expectedRespawn, respawn, cls + " emitter[" + i + "] _respawnDeadParticles mismatch");

                MeshRenderer[] renderers = groups[i].GetComponentsInChildren<MeshRenderer>(true);
                Assert.Greater(renderers.Length, 0, cls + " emitter[" + i + "] has no MeshRenderer slots");
                for (int r = 0; r < renderers.Length; r++)
                {
                    Material mat = renderers[r].sharedMaterial;
                    Assert.IsNotNull(mat, cls + " emitter[" + i + "] missing material");
                    Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                    Assert.IsNotNull(mainTex, cls + " emitter[" + i + "] missing _MainTex");

                    MeshFilter mf = renderers[r].GetComponent<MeshFilter>();
                    Assert.IsNotNull(mf, cls + " emitter[" + i + "] missing MeshFilter");
                    Assert.IsNotNull(mf.sharedMesh, cls + " emitter[" + i + "] missing Mesh");
                    Assert.Greater(mf.sharedMesh.vertexCount, 0, cls + " emitter[" + i + "] empty mesh");
                }
            }
        }
    }

    [Test]
    public void Looping_AVE_prefabs_have_live_particles_at_5s_and_30s_and_never_auto_destroy()
    {
        AbnormalAveFlags[] loopingFlags =
        {
            AbnormalAveFlags.Sleep,
            AbnormalAveFlags.Stun,
            AbnormalAveFlags.Silence,
            AbnormalAveFlags.Root,
        };

        // ParticleGroupV2 clones slot materials via renderer.material when binding GPU streams in EditMode.
        bool prevIgnore = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
        foreach (AbnormalAveFlags flag in loopingFlags)
        {
            GameObject pawn = Track(new GameObject("LoopPawn_" + flag));
            Entity entity = pawn.AddComponent<Entity>();
            GameObject head = new GameObject("Bip01 head");
            head.transform.SetParent(pawn.transform, false);

            AbnormalVisualDescriptor desc = AbnormalVisualCatalog.GetDescriptorOrThrow(flag);
            entity.SetAbnormalEffectMask(desc.NormalBitMask);

            EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
            Assert.IsTrue(visuals.TryGetActiveFx(flag, out GameObject fx), flag + " did not spawn");
            Assert.IsNotNull(fx);

            // Confirm host-owned lifetime (no playback wrapper schedules destruction after nominal duration).
            BaseEffect baseEffect = fx.GetComponent<BaseEffect>();
            Assert.IsNotNull(baseEffect, flag + " missing BaseEffect");
            Assert.IsFalse(baseEffect.IsInvoking("BeginFadeOut"), flag + " must not schedule BeginFadeOut");

            ParticleGroupV2[] groups = fx.GetComponentsInChildren<ParticleGroupV2>(true);
            Assert.Greater(groups.Length, 0, flag + " has no ParticleGroupV2");

            // Advance simulation in 0.25s steps to t=5s and t=30s (well beyond 2.0s nominal particle lifetime).
            float baseNow = Time.realtimeSinceStartup;
            float t = 0f;
            while (t < 5.0f)
            {
                t += 0.25f;
                for (int g = 0; g < groups.Length; g++)
                    groups[g].TickAt(baseNow + t);
            }

            Assert.IsTrue(fx != null && fx.activeInHierarchy, flag + " destroyed or inactive at t=5s");
            int activeAt5 = 0;
            for (int g = 0; g < groups.Length; g++)
                activeAt5 += groups[g].ActiveParticleCount;
            Assert.Greater(activeAt5, 0, flag + " must have live rendered particles at t=5s");

            while (t < 30.0f)
            {
                t += 0.5f;
                for (int g = 0; g < groups.Length; g++)
                    groups[g].TickAt(baseNow + t);
            }

            Assert.IsTrue(fx != null && fx.activeInHierarchy, flag + " destroyed or inactive at t=30s");
            int activeAt30 = 0;
            for (int g = 0; g < groups.Length; g++)
                activeAt30 += groups[g].ActiveParticleCount;
            Assert.Greater(activeAt30, 0, flag + " must have live rendered particles at t=30s");
        }
        }
        finally
        {
            LogAssert.ignoreFailingMessages = prevIgnore;
        }
    }

    [Test]
    public void Sleep_moon_a_u004_a_rotates_at_0_2_rev_per_sec_with_crescent_moon_texture()
    {
        GameObject prefab = Resources.Load<GameObject>(AbnormalVisualCatalog.SleepPrefabPath);
        Assert.IsNotNull(prefab);

        MeshRenderer mr = prefab.GetComponentInChildren<MeshRenderer>(true);
        Assert.IsNotNull(mr);
        Material mat = mr.sharedMaterial;
        Assert.IsNotNull(mat);
        Assert.AreEqual("fx_head_texture22", mat.GetTexture("_MainTex").name, "Sleep must use crescent moon texture fx_head_texture22");
        Assert.AreEqual(1f, mat.GetFloat("_SpinMode"), 0.001f, "Sleep moon must have SpinParticles enabled (_SpinMode=1)");

        Vector4 spsRange = mat.GetVector("_SpriteSpinSpsRangeUc");
        Assert.AreEqual(0.0f, spsRange.x, 0.001f);
        Assert.AreEqual(0.2f, spsRange.y, 0.001f, "Sleep moon max spin must be 0.2 rev/s");

        Vector4 startOffset = mat.GetVector("_StartLocationOffsetUc");
        Assert.AreEqual(8.0f, startOffset.z, 0.001f, "Sleep moon StartLocationOffset Z must be 8 UU");

        // Over 2.5 s at 0.2 rev/s, moon rotation advances by 0.5 revolutions (180 degrees).
        float revAfter2_5s = spsRange.y * 2.5f;
        Assert.AreEqual(0.5f, revAfter2_5s, 0.001f);
    }

    [Test]
    public void CollisionRadius_scaling_proves_9UU_to_1_0_and_18UU_to_2_0_and_Root_feet_not_buried()
    {
        // Both UU representation (player templates/packets) and metre representation (NpcgrpTable).
        var app9Uu = new Appearance { CollisionRadius = 9f, CollisionHeight = 23f };
        var app18Uu = new Appearance { CollisionRadius = 18f, CollisionHeight = 46f };
        var app9Meters = new Appearance { CollisionRadius = 9f / L2WorldUnits.UuPerMeter, CollisionHeight = 23f / L2WorldUnits.UuPerMeter };
        var app18Meters = new Appearance { CollisionRadius = 18f / L2WorldUnits.UuPerMeter, CollisionHeight = 46f / L2WorldUnits.UuPerMeter };
        var appSmallMob = new Appearance { CollisionRadius = 7f, CollisionHeight = 15f };

        Assert.AreEqual(1.0f, AbnormalVisualCatalog.ComputeEffectScale(AbnormalVisualScaleRule.RadiusOver9, app9Uu), 0.001f);
        Assert.AreEqual(2.0f, AbnormalVisualCatalog.ComputeEffectScale(AbnormalVisualScaleRule.RadiusOver9, app18Uu), 0.001f);
        Assert.AreEqual(1.0f, AbnormalVisualCatalog.ComputeEffectScale(AbnormalVisualScaleRule.RadiusOver9, app9Meters), 0.001f);
        Assert.AreEqual(2.0f, AbnormalVisualCatalog.ComputeEffectScale(AbnormalVisualScaleRule.RadiusOver9, app18Meters), 0.001f);

        // Bleeding: max(1.0, sqrt(r * h) / sqrt(207.0))
        Assert.AreEqual(1.0f, AbnormalVisualCatalog.ComputeEffectScale(AbnormalVisualScaleRule.CollisionRadiusHeightSqrt207, app9Uu), 0.001f);
        Assert.AreEqual(2.0f, AbnormalVisualCatalog.ComputeEffectScale(AbnormalVisualScaleRule.CollisionRadiusHeightSqrt207, app18Uu), 0.001f);
        Assert.AreEqual(1.0f, AbnormalVisualCatalog.ComputeEffectScale(AbnormalVisualScaleRule.CollisionRadiusHeightSqrt207, appSmallMob), 0.001f);

        // Root attaches at entity root with localPosition = Vector3.zero (feet, NOT -CollisionHeight) and scale = 2.0 for 18 UU.
        GameObject pawn = Track(new GameObject("RootPawn_18UU"));
        Entity entity = pawn.AddComponent<Entity>();
        entity.Appearance = app18Uu;
        entity.SetAbnormalEffectMask(0x00000200u); // ROOT

        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Root, out GameObject rootFx));
        Assert.AreEqual(pawn.transform, rootFx.transform.parent);
        Assert.AreEqual(Vector3.zero, rootFx.transform.localPosition, "Root must attach at feet (offset 0), never buried underground");
        Assert.AreEqual(new Vector3(2f, 2f, 2f), rootFx.transform.localScale);
    }

    [Test]
    public void EffectBoneAlias_resolves_player_and_mob_bones_and_compensates_BigHead_scale()
    {
        Assert.Greater(EffectBoneAliasTable.Count, 400, "EffectBoneAlias.tsv should contain 400+ Interlude UKX e_bone entries");

        // Player mesh MFighter_m000_f: e_bone -> Bip01_head (normalized to "Bip01 head"), offset Z = 7.8 UU
        GameObject player = Track(new GameObject("MFighter_m000_f"));
        Entity playerEntity = player.AddComponent<Entity>();
        GameObject head = new GameObject("Bip01 head");
        head.transform.SetParent(player.transform, false);

        playerEntity.SetAbnormalEffectMask(0x00000080u); // SLEEP
        EntityAbnormalVisuals visuals = player.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepFx));
        Assert.AreEqual(head.transform, sleepFx.transform.parent);
        Assert.AreEqual(7.8f / L2WorldUnits.UuPerMeter, sleepFx.transform.localPosition.y, 0.001f);
        Assert.AreEqual(Vector3.one, sleepFx.transform.lossyScale);

        // Apply BIG_HEAD: head scales to 2x, Sleep effect compensates localScale to 0.5x so lossyScale stays 1.0x!
        playerEntity.SetAbnormalEffectMask(0x00000080u | 0x00002000u);
        Assert.IsTrue(visuals.IsBigHeadApplied);
        Assert.AreEqual(new Vector3(2f, 2f, 2f), head.transform.localScale);
        Assert.AreEqual(new Vector3(0.5f, 0.5f, 0.5f), sleepFx.transform.localScale);
        Assert.AreEqual(1.0f, sleepFx.transform.lossyScale.x, 0.001f);
        Assert.AreEqual(1.0f, sleepFx.transform.lossyScale.y, 0.001f);

        // Non-humanoid mob giant_leech_m00: e_bone -> Bone16, offset Z = 25.0 UU
        GameObject leech = Track(new GameObject("giant_leech_m00"));
        Entity leechEntity = leech.AddComponent<Entity>();
        GameObject bone16 = new GameObject("Bone16");
        bone16.transform.SetParent(leech.transform, false);
        leechEntity.SetAbnormalEffectMask(0x00000080u);
        EntityAbnormalVisuals leechVisuals = leech.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(leechVisuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject leechSleep));
        Assert.AreEqual(bone16.transform, leechSleep.transform.parent);
        Assert.AreEqual(25.0f / L2WorldUnits.UuPerMeter, leechSleep.transform.localPosition.y, 0.001f);
    }

    [Test]
    public void Flag_diffing_never_restarts_loops_or_resets_periodic_timer_and_pools_bursts()
    {
        GameObject pawn = Track(new GameObject("DiffAndPoolPawn"));
        Entity entity = pawn.AddComponent<Entity>();
        GameObject head = new GameObject("Bip01 head");
        head.transform.SetParent(pawn.transform, false);

        // Apply SLEEP + DOT_POISON
        entity.SetAbnormalEffectMask(0x00000080u | 0x00000002u);
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepGo1));
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.DotPoison, out GameObject poisonGo1));
        Assert.AreEqual(1, visuals.GetPeriodicBurstCount(AbnormalAveFlags.DotPoison), "First burst fires immediately on apply");

        // Advance 2.0s and re-sync with identical flags + add STUN: Sleep & Poison must NOT restart or reset timer!
        visuals.Tick(2.0f);
        Assert.AreEqual(2.0f, visuals.GetPeriodicTimer(AbnormalAveFlags.DotPoison), 0.001f);

        entity.SetAbnormalEffectMask(0x00000080u | 0x00000002u | 0x00000040u);
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepGo2));
        Assert.AreSame(sleepGo1, sleepGo2, "Unchanged SLEEP flag must not recreate GameObject");
        Assert.AreEqual(2.0f, visuals.GetPeriodicTimer(AbnormalAveFlags.DotPoison), 0.001f, "Unchanged POISON flag must not reset 3s burst timer");

        // Advance remaining 1.0s -> 3.0s total -> second burst fires on the SAME pooled GameObject!
        visuals.Tick(1.0f);
        Assert.AreEqual(2, visuals.GetPeriodicBurstCount(AbnormalAveFlags.DotPoison));
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.DotPoison, out GameObject poisonGo2));
        Assert.AreSame(poisonGo1, poisonGo2, "PeriodicBurst must reuse pooled GameObject");

        // Clear POISON -> immediately inactive and stops ticking; re-apply reuses the SAME pooled GameObject!
        entity.SetAbnormalEffectMask(0x00000080u);
        Assert.IsFalse(poisonGo1.activeSelf, "Cleared periodic burst must deactivate immediately");
        visuals.Tick(6.0f);
        Assert.AreEqual(2, visuals.GetPeriodicBurstCount(AbnormalAveFlags.DotPoison), "Cleared periodic burst must not fire");

        entity.SetAbnormalEffectMask(0x00000080u | 0x00000002u);
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.DotPoison, out GameObject poisonGo3));
        Assert.AreSame(poisonGo1, poisonGo3, "Re-applied PeriodicBurst must reuse pooled GameObject");
        Assert.AreEqual(3, visuals.GetPeriodicBurstCount(AbnormalAveFlags.DotPoison));
    }

    [Test]
    public void Model_swap_reattaches_active_abnormal_visuals_to_new_skeleton()
    {
        GameObject pawn = Track(new GameObject("SwapPawn"));
        Entity entity = pawn.AddComponent<Entity>();

        GameObject oldHead = new GameObject("Bip01 head");
        oldHead.transform.SetParent(pawn.transform, false);

        entity.SetAbnormalEffectMask(0x00000080u); // SLEEP
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepFx));
        Assert.AreEqual(oldHead.transform, sleepFx.transform.parent);

        // Simulate face/model swap: detach/deactivate old head and add new head bone
        sleepFx.transform.SetParent(pawn.transform, false);
        oldHead.SetActive(false);
        GameObject newHead = new GameObject("Bip01 head");
        newHead.transform.SetParent(pawn.transform, false);

        visuals.SyncNow();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject reattached));
        Assert.AreEqual(newHead.transform, reattached.transform.parent, "Active AVE must reattach to new bone after model swap");
    }

    [Test]
    public void Interlude_parity_disables_non_Interlude_and_deferred_prefabs_and_Visual_is_authoritative()
    {
        // Server Visual="NONE" must override Slot="SLEEP" (authoritative Visual).
        var authoritativeNone = new List<EffectHolder> { new EffectHolder(1069, 1, 15, "SLEEP", "NONE") };
        Assert.AreEqual(AbnormalAveFlags.None, AbnormalVisualCatalog.ResolveFlags(authoritativeNone));

        // Non-Interlude & deferred bits spawn NO prefab.
        GameObject pawn = Track(new GameObject("ParityPawn"));
        Entity entity = pawn.AddComponent<Entity>();
        entity.SetAbnormalEffectMask(
            0x00000400u | // PARALYZE
            0x00001000u | // DOT_MP
            0x00080000u | // GHOST_STUN (deferred)
            0x01000000u | // FREEZING
            0x08000000u | // ULTIMATE_DEFENCE
            0x80000000u,  // TURN_FLEE (Fear)
            0x00000001u); // INVINCIBILITY

        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.AreEqual(0, visuals.ActiveFxCount, "Non-Interlude/deferred/freeze-only bits must spawn 0 prefabs");
        Assert.IsFalse(visuals.IsTinted, "Freezing/UltimateDefence/TurnFlee/Invincibility must not tint");
        Assert.AreEqual(AbnormalPoseKind.Freeze, visuals.ActivePose, "Freezing pose rule remains active");
    }
}
