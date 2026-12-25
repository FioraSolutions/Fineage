using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// #2731: Petrification must freeze both <see cref="Animator"/> speed and the cast <see cref="PlayableGraph"/>.
/// </summary>
public sealed class PetrificationAnimFreeze2731EditModeTests
{
    const int ObjectId = 2731001;

    readonly List<UnityEngine.Object> _cleanup = new List<UnityEngine.Object>();
    string _controllerPath;

    [TearDown]
    public void TearDown()
    {
        AbnormalAnimFreezeGate.ClearAll();
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                UnityEngine.Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();
        if (!string.IsNullOrEmpty(_controllerPath))
        {
            UnityEditor.AssetDatabase.DeleteAsset(_controllerPath);
            _controllerPath = null;
        }
    }

    GameObject Track(GameObject go)
    {
        _cleanup.Add(go);
        return go;
    }

    [Test]
    public void Turn_stone_slot_resolves_to_petrify_pose()
    {
        var effects = new List<EffectHolder>
        {
            new EffectHolder(4515, 1, 30, "TURN_STONE", "FLESH_STONE"),
        };
        AbnormalAveFlags flags = AbnormalVisualCatalog.ResolveFlags(effects);
        Assert.AreEqual(AbnormalAveFlags.FleshStone, flags);
        Assert.AreEqual(AbnormalPoseKind.Petrify, AbnormalVisualCatalog.ResolvePose(flags));
    }

    [Test]
    public void Motion_graph_freeze_resists_controller_speed_match_and_direct_graph_evaluate()
    {
        BuildMotionPawn(out BaseAnimationController body, out Animator animator, out Transform motionRoot);
        body.Initialize();
        Assert.IsTrue(body.IsMotionGraphBound, "precondition: cast graph bound");

        Assert.Greater(ReadControllerPlayableSpeed(body), 0f, "precondition: controller playable speed > 0");
        double timeUnfrozen = ReadControllerPlayableTime(body);
        InvokeGraphEvaluateOnly(body, 0.35f);
        Assert.GreaterOrEqual(ReadControllerPlayableTime(body) - timeUnfrozen, 0.25,
            "control: graph evaluation must advance controller playable time without abnormal freeze");

        body.ApplyAbnormalMotionFreeze();
        body.SetAnimatorSpeed(1.25f);
        InvokeMatchAnimatorState(body);
        InvokeGraphEvaluateOnly(body, 0f);
        float xFrozen = motionRoot.localPosition.x;
        double timeFrozen = ReadControllerPlayableTime(body);

        InvokeGraphEvaluateOnly(body, 0.35f);

        Assert.AreEqual(0f, animator.speed, 0.0001f);
        Assert.AreEqual(0f, ReadControllerPlayableSpeed(body), 0.0001f);
        Assert.AreEqual(timeFrozen, ReadControllerPlayableTime(body), 0.0001,
            "petrified graph evaluation must not advance controller playable time");
        Assert.AreEqual(xFrozen, motionRoot.localPosition.x, 0.0001f,
            "petrified graph evaluation must not advance skeletal pose");

        body.ClearAbnormalMotionFreeze();
        body.SetAnimatorSpeed(1f);
        Assert.AreEqual(1f, animator.speed, 0.0001f);
        Assert.Greater(ReadControllerPlayableSpeed(body), 0f);
        double timeResumed = ReadControllerPlayableTime(body);
        InvokeGraphEvaluateOnly(body, 0.35f);
        Assert.GreaterOrEqual(ReadControllerPlayableTime(body) - timeResumed, 0.25,
            "unfrozen graph evaluation must advance controller playable time again");
    }

    [Test]
    public void Entity_target_effects_petrify_freezes_bound_motion_graph()
    {
        GameObject root = Track(new GameObject("EntityPetrify2731"));
        BuildMotionPawnOn(root, out BaseAnimationController motion, out Animator anim, out Transform motionRoot);
        Entity entity = root.AddComponent<Entity>();

        motion.Initialize();
        entity.ReplaceTargetEffects(new List<EffectHolder>
        {
            new EffectHolder(4515, 1, 60, "TURN_STONE", "FLESH_STONE"),
        });

        EntityAbnormalVisuals visuals = root.GetComponent<EntityAbnormalVisuals>();
        Assert.IsNotNull(visuals);
        Assert.IsTrue(visuals.IsAnimFrozen);
        Assert.IsTrue(motion.IsMotionGraphBound);

        float xBefore = motionRoot.localPosition.x;
        motion.SetAnimatorSpeed(1.5f);
        InvokeGraphEvaluateOnly(motion, 0.2f);
        Assert.AreEqual(0f, ReadControllerPlayableSpeed(motion), 0.0001f);
        Assert.AreEqual(xBefore, motionRoot.localPosition.x, 0.0001f);

        entity.ReplaceTargetEffects(new List<EffectHolder>());
        Assert.IsFalse(visuals.IsAnimFrozen);
    }

    [Test]
    public void ResetNpcRuntimeForSpawn_clears_target_effects_so_pool_reuse_does_not_re_petrify()
    {
        GameObject root = Track(new GameObject("PoolReuse2731"));
        MonsterEntity entity = root.AddComponent<MonsterEntity>();
        entity.ReplaceTargetEffects(new List<EffectHolder>
        {
            new EffectHolder(1170, 1, 10, "TURN_STONE", "FLESH_STONE"),
        });
        Assert.AreEqual(1, entity.TargetEffects.Count);

        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
        Assert.AreEqual(0, entity.TargetEffects.Count);
        Assert.AreEqual(0u, entity.AbnormalEffectMask);
    }

    void BuildMotionPawn(out BaseAnimationController body, out Animator animator, out Transform motionRoot)
    {
        GameObject go = Track(new GameObject("MotionPawn2731"));
        go.SetActive(false);
        Transform bone = new GameObject("Bone").transform;
        bone.SetParent(go.transform, false);
        bone.localPosition = Vector3.zero;
        animator = go.AddComponent<Animator>();
        Avatar avatar = AvatarBuilder.BuildGenericAvatar(go, "");
        Assert.IsTrue(avatar.isValid);
        animator.avatar = avatar;
        AssignTestController(animator);
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        body = go.AddComponent<BaseAnimationController>();
        go.SetActive(true);
        body.SetInt(AnimatorUtils.OBJECT_ID, ObjectId);
        motionRoot = go.transform.Find("Bone");
        Assert.IsNotNull(motionRoot, "Bone child required for clip sampling");
    }

    void BuildMotionPawnOn(GameObject go, out BaseAnimationController body, out Animator animator, out Transform motionRoot)
    {
        go.SetActive(false);
        if (go.transform.Find("Bone") == null)
        {
            Transform bone = new GameObject("Bone").transform;
            bone.SetParent(go.transform, false);
            bone.localPosition = Vector3.zero;
        }
        if (!go.TryGetComponent(out animator))
            animator = go.AddComponent<Animator>();
        Avatar avatar = AvatarBuilder.BuildGenericAvatar(go, "");
        animator.avatar = avatar;
        if (animator.runtimeAnimatorController == null)
            AssignTestController(animator);
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (!go.TryGetComponent(out body))
            body = go.AddComponent<BaseAnimationController>();
        go.SetActive(true);
        body.SetInt(AnimatorUtils.OBJECT_ID, ObjectId);
        motionRoot = go.transform.Find("Bone");
        Assert.IsNotNull(motionRoot, "Bone child required for clip sampling");
    }

    void AssignTestController(Animator animator)
    {
        _controllerPath = "Assets/Editor/EditModeTests/__tmp_petrify2731_" + Guid.NewGuid().ToString("N") + ".controller";
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(_controllerPath);
        controller.AddParameter(AnimatorUtils.OBJECT_ID, AnimatorControllerParameterType.Int);
        AnimationClip idle = new AnimationClip { name = "wait", frameRate = 30f };
        idle.SetCurve("Bone", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 1f, 1f));
        controller.AddMotion(idle);
        animator.runtimeAnimatorController = controller;
    }

    static void InvokeMatchAnimatorState(BaseAnimationController body)
    {
        object cast = GetCastPlayable(body);
        Assert.IsNotNull(cast);
        MethodInfo match = cast.GetType().GetMethod("MatchAnimatorState", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(match);
        match.Invoke(cast, null);
    }

    static void InvokeGraphEvaluateOnly(BaseAnimationController body, float deltaSeconds)
    {
        PlayableGraph graph = ReadPlayableGraph(body);
        Assert.IsTrue(graph.IsValid());
        graph.Evaluate(deltaSeconds);
    }

    static PlayableGraph ReadPlayableGraph(BaseAnimationController body)
    {
        object cast = GetCastPlayable(body);
        FieldInfo graphField = cast.GetType().GetField("_graph", BindingFlags.Instance | BindingFlags.NonPublic);
        return (PlayableGraph)graphField.GetValue(cast);
    }

    static object GetCastPlayable(BaseAnimationController body)
    {
        FieldInfo field = typeof(BaseAnimationController).GetField("_castPlayable",
            BindingFlags.Instance | BindingFlags.NonPublic);
        return field.GetValue(body);
    }

    static float ReadControllerPlayableSpeed(BaseAnimationController body)
    {
        AnimatorControllerPlayable playable = ReadControllerPlayable(body);
        return (float)playable.GetSpeed();
    }

    static double ReadControllerPlayableTime(BaseAnimationController body)
    {
        AnimatorControllerPlayable playable = ReadControllerPlayable(body);
        return playable.GetTime();
    }

    static AnimatorControllerPlayable ReadControllerPlayable(BaseAnimationController body)
    {
        object cast = GetCastPlayable(body);
        FieldInfo controllerField = cast.GetType().GetField("_controllerPlayable",
            BindingFlags.Instance | BindingFlags.NonPublic);
        return (AnimatorControllerPlayable)controllerField.GetValue(cast);
    }
}