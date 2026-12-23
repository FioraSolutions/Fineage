using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;

/// <summary>
/// #2731: Petrification must freeze both <see cref="Animator"/> speed and the cast <see cref="UnityEngine.Playables.PlayableGraph"/>.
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
    public void Motion_graph_freeze_resists_controller_speed_match_and_evaluate()
    {
        BaseAnimationController body;
        Animator animator;
        Track(BuildMotionPawn(out body, out animator));

        body.Initialize();
        Assert.IsTrue(body.IsMotionGraphBound, "precondition: cast graph bound");

        float normBefore = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        body.ApplyAbnormalMotionFreeze();

        body.SetAnimatorSpeed(1.25f);
        body.EvaluateMotionGraph(0.35f);

        InvokeMatchAnimatorState(body);
        body.EvaluateMotionGraph(0.35f);

        Assert.AreEqual(0f, animator.speed, 0.0001f);
        Assert.AreEqual(normBefore, animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 0.0001f,
            "controller playable must not advance base-layer time while petrified");

        float controllerSpeed = ReadControllerPlayableSpeed(body);
        Assert.AreEqual(0f, controllerSpeed, 0.0001f);

        body.ClearAbnormalMotionFreeze();
        body.SetAnimatorSpeed(1f);
        Assert.AreEqual(1f, animator.speed, 0.0001f);
    }

    [Test]
    public void Entity_target_effects_petrify_freezes_bound_motion_graph()
    {
        GameObject root = Track(new GameObject("EntityPetrify2731"));
        BuildMotionPawnOn(root, out BaseAnimationController motion, out Animator anim);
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

        float normBefore = anim.GetCurrentAnimatorStateInfo(0).normalizedTime;
        motion.SetAnimatorSpeed(1.5f);
        motion.EvaluateMotionGraph(0.2f);
        Assert.AreEqual(0f, ReadControllerPlayableSpeed(motion), 0.0001f);
        Assert.AreEqual(normBefore, anim.GetCurrentAnimatorStateInfo(0).normalizedTime, 0.0001f);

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

    void BuildMotionPawn(out BaseAnimationController body, out Animator animator)
    {
        GameObject go = Track(new GameObject("MotionPawn2731"));
        go.SetActive(false);
        new GameObject("Bone").transform.SetParent(go.transform, false);
        animator = go.AddComponent<Animator>();
        Avatar avatar = AvatarBuilder.BuildGenericAvatar(go, "");
        Assert.IsTrue(avatar.isValid);
        animator.avatar = avatar;
        _controllerPath = "Assets/Editor/EditModeTests/__tmp_petrify2731_" + Guid.NewGuid().ToString("N") + ".controller";
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(_controllerPath);
        controller.AddParameter(AnimatorUtils.OBJECT_ID, AnimatorControllerParameterType.Int);
        AnimationClip idle = new AnimationClip { name = "wait", frameRate = 30f };
        idle.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 1f, 1f));
        controller.AddMotion(idle);
        animator.runtimeAnimatorController = controller;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        body = go.AddComponent<BaseAnimationController>();
        go.SetActive(true);
        body.SetInt(AnimatorUtils.OBJECT_ID, ObjectId);
    }

    void BuildMotionPawnOn(GameObject go, out BaseAnimationController body, out Animator animator)
    {
        go.SetActive(false);
        new GameObject("Bone").transform.SetParent(go.transform, false);
        animator = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
        Avatar avatar = AvatarBuilder.BuildGenericAvatar(go, "");
        animator.avatar = avatar;
        if (animator.runtimeAnimatorController == null)
        {
            _controllerPath = "Assets/Editor/EditModeTests/__tmp_petrify2731_" + Guid.NewGuid().ToString("N") + ".controller";
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(_controllerPath);
            controller.AddParameter(AnimatorUtils.OBJECT_ID, AnimatorControllerParameterType.Int);
            AnimationClip idle = new AnimationClip { name = "wait", frameRate = 30f };
            idle.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 1f, 1f));
            controller.AddMotion(idle);
            animator.runtimeAnimatorController = controller;
        }

        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        body = go.GetComponent<BaseAnimationController>() ?? go.AddComponent<BaseAnimationController>();
        go.SetActive(true);
        body.SetInt(AnimatorUtils.OBJECT_ID, ObjectId);
    }

    static void InvokeMatchAnimatorState(BaseAnimationController body)
    {
        FieldInfo field = typeof(BaseAnimationController).GetField("_castPlayable",
            BindingFlags.Instance | BindingFlags.NonPublic);
        object cast = field?.GetValue(body);
        Assert.IsNotNull(cast);
        MethodInfo match = cast.GetType().GetMethod("MatchAnimatorState", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(match);
        match.Invoke(cast, null);
    }

    static float ReadControllerPlayableSpeed(BaseAnimationController body)
    {
        FieldInfo field = typeof(BaseAnimationController).GetField("_castPlayable",
            BindingFlags.Instance | BindingFlags.NonPublic);
        object cast = field.GetValue(body);
        FieldInfo controllerField = cast.GetType().GetField("_controllerPlayable",
            BindingFlags.Instance | BindingFlags.NonPublic);
        AnimatorControllerPlayable playable = (AnimatorControllerPlayable)controllerField.GetValue(cast);
        return (float)playable.GetSpeed();
    }
}