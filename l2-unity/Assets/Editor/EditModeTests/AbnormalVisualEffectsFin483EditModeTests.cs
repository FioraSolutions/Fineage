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
            AbnormalAveFlags.FloatingRoot,
        };

        // ParticleGroupV2 clones slot materials via renderer.materials when a GO slot is first activated
        // in EditMode; Unity reports that once per such emitter activation. Expect exactly that message.
        var editModeMaterialClone = new Regex(@"Instantiating material due to calling renderer\.material during edit mode");
        for (int e = 0; e < 2; e++)
            LogAssert.Expect(LogType.Error, editModeMaterialClone);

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
                visuals.Tick(0.25f);
                for (int g = 0; g < groups.Length; g++)
                    groups[g].TickAt(baseNow + t);
            }

            Assert.IsTrue(fx != null && fx.activeInHierarchy, flag + " destroyed or inactive at t=5s");
            // Assert each emitter separately so a dead emitter cannot hide behind another one.
            for (int g = 0; g < groups.Length; g++)
                Assert.Greater(groups[g].ActiveParticleCount, 0,
                    flag + " emitter[" + g + "] '" + groups[g].name + "' must have live rendered particles at t=5s");

            while (t < 30.0f)
            {
                t += 0.5f;
                visuals.Tick(0.5f);
                for (int g = 0; g < groups.Length; g++)
                    groups[g].TickAt(baseNow + t);
            }

            Assert.IsTrue(fx != null && fx.activeInHierarchy, flag + " destroyed or inactive at t=30s");
            for (int g = 0; g < groups.Length; g++)
                Assert.Greater(groups[g].ActiveParticleCount, 0,
                    flag + " emitter[" + g + "] '" + groups[g].name + "' must have live rendered particles at t=30s");

            if (flag == AbnormalAveFlags.FloatingRoot)
            {
                Assert.AreEqual(AbnormalVisualPlayback.AutoResetLoop, desc.Playback,
                    "FloatingRoot mb_frintessa_trance_a_tc has AutoReset=True and must replay while the flag stays set");
                Assert.GreaterOrEqual(visuals.GetPeriodicBurstCount(flag), 3,
                    "FloatingRoot must AutoReset-replay after each 10 s particle lifetime (t=30s)");
            }
        }
    }

    [Test]
    public void Sleep_moon_a_u004_a_rotates_at_0_2_rev_per_sec_with_disc_texture()
    {
        GameObject prefab = Resources.Load<GameObject>(AbnormalVisualCatalog.SleepPrefabPath);
        Assert.IsNotNull(prefab);

        MeshRenderer mr = prefab.GetComponentInChildren<MeshRenderer>(true);
        Assert.IsNotNull(mr);
        Material mat = mr.sharedMaterial;
        Assert.IsNotNull(mat);
        Assert.AreEqual("fx_head_texture22", mat.GetTexture("_MainTex").name, "Sleep must use disc texture with concentric rings fx_head_texture22");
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

    GameObject MakeAliasSkeleton(Transform pawn, string label, out Transform aliasBone)
    {
        // Alias-mapped mesh: SkinnedMeshRenderer whose sharedMesh name is the Interlude mesh
        // MFighter_m000_f (EffectBoneAlias.tsv: e_bone -> Bip01_head).
        var skeleton = new GameObject(label);
        skeleton.transform.SetParent(pawn, false);
        var mesh = new Mesh { name = "MFighter_m000_f" };
        _cleanup.Add(mesh);
        skeleton.AddComponent<SkinnedMeshRenderer>().sharedMesh = mesh;
        var bone = new GameObject("Bip01 head");
        bone.transform.SetParent(skeleton.transform, false);
        aliasBone = bone.transform;
        return skeleton;
    }

    [Test]
    public void Model_swap_alias_mesh_destroyed_old_skeleton_respawns_effect_on_new_active_alias_bone()
    {
        GameObject pawn = Track(new GameObject("AliasSwapDestroyedPawn"));
        Entity entity = pawn.AddComponent<Entity>();
        GameObject oldSkeleton = MakeAliasSkeleton(pawn.transform, "OldSkeleton", out Transform oldBone);

        entity.SetAbnormalEffectMask(0x00000080u); // SLEEP
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepFx));
        Assert.AreEqual(oldBone, sleepFx.transform.parent, "Sleep must attach to the alias bone of the alias-mapped mesh");

        // Destroy the old skeleton: the attached effect is destroyed with its bone.
        UnityEngine.Object.DestroyImmediate(oldSkeleton);
        Assert.IsTrue(sleepFx == null, "Effect parented to the destroyed skeleton must be destroyed with it");

        GameObject newSkeleton = MakeAliasSkeleton(pawn.transform, "NewSkeleton", out Transform newBone);
        visuals.SyncNow();

        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject respawned),
            "Sleep must be respawned after its instance was destroyed with the old skeleton");
        Assert.AreNotSame(sleepFx, respawned);
        Assert.AreEqual(newBone, respawned.transform.parent, "Respawned Sleep must attach to the new skeleton's active alias bone");
        Assert.IsTrue(respawned.activeInHierarchy);

        visuals.SyncNow();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject again));
        Assert.AreSame(respawned, again, "Stable model must not respawn the effect again");
        Assert.AreEqual(newBone, again.transform.parent);
    }

    [Test]
    public void Model_swap_alias_mesh_deactivated_old_skeleton_moves_effect_to_new_active_alias_bone_without_loop()
    {
        GameObject pawn = Track(new GameObject("AliasSwapDeactivatedPawn"));
        Entity entity = pawn.AddComponent<Entity>();
        GameObject oldSkeleton = MakeAliasSkeleton(pawn.transform, "OldSkeleton", out Transform oldBone);

        entity.SetAbnormalEffectMask(0x00000080u); // SLEEP
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepFx));
        Assert.AreEqual(oldBone, sleepFx.transform.parent);

        // Deactivate old skeleton (kept in hierarchy) and add the new skeleton. Effect is NOT moved manually.
        oldSkeleton.SetActive(false);
        GameObject newSkeleton = MakeAliasSkeleton(pawn.transform, "NewSkeleton", out Transform newBone);

        visuals.SyncNow();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject moved));
        Assert.AreSame(sleepFx, moved, "Deactivated skeleton keeps the instance; it must be reattached, not recreated");
        Assert.AreEqual(newBone, moved.transform.parent, "Sleep must move to the new active skeleton's alias bone, not stay on the hidden bone");
        Assert.IsTrue(moved.activeInHierarchy, "Moved Sleep must be visible on the active skeleton");

        for (int i = 0; i < 5; i++)
        {
            visuals.SyncNow();
            visuals.Tick(0.1f);
            Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject stable));
            Assert.AreSame(sleepFx, stable, "No repeated swap/respawn loop after the model swap settled");
            Assert.AreEqual(newBone, stable.transform.parent, "Effect must stay on the new active alias bone");
        }
    }

    [Test]
    public void RotEmitter_bRotEmitter_spin_is_not_overwritten_by_per_frame_transform_refresh()
    {
        GameObject pawn = Track(new GameObject("RotEmitterPawn"));
        Entity entity = pawn.AddComponent<Entity>();
        MakeAliasSkeleton(pawn.transform, "Skeleton", out Transform bone);
        entity.SetAbnormalEffectMask(0x00000040u | 0x00000100u | 0x00000001u); // STUN + SILENCE + DOT_BLEEDING
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();

        var cases = new (AbnormalAveFlags flag, float yawUe)[]
        {
            (AbnormalAveFlags.Stun, -8000f),
            (AbnormalAveFlags.Silence, 1500f),
            (AbnormalAveFlags.DotBleeding, 10000f),
        };
        var before = new Dictionary<AbnormalAveFlags, Quaternion>();
        foreach (var c in cases)
        {
            Assert.IsTrue(visuals.TryGetActiveFx(c.flag, out GameObject fx), c.flag + " missing");
            before[c.flag] = fx.transform.rotation;
        }

        const float dt = 0.5f;
        for (int i = 0; i < 4; i++)
        {
            visuals.SyncNow();
            visuals.Tick(dt);
        }

        foreach (var c in cases)
        {
            Assert.IsTrue(visuals.TryGetActiveFx(c.flag, out GameObject fx));
            float expectedYaw = VectorUtils.ConvertRotToUnity(new Vector3(0f, c.yawUe, 0f)).y * dt * 4f;
            float delta = Quaternion.Angle(before[c.flag], fx.transform.rotation);
            Assert.AreEqual(Mathf.Abs(Mathf.DeltaAngle(0f, expectedYaw)), delta, 0.5f,
                c.flag + " bRotEmitter rotation must accumulate and survive ApplyFxTransform");
        }

        // Sleep has no bRotEmitter in lineageeffect.u: root orientation stays fixed.
        entity.SetAbnormalEffectMask(0x00000080u);
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleep));
        Quaternion s0 = sleep.transform.rotation;
        visuals.Tick(1f);
        Assert.AreEqual(0f, Quaternion.Angle(s0, sleep.transform.rotation), 0.01f);
    }

    [Test]
    public void Late_skeleton_after_flag_set_without_model_reattaches_alias_effect_from_root_fallback()
    {
        GameObject pawn = Track(new GameObject("LateSkeletonPawn"));
        Entity entity = pawn.AddComponent<Entity>();

        // Flag arrives before the model: no skeleton, so Sleep falls back to the entity root.
        entity.SetAbnormalEffectMask(0x00000080u); // SLEEP
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepFx));
        Assert.AreEqual(pawn.transform, sleepFx.transform.parent, "Without a skeleton Sleep must fall back to the entity root");

        visuals.SyncNow();
        Assert.AreEqual(pawn.transform, sleepFx.transform.parent);

        // Skeleton streams in later.
        MakeAliasSkeleton(pawn.transform, "LateSkeleton", out Transform bone);
        visuals.SyncNow();
        visuals.Tick(0.3f);

        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject attached));
        Assert.AreSame(sleepFx, attached, "Late skeleton must reattach the existing Sleep instance, not respawn it");
        Assert.AreEqual(bone, attached.transform.parent, "Sleep must move from the root fallback to the alias bone once the skeleton exists");
    }

    [Test]
    public void Late_new_skeleton_after_old_skeleton_removed_and_sync_on_root_fallback_reattaches_alias_effect()
    {
        GameObject pawn = Track(new GameObject("LateSwapPawn"));
        Entity entity = pawn.AddComponent<Entity>();
        GameObject oldSkeleton = MakeAliasSkeleton(pawn.transform, "OldSkeleton", out Transform oldBone);

        entity.SetAbnormalEffectMask(0x00000080u); // SLEEP
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepFx));
        Assert.AreEqual(oldBone, sleepFx.transform.parent);

        // Old skeleton removed, effect survives on the root; sync while no model exists caches the fallback.
        sleepFx.transform.SetParent(pawn.transform, false);
        UnityEngine.Object.DestroyImmediate(oldSkeleton);
        Assert.IsTrue(sleepFx != null);
        visuals.SyncNow();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject fallback));
        Assert.AreEqual(pawn.transform, fallback.transform.parent, "Without a skeleton Sleep must sit on the root fallback");

        // New skeleton arrives later.
        MakeAliasSkeleton(pawn.transform, "NewSkeleton", out Transform newBone);
        visuals.SyncNow();
        visuals.Tick(0.3f);

        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject moved));
        Assert.AreEqual(newBone, moved.transform.parent, "Sleep must reattach to the new skeleton alias bone after the root fallback");
    }

    [Test]
    public void Face_mesh_loaded_after_body_reresolves_face_preferred_alias()
    {
        GameObject pawn = Track(new GameObject("LateFacePawn"));
        Entity entity = pawn.AddComponent<Entity>();

        // Body mesh first (not a face mesh, no alias entry of its own) with the head bone.
        var body = new GameObject("Body");
        body.transform.SetParent(pawn.transform, false);
        var bodyMesh = new Mesh { name = "MFighter_m000_b" };
        _cleanup.Add(bodyMesh);
        body.AddComponent<SkinnedMeshRenderer>().sharedMesh = bodyMesh;
        var head = new GameObject("Bip01 head");
        head.transform.SetParent(pawn.transform, false);
        var neck = new GameObject("Bip01 neck");
        neck.transform.SetParent(pawn.transform, false);

        // Body alias maps to the neck bone, face alias maps to the head bone: the difference is observable.
        EffectBoneAliasTable.SetTestOverride(new Dictionary<string, EffectBoneAliasEntry>
        {
            { "MFighter_m000_b", new EffectBoneAliasEntry("MFighter_m000_b", "Bip01_neck", Vector3.zero) },
            { "MFighter_m000_f", new EffectBoneAliasEntry("MFighter_m000_f", "Bip01_head", Vector3.zero) },
        });

        entity.SetAbnormalEffectMask(0x00000080u); // SLEEP
        EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject sleepFx));
        Assert.AreEqual(neck.transform, sleepFx.transform.parent, "Body-only model resolves the body alias");

        // Face mesh _f arrives later.
        var face = new GameObject("Face");
        face.transform.SetParent(pawn.transform, false);
        var faceMesh = new Mesh { name = "MFighter_m000_f" };
        _cleanup.Add(faceMesh);
        face.AddComponent<SkinnedMeshRenderer>().sharedMesh = faceMesh;

        visuals.SyncNow();
        visuals.Tick(0.3f);

        Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out GameObject moved));
        Assert.AreSame(sleepFx, moved);
        Assert.AreEqual(head.transform, moved.transform.parent, "Sleep must re-resolve to the face-preferred alias bone once the _f mesh is loaded");
    }

    [Test]
    public void Bleeding_PawnRoot_sits_at_collision_cylinder_centre_while_Root_Feet_stays_at_zero()
    {
        // UE2 pawn Location is the collision cylinder centre (feet + CollisionHeight half-height).
        // UU representation (player packets) and metre representation (NpcgrpTable) must give the same height.
        var cases = new[]
        {
            new Appearance { CollisionRadius = 9f, CollisionHeight = 23f },
            new Appearance { CollisionRadius = 9f / L2WorldUnits.UuPerMeter, CollisionHeight = 23f / L2WorldUnits.UuPerMeter },
            new Appearance { CollisionRadius = 7f, CollisionHeight = 15f },
        };
        for (int i = 0; i < cases.Length; i++)
        {
            float expected = L2NameplateAnchor.CollisionHeightToUnityMeters(cases[i].CollisionHeight);
            Assert.Greater(expected, 0f);

            GameObject pawn = Track(new GameObject("BleedingPawn_" + i));
            Entity entity = pawn.AddComponent<Entity>();
            entity.Appearance = cases[i];
            entity.SetAbnormalEffectMask(0x00000001u); // DOT_BLEEDING (PawnRoot)

            EntityAbnormalVisuals visuals = pawn.GetComponent<EntityAbnormalVisuals>();
            Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.DotBleeding, out GameObject bleedFx));
            Assert.AreEqual(pawn.transform, bleedFx.transform.parent);
            Assert.Greater(bleedFx.transform.localPosition.y, 0f, "Bleeding (PawnRoot) must be raised to mid-body, not left at the feet");
            Assert.AreEqual(expected, bleedFx.transform.localPosition.y, 0.001f,
                "Bleeding (PawnRoot) must sit at feet + CollisionHeight (cylinder centre)");
            Assert.AreEqual(0f, bleedFx.transform.localPosition.x, 0.0001f);
            Assert.AreEqual(0f, bleedFx.transform.localPosition.z, 0.0001f);

            // Height survives periodic ticks (ApplyFxTransform runs every tick).
            visuals.Tick(0.5f);
            Assert.AreEqual(expected, bleedFx.transform.localPosition.y, 0.001f);

            entity.SetAbnormalEffectMask(0x00000200u); // ROOT (Feet)
            Assert.IsTrue(visuals.TryGetActiveFx(AbnormalAveFlags.Root, out GameObject rootFx));
            Assert.AreEqual(pawn.transform, rootFx.transform.parent);
            Assert.AreEqual(0f, rootFx.transform.localPosition.y, 0.0001f, "Root (Feet) must stay at Y=0");
        }

        // Missing CollisionHeight falls back to the default half-height instead of the feet.
        GameObject noHeight = Track(new GameObject("BleedingPawn_NoHeight"));
        Entity noHeightEntity = noHeight.AddComponent<Entity>();
        noHeightEntity.Appearance = new Appearance { CollisionRadius = 9f, CollisionHeight = 0f };
        noHeightEntity.SetAbnormalEffectMask(0x00000001u);
        Assert.IsTrue(noHeight.GetComponent<EntityAbnormalVisuals>().TryGetActiveFx(AbnormalAveFlags.DotBleeding, out GameObject fallbackFx));
        Assert.AreEqual(L2NameplateAnchor.DefaultCollisionHeightMeters, fallbackFx.transform.localPosition.y, 0.001f);
    }
}
