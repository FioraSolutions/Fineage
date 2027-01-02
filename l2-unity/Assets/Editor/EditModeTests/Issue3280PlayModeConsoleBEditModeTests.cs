using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3280: SkillCastVisualOutlive teardown, creature skill-run exit, weapon-shot ownership, spawn graph.</summary>
public sealed class Issue3280PlayModeConsoleBEditModeTests
{
    const string MonsterBasicControllerPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";
    const string SoulNBowComposite =
        "Assets/Resources/Data/Effects/soul_N_bow/soul_N_bow_composite.prefab";
    const string ItSoulShotComposite =
        "Assets/Resources/Data/Effects/imported-missing/it_soul_shot_d_ca/it_soul_shot_d_ca_composite.prefab";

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
        WeaponShotTable.Bind(new WeaponShotTable());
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
    public void Weapon_shot_composite_setup_marks_standalone_ownership_without_tag()
    {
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
    public void Monster_crossfade_missing_state_logs_and_does_not_throw()
    {
        const int MonsterId = 3280006;
        GameObject root = CreateMonsterWithAnimator(MonsterId);
        NetworkAnimationController body = root.GetComponent<NetworkAnimationController>();
        try
        {
            var missing = new Regex("\\[Animation\\] creature animator missing state=\\[wait_1HS\\]");
            LogAssert.Expect(LogType.Error, missing);
            _animations.PlayCreatureAnimation(MonsterId, "wait_1HS");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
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
}