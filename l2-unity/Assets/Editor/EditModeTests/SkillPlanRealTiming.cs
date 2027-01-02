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

    GameObject _pawn;
    GameObject _casterGo;
    readonly AnimTweenTable _savedAnimTweens;
    bool _constructed;
    bool _disposed;

    public AnimationManager Manager { get; }
    public PlayerEntity Caster { get; }
    public int ObjectId { get; }
    public string Race { get; }
    public string WeaponToken { get; }

    public SkillPlanRealTiming(int objectId, string race, IAnimationClock clock = null)
        : this(objectId, race, DualWeaponToken, clock)
    {
    }

    /// <summary>The locomotion weapon token the existing plan tests register their pawn with.</summary>
    public const string DualWeaponToken = "dual";

    /// <summary>
    /// The same body with the pawn's weapon anim token <paramref name="weaponToken"/> (hand, 1HS, 2HS, pole, dual, bow),
    /// which AnimationManager reads for the SpAtk clip and the combat body profile (#2289 matrix over weapons).
    /// </summary>
    public SkillPlanRealTiming(int objectId, string race, string weaponToken, IAnimationClock clock = null)
    {
        if (string.IsNullOrEmpty(weaponToken))
            throw new ArgumentException("SkillPlanRealTiming: no weapon token for body " + race, nameof(weaponToken));
        ObjectId = objectId;
        Race = race;
        WeaponToken = weaponToken;
        _savedAnimTweens = TablePacketServices.AnimTweens;
        try
        {
            AnimTweenTable loaded = AnimTweenTable.Instance;
            loaded.Initialize();
            if (loaded.Count <= 0)
            {
                throw new InvalidOperationException(
                    "SkillPlanRealTiming: AnimTween.txt did not load (StreamingAssets/Data/Meta/AnimTween.txt)");
            }

            TablePacketServices.Bind(animTweens: loaded);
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
            EditModeMotionPipelineHarness.EnsureBarePawnRig(controller);
            _pawn.SetActive(true);
            controller.SetInt(AnimatorUtils.OBJECT_ID, objectId);

            Manager = clock != null ? new AnimationManager(clock) : new AnimationManager();
            Manager.RegisterController(objectId, controller, new RealTimingActor(objectId, weaponToken));

            _casterGo = new GameObject("RealTimingCaster");
            Caster = _casterGo.AddComponent<PlayerEntity>();
            Caster.Identity = new EntityIdentity { Id = objectId };
            _constructed = true;
        }
        catch
        {
            RestoreAnimTweenBinding();
            throw;
        }
    }

    public MagicSkillUseDto Use(int skillId, int hitTimeMs, int castTimeMs, int targetId, int level)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, targetId, skillId, level, hitTimeMs, castTimeMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    /// <summary>The plan production builds: phases from the request, timing from SkillPlanTimingResolver.Build.</summary>
    public SkillExecutionPlan Build(
        MagicSkillUseDto use, SkillPlanKind kind, string[] cycle, Func<SkillBodyProfile> body)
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
        Func<SkillBodyProfile> body) =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            use.SkillId, use.SkillLvl, kind, cycle,
            phases => SkillPlanTimingResolver.Build(use, caster, animations, phases),
            body));

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        try
        {
            if (_constructed)
            {
                if (_pawn != null)
                    UnityEngine.Object.DestroyImmediate(_pawn);
                if (_casterGo != null)
                    UnityEngine.Object.DestroyImmediate(_casterGo);
            }
        }
        finally
        {
            RestoreAnimTweenBinding();
        }
    }

    void RestoreAnimTweenBinding() => TablePacketServices.Bind(animTweens: _savedAnimTweens);

    sealed class RealTimingActor : ILocomotionActor
    {
        readonly int _objectId;
        readonly string _weaponToken;
        public RealTimingActor(int objectId, string weaponToken) { _objectId = objectId; _weaponToken = weaponToken; }
        public int LocomotionObjectId => _objectId;
        public PlayerLocomotionPlayback.Subject LocomotionSubject => default;
        public IAnimationController LocomotionController => null;
        public string LocomotionWeaponToken => _weaponToken;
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
