using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3280: SkillCastVisualOutlive teardown, creature skill-run exit, weapon-shot ownership, spawn graph.</summary>
public sealed class Issue3280PlayModeConsoleBEditModeTests
{
    const string MonsterBasicControllerPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";
    const string PawnPath = "Assets/Resources/Data/Animations/Human/FFighter/Pawn_FFighter.prefab";
    const string SoulNBowComposite =
        "Assets/Resources/Data/Effects/soul_N_bow/soul_N_bow_composite.prefab";
    const string ItSoulShotComposite =
        "Assets/Resources/Data/Effects/imported-missing/it_soul_shot_d_ca/it_soul_shot_d_ca_composite.prefab";
    const string SampleCastClip =
        "Assets/Resources/Data/Animations/Elf/FElf/Clips/FElf_m000_b.ao_MagicShot_FElf.anim";

    static readonly BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

    AnimationManager _animations;
    IAnimationManager _previousAnimations;

    [SetUp]
    public void SetUp()
    {
        _animations = new AnimationManager();
        _previousAnimations = ControllerPacketServices.Animations;
        ControllerPacketServices.Bind(animations: _animations);
        AnimTweenTable.Instance.Initialize();
    }

    [TearDown]
    public void TearDown() => ControllerPacketServices.Bind(animations: _previousAnimations);

    [Test]
    public void EndForCaster_skips_destroyed_outlive_tracker_without_throw()
    {
        const int CasterId = 3280003;
        var go = new GameObject("outlive-destroyed-3280");
        go.AddComponent<SkillCastVisualOutlive>();
        SkillCastVisualOutlive.AttachIfNeeded(go, 3f, CasterId);
        Object.DestroyImmediate(go);

        LogAssert.NoUnexpectedReceived();
        Assert.DoesNotThrow(() => SkillCastVisualOutlive.EndForCaster(CasterId));
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void SetSpTimeAtk_on_monster_animator_does_not_log_missing_sptimeatk()
    {
        const int MonsterId = 3280004;
        GameObject root = CreateMonsterWithAnimator(MonsterId);
        try
        {
            LogAssert.NoUnexpectedReceived();
            _animations.SetSpTimeAtk(MonsterId, 4000);
            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Weapon_shot_composites_from_catalog_have_standalone_flag_and_play_without_tag()
    {
        IReadOnlyList<string> paths = WeaponShotCompositeCatalog.AllCompositeAssetPaths();
        Assert.AreEqual(16, paths.Count, "weapon_shot.int + it_* shot composites");

        for (int i = 0; i < paths.Count; i++)
        {
            string assetPath = paths[i];
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            Assert.IsNotNull(prefab, assetPath);
            var serialized = new SerializedObject(prefab.GetComponent<CompositeEffectV2>());
            SerializedProperty flag = serialized.FindProperty("_standaloneWeaponShotVisual");
            Assert.IsNotNull(flag, assetPath + " missing _standaloneWeaponShotVisual");
            Assert.IsTrue(flag.boolValue, assetPath + " must set _standaloneWeaponShotVisual");
        }

        AssertWeaponShotCompositePlaysWithoutTag(SoulNBowComposite);
        AssertWeaponShotCompositePlaysWithoutTag(ItSoulShotComposite);
    }

    static void AssertWeaponShotCompositePlaysWithoutTag(string assetPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        Assert.IsNotNull(prefab, assetPath);
        CompositeEffectV2 template = prefab.GetComponent<CompositeEffectV2>();
        Assert.IsNotNull(template);

        var attach = new GameObject("weapon-shot-3280").transform;
        CompositeEffectV2 instance = Object.Instantiate(template, attach);
        try
        {
            instance.Setup(ScriptableObject.CreateInstance<EffectParticle>(), new MagicCastData(), attach);
            Assert.AreEqual(
                CompositeEffectVisualOwnership.StandaloneWeaponShot,
                ReadVisualOwnership(instance));
            LogAssert.NoUnexpectedReceived();
            instance.Play();
            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(attach.gameObject);
        }
    }

    [Test]
    public void CompleteSkillRunPresentation_creature_crossfades_bare_wait_not_player_suffix()
    {
        const int MonsterId = 3280005;
        GameObject root = CreateMonsterWithAnimator(MonsterId);
        NetworkAnimationController body = root.GetComponent<NetworkAnimationController>();
        try
        {
            body.EditModeResetCrossFadeCount();
            SkillExecutionPlan plan = new SkillExecutionPlan(
                4099,
                1,
                SkillPlanKind.Magic,
                new SkillPlanPhase[0],
                AnimChannel.Kind.Cast,
                new SkillPlanTiming(4000, 0f, new SkillPlanPhaseLength[0], 0f, 0, false, 0, 4000));
            LogAssert.NoUnexpectedReceived();
            _animations.CompleteSkillRunPresentation(MonsterId, plan, SkillRunEnd.Completed);
            LogAssert.NoUnexpectedReceived();
            Assert.Greater(body.EditModeCrossFadeInFixedTimeCount, 0);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void CompleteSkillRunPresentation_remote_user_blends_out_cast_graph_to_stance()
    {
        const int RemoteId = 3280007;
        GameObject root = CreateRemoteUserWithNetworkController(RemoteId, out UserEntity user, out NetworkAnimationController body);
        try
        {
            _animations.RegisterController(RemoteId, body, user);
            EntitySpawnShared.InitializePlayerAnimation(body, user);

            Assert.IsTrue(
                _animations.IsCreatureController(RemoteId),
                "remote users register NetworkAnimationController — must not use monster SMB exit");
            Assert.IsFalse(
                SkillRunPresentationPolicy.UsesMonsterSkillRunStanceExit(root.GetComponent<UserEntity>()));

            EditModeMotionPipelineHarness.EnsureBarePawnRig(body);
            body.OnSpawnActivated();
            Assert.IsTrue(body.IsMotionGraphBound);

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(SampleCastClip);
            Assert.IsNotNull(clip, SampleCastClip);
            Assert.IsTrue(body.TryPlayOneShot(clip));
            Assert.IsTrue(body.IsCastClipActive, "precondition: cast overlay active");

            body.EditModeResetCrossFadeCount();
            SkillExecutionPlan plan = new SkillExecutionPlan(
                1177,
                1,
                SkillPlanKind.Magic,
                new SkillPlanPhase[0],
                AnimChannel.Kind.Cast,
                new SkillPlanTiming(1500, 0f, new SkillPlanPhaseLength[0], 0f, 0, false, 0, 1500));

            LogAssert.NoUnexpectedReceived();
            _animations.CompleteSkillRunPresentation(RemoteId, plan, SkillRunEnd.Completed);
            LogAssert.NoUnexpectedReceived();

            Assert.Greater(body.EditModeCrossFadeInFixedTimeCount, 0, "player stance crossfade after cast");
            Assert.IsTrue(
                body.IsBlendingOut || !body.IsCastClipActive,
                "BlendOutCastClip(duration) starts a blend; IsCastClipActive may stay true until the blend finishes");
            float blendBudget = 3f;
            while ((body.IsCastClipActive || body.CastOverlayMixerWeight > 0.01f) && blendBudget > 0f)
            {
                body.EvaluateMotionGraph(0.08f);
                blendBudget -= 0.08f;
            }

            Assert.IsFalse(body.IsCastClipActive, "cast overlay inactive after blend-out elapses");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Monster_crossfade_missing_state_logs_once_per_state_and_does_not_throw()
    {
        const int MonsterId = 3280006;
        GameObject root = CreateMonsterWithAnimator(MonsterId);
        NetworkAnimationController body = root.GetComponent<NetworkAnimationController>();
        try
        {
            var missing = new Regex("\\[Animation\\] creature animator missing state=\\[wait_1HS\\]");
            LogAssert.Expect(LogType.Error, missing);
            _animations.PlayCreatureAnimation(MonsterId, "wait_1HS");
            LogAssert.NoUnexpectedReceived();
            _animations.PlayCreatureAnimation(MonsterId, "wait_1HS");
            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Monster_crossfade_null_animator_does_not_throw()
    {
        var root = new GameObject("null-animator-stub-3280");
        var body = root.AddComponent<NetworkAnimationController>();
        try
        {
            LogAssert.NoUnexpectedReceived();
            Assert.IsFalse(MonsterCrossFade.TryPlayRaw(body, MonsterAnim.Wait, 0.2f));
            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void DriveInt_preserves_objectId_when_animator_lacks_parameter()
    {
        var go = new GameObject("objectid-no-param-3280");
        var animator = go.AddComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            MonsterBasicControllerPath);
        var body = go.AddComponent<BaseAnimationController>();
        const int Id = 3280008;
        LogAssert.NoUnexpectedReceived();
        body.SetInt(AnimatorUtils.OBJECT_ID, Id);
        FieldInfo objectId = typeof(BaseAnimationController).GetField("_objectId", InstanceNonPublic);
        Assert.IsNotNull(objectId);
        Assert.AreEqual(Id, objectId.GetValue(body));
        LogAssert.NoUnexpectedReceived();
        Object.DestroyImmediate(go);
    }

    [Test]
    public void PlacePawn_hidden_pawn_binds_graph_without_motion_pipeline_error_and_stays_hidden()
    {
        EditModeLobbyScopeHarness harness = null;
        GameObject slot = null;
        GameObject pawn = null;
        try
        {
            harness = EditModeLobbyScopeHarness.Create("lobby-place-pawn-3280");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath);
            Assert.IsNotNull(prefab, PawnPath);
            pawn = harness.Builder.BuildCharacterBaseInterlude(
                CharacterRaceAnimation.FFighter,
                new PlayerAppearance(),
                EntityType.Pawn);
            Assert.IsFalse(pawn.activeSelf);

            UserGear gear = pawn.GetComponent<UserGear>();
            Assert.IsNotNull(gear);
            gear.Initialize(0, CharacterRaceAnimation.FFighter);
            Assert.AreEqual("hand", gear.WeaponAnim);

            var errors = new System.Collections.Generic.List<string>();
            void OnLog(string condition, string stack, LogType type)
            {
                if (type == LogType.Error && condition.Contains("[MotionPipeline]"))
                    errors.Add(condition);
            }

            Application.logMessageReceived += OnLog;
            try
            {
                slot = new GameObject("lobby-slots-3280");
                LobbyRosterHiddenPawnMarker marker = LobbyRosterHiddenPawnMarker.Attach(pawn, interactionEnabled: false);
                harness.Creator.PlacePawn(
                    pawn,
                    new Logongrp(),
                    CharacterRaceAnimation.FFighter,
                    "FFighterHidden",
                    slot,
                    null,
                    marker);

                StepControllerUpdate(pawn.GetComponent<BaseAnimationController>());
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }

            Assert.AreEqual(0, errors.Count, string.Join("; ", errors));
            BaseAnimationController body = pawn.GetComponent<BaseAnimationController>();
            Assert.IsNotNull(body);
            Assert.IsTrue(body.IsMotionGraphBound);
            Assert.IsTrue(pawn.GetComponentInChildren<Renderer>(true).forceRenderingOff, "hidden pawn stays visually hidden");
        }
        finally
        {
            if (slot != null)
                Object.DestroyImmediate(slot);
            if (pawn != null)
                Object.DestroyImmediate(pawn);
            harness?.Dispose();
        }
    }

    [Test]
    public void Disabled_creature_animator_skips_crossfade_without_queue()
    {
        const int MonsterId = 3280009;
        GameObject root = CreateMonsterWithAnimator(MonsterId);
        NetworkAnimationController body = root.GetComponent<NetworkAnimationController>();
        Animator animator = body.GetAnimator();
        try
        {
            animator.enabled = false;
            body.EditModeResetCrossFadeCount();
            LogAssert.NoUnexpectedReceived();
            _animations.PlayCreatureAnimation(MonsterId, MonsterAnim.Wait);
            LogAssert.NoUnexpectedReceived();
            Assert.AreEqual(0, body.EditModeCrossFadeInFixedTimeCount, "no crossfade while animator disabled");

            animator.enabled = true;
            Assert.AreEqual(
                0,
                body.EditModeCrossFadeInFixedTimeCount,
                "no deferred queue — spawn/re-enable paths set stance separately");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static void StepControllerUpdate(BaseAnimationController body)
    {
        MethodInfo update = typeof(BaseAnimationController).GetMethod("Update", InstanceNonPublic);
        Assert.IsNotNull(update, "BaseAnimationController.Update");
        update.Invoke(body, null);
    }

    static CompositeEffectVisualOwnership ReadVisualOwnership(CompositePrefabEffect effect)
    {
        FieldInfo field = typeof(CompositePrefabEffect).GetField(
            "_visualOwnership",
            InstanceNonPublic);
        Assert.IsNotNull(field, "_visualOwnership");
        return (CompositeEffectVisualOwnership)field.GetValue(effect);
    }

    GameObject CreateMonsterWithAnimator(int objectId)
    {
        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterBasicControllerPath);
        Assert.IsNotNull(controller);

        var root = new GameObject("monster-3280-" + objectId);
        var entity = root.AddComponent<MonsterEntity>();
        entity.Identity = new EntityIdentity { Id = objectId, EntityType = EntityType.Monster, NpcId = 20001 };
        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        var body = root.AddComponent<NetworkAnimationController>();
        root.SetActive(true);
        _animations.RegisterController(objectId, body, entity);
        EntitySpawnShared.BindPawnAnimationManager(body, _animations, objectId);
        EntitySpawnShared.InitializeNpcAnimation(body);
        body.OnSpawnActivated();
        return root;
    }

    static GameObject CreateRemoteUserWithNetworkController(
        int objectId,
        out UserEntity user,
        out NetworkAnimationController body)
    {
        AnimatorOverrideController oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            "Assets/Resources/Data/Animations/Animator/Player/FElf.overrideController");
        Assert.IsNotNull(oc);

        var root = new GameObject("User_FElf_" + objectId);
        root.SetActive(true);

        user = root.AddComponent<UserEntity>();
        user.Identity = new EntityIdentity { Id = objectId, EntityType = EntityType.User };
        user.RaceId = CharacterRaceAnimation.FElf;
        var gear = root.AddComponent<UserGear>();
        gear.Initialize(objectId, CharacterRaceAnimation.FElf);
        typeof(Entity).GetField("_gear", InstanceNonPublic).SetValue(user, gear);

        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = oc;
        body = root.AddComponent<NetworkAnimationController>();

        return root;
    }
}