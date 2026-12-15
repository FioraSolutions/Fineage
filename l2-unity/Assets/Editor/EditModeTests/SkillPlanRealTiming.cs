using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// #2172 / #2173: one helper that builds a <see cref="SkillExecutionPlan"/> through the production timing,
/// <see cref="SkillPlanTimingResolver.Build"/>, over a real <see cref="AnimationManager"/> whose pawn carries the shipped
/// race body controller (<c>Resources/Data/Animations/Animator/Player/&lt;race&gt;.overrideController</c>). Plan tests that
/// exercise phase execution no longer hand the resolver a fabricated <see cref="SkillPlanTiming"/>, so a clip the body
/// does not have fails the test where the plan is built (Build throws naming skill, phase and body).
/// </summary>
public sealed class SkillPlanRealTiming : IDisposable
{
    public const string RaceControllers = "Assets/Resources/Data/Animations/Animator/Player/";

    readonly GameObject _pawn;
    readonly GameObject _casterGo;
    readonly IAnimationManager _previousAnimations;

    public AnimationManager Manager { get; }
    public PlayerEntity Caster { get; }
    public int ObjectId { get; }
    public string Race { get; }

    public SkillPlanRealTiming(int objectId, string race = "MFighter")
    {
        ObjectId = objectId;
        Race = race;
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        LineageWarriorAnimAlias.EnsureLoaded();

        string path = RaceControllers + race + ".overrideController";
        var body = UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
        if (body == null)
            throw new InvalidOperationException("SkillPlanRealTiming: no race body controller at " + path);

        _pawn = new GameObject("RealTimingPawn_" + race);
        _pawn.SetActive(false);
        Animator animator = _pawn.AddComponent<Animator>();
        Avatar avatar = AvatarBuilder.BuildGenericAvatar(_pawn, "");
        animator.avatar = avatar;
        animator.runtimeAnimatorController = body;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        BaseAnimationController controller = _pawn.AddComponent<BaseAnimationController>();
        _pawn.SetActive(true);
        controller.SetInt(AnimatorUtils.OBJECT_ID, objectId);

        Manager = new AnimationManager();
        Manager.RegisterController(objectId, controller, new RealTimingActor(objectId));

        _casterGo = new GameObject("RealTimingCaster");
        Caster = _casterGo.AddComponent<PlayerEntity>();
        Caster.Identity = new EntityIdentity { Id = objectId };

        _previousAnimations = AnimationPacketServices.Animations;
    }

    public MagicSkillUseDto Use(int skillId, int hitTimeMs, int castTimeMs, int targetId = 0, int level = 1)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, targetId, skillId, level, hitTimeMs, castTimeMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    /// <summary>The plan production builds: phases from the request, timing from SkillPlanTimingResolver.Build.</summary>
    public SkillExecutionPlan Build(
        MagicSkillUseDto use, SkillPlanKind kind, string[] cycle, Func<SkillBodyProfile> body = null)
    {
        var request = new SkillPlanRequest(
            use.SkillId, use.SkillLvl, kind, cycle,
            phases => SkillPlanTimingResolver.Build(use, Caster, Manager, phases),
            body);
        return SkillExecutionPlanResolver.Build(request);
    }

    /// <summary>Production timing over a manager/caster the test fixture already built (its pawn must carry a race body).</summary>
    public static SkillExecutionPlan BuildWith(
        IAnimationManager animations, Entity caster, MagicSkillUseDto use, SkillPlanKind kind, string[] cycle,
        Func<SkillBodyProfile> body = null) =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            use.SkillId, use.SkillLvl, kind, cycle,
            phases => SkillPlanTimingResolver.Build(use, caster, animations, phases),
            body));

    public void Dispose()
    {
        UnityEngine.Object.DestroyImmediate(_pawn);
        UnityEngine.Object.DestroyImmediate(_casterGo);
    }

    sealed class RealTimingActor : ILocomotionActor
    {
        readonly int _objectId;
        public RealTimingActor(int objectId) { _objectId = objectId; }
        public int LocomotionObjectId => _objectId;
        public PlayerLocomotionPlayback.Subject LocomotionSubject => default;
        public IAnimationController LocomotionController => null;
        public string LocomotionWeaponToken => "dual";
        public bool UsesNpcLocomotionClipNames => false;
        public bool TryResolveSpeeds(
            bool walk, Animator animator, string clipName,
            out float currentMetersPerSecond, out float authoredMetersPerSecond)
        {
            currentMetersPerSecond = 0f;
            authoredMetersPerSecond = 0f;
            return false;
        }
    }
}
