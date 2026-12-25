using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Social gestures swap the race override clip behind Player_Basic <c>social01</c>. The pawn is rendered by the
/// motion graph (<see cref="CastClipPlayable"/>), whose AnimatorControllerPlayable kept the controller it was bound
/// with, so every gesture was drawn with the default social01 clip (Social_victory) while the AnimNotify sounds
/// (read from the Animator) were correct. These tests use a real <see cref="BaseAnimationController"/> with a bound
/// motion graph and check the clip the graph actually plays.
/// </summary>
public sealed class SocialGraphOverrideEditModeTests
{
    const int HeroObjectId = 461001;
    const int RemoteObjectId = 461002;
    const int GreetingWireId = 2;   // Social_nod
    const int VictoryWireId = 3;    // Social_victory
    const int ApplaudWireId = 11;   // Social_clap

    static readonly BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

    sealed class RecordingMoves : IMoveAllCharacters
    {
        public readonly HashSet<int> MovingIds = new HashSet<int>();
        public void AddMoveData(int id, MovementData data) => MovingIds.Add(id);
        public void CancelMove(int objId) => MovingIds.Remove(objId);
        public MovementData GetMove(int objId) => null;
        public bool IsMoving(int objId) => MovingIds.Contains(objId);
        public void Forget(int objId) => MovingIds.Remove(objId);
        public void ReplayUserGait(int objId) { }
    }

    AnimationManager _animations;
    IAnimationManager _previousAnimations;
    IAnimationManager _previousPacketAnimations;
    IMoveAllCharacters _previousMoves;
    IMoveRoster _previousBoundMoves;
    readonly RecordingMoves _moves = new RecordingMoves();
    readonly List<GameObject> _roots = new List<GameObject>();
    readonly List<EntityHandle> _handles = new List<EntityHandle>();

    [SetUp]
    public void SetUp()
    {
        _animations = new AnimationManager();
        _previousAnimations = ControllerPacketServices.Animations;
        _previousPacketAnimations = AnimationPacketServices.Animations;
        _previousMoves = ControllerPacketServices.Moves;
        _previousBoundMoves = MoveAllCharactersPacketServices.BoundMoves;
        ControllerPacketServices.Bind(animations: _animations, moves: _moves);
        AnimationPacketServices.Bind(animations: _animations);
        MoveAllCharactersPacketServices.Bind(_moves);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _handles.Count; i++)
            _animations.UnregisterController(_handles[i]);
        _handles.Clear();
        ControllerPacketServices.Bind(animations: _previousAnimations, moves: _previousMoves);
        AnimationPacketServices.Bind(animations: _previousPacketAnimations);
        MoveAllCharactersPacketServices.Bind(_previousBoundMoves as IMoveAllCharacters);
        _moves.MovingIds.Clear();
        AbnormalAnimFreezeGate.ClearAll();
        for (int i = 0; i < _roots.Count; i++)
        {
            if (_roots[i] == null)
                continue;
            foreach (Animator a in _roots[i].GetComponentsInChildren<Animator>(true))
                SocialActionLocomotionArbitration.Forget(0);
            Object.DestroyImmediate(_roots[i]);
        }
        _roots.Clear();
        SocialActionLocomotionArbitration.Forget(HeroObjectId);
        SocialActionLocomotionArbitration.Forget(RemoteObjectId);
    }

    static AnimatorOverrideController LoadRaceOverride(string race) =>
        AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            "Assets/Resources/Data/Animations/Animator/Player/" + race + ".overrideController");

    static void EnsureGraph(BaseAnimationController body)
    {
        if (body.IsMotionGraphBound)
            return;
        MethodInfo ensure = typeof(BaseAnimationController).GetMethod("EnsureCastPlayable", InstanceNonPublic);
        Assert.IsNotNull(ensure, "BaseAnimationController.EnsureCastPlayable");
        ensure.Invoke(body, null);
    }

    /// <summary>Hero layout: PlayerEntity on the root, BaseAnimationController + Animator on a child.</summary>
    (PlayerEntity Pawn, BaseAnimationController Body) BuildHero(int objectId)
    {
        AnimatorOverrideController oc = LoadRaceOverride("FElf");
        Assert.IsNotNull(oc, "missing FElf player override controller");

        var root = new GameObject("Player_FElf_" + objectId);
        _roots.Add(root);
        var entity = root.AddComponent<PlayerEntity>();
        entity.Identity = new EntityIdentity { Id = objectId };
        entity.RaceId = CharacterRaceAnimation.FElf;

        var animGo = new GameObject("FElf_anim_player");
        animGo.transform.SetParent(root.transform, false);
        Transform bone = new GameObject("Bone").transform;
        bone.SetParent(animGo.transform, false);

        Animator animator = animGo.AddComponent<Animator>();
        animator.runtimeAnimatorController = oc;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var body = animGo.AddComponent<BaseAnimationController>();
        body.Initialize();
        EnsureGraph(body);
        Assert.IsTrue(body.IsMotionGraphBound, "hero motion graph must be bound for this test");

        _handles.Add(_animations.RegisterController(objectId, body, entity));
        return (entity, body);
    }

    /// <summary>Remote layout: UserEntity + NetworkAnimationController + Animator on the root (runtime wrapper copy).</summary>
    (UserEntity Pawn, NetworkAnimationController Body) BuildRemote(int objectId)
    {
        AnimatorOverrideController oc = LoadRaceOverride("FElf");
        Assert.IsNotNull(oc, "missing FElf player override controller");

        var root = new GameObject("User_FElf_" + objectId);
        _roots.Add(root);
        var entity = root.AddComponent<UserEntity>();
        entity.Identity = new EntityIdentity { Id = objectId };
        entity.RaceId = CharacterRaceAnimation.FElf;

        Transform bone = new GameObject("Bone").transform;
        bone.SetParent(root.transform, false);

        Animator animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = oc;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var body = root.AddComponent<NetworkAnimationController>();
        body.Initialize();
        EnsureGraph(body);
        Assert.IsTrue(body.IsMotionGraphBound, "remote motion graph must be bound for this test");

        _handles.Add(_animations.RegisterController(objectId, body, entity));
        return (entity, body);
    }

    static AnimatorControllerPlayable GraphController(BaseAnimationController body)
    {
        CastClipPlayable graph = body.EditModeCastPlayable;
        Assert.IsNotNull(graph, "motion graph");
        return graph.EditModeControllerPlayable;
    }

    /// <summary>Clip the motion graph plays for the social01 state (incoming clip while blending into it).</summary>
    static string GraphSocialClipName(BaseAnimationController body)
    {
        AnimatorControllerPlayable p = GraphController(body);
        p.GetGraph().Evaluate(0f);
        AnimatorClipInfo[] infos = p.IsInTransition(0) ? p.GetNextAnimatorClipInfo(0) : p.GetCurrentAnimatorClipInfo(0);
        if (infos == null || infos.Length == 0 || infos[0].clip == null)
            infos = p.GetCurrentAnimatorClipInfo(0);
        return infos != null && infos.Length > 0 && infos[0].clip != null ? infos[0].clip.name : null;
    }

    static string GraphStateName(BaseAnimationController body, bool next)
    {
        AnimatorControllerPlayable p = GraphController(body);
        AnimatorStateInfo s = next && p.IsInTransition(0) ? p.GetNextAnimatorStateInfo(0) : p.GetCurrentAnimatorStateInfo(0);
        return s.shortNameHash.ToString();
    }

    static bool GraphInState(BaseAnimationController body, string state, bool next)
    {
        AnimatorControllerPlayable p = GraphController(body);
        AnimatorStateInfo s = next && p.IsInTransition(0) ? p.GetNextAnimatorStateInfo(0) : p.GetCurrentAnimatorStateInfo(0);
        return s.IsName(state);
    }

    static string ExpectedClip(int wireId)
    {
        Assert.IsTrue(InterludeSocialAnimationCatalog.TryGetClipStem(wireId, out string stem), "stem for " + wireId);
        Assert.IsTrue(InterludeSocialAnimationCatalog.TryLoadClip(CharacterRaceAnimation.FElf, stem, out AnimationClip clip),
            "FElf clip for stem " + stem);
        return clip.name;
    }

    static string AnimatorSocialSlotClip(Animator animator)
    {
        var oc = animator.runtimeAnimatorController as AnimatorOverrideController;
        Assert.IsNotNull(oc, "animator controller is an override");
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        oc.GetOverrides(pairs);
        foreach (var pair in pairs)
        {
            if (pair.Key != null && pair.Key.name.IndexOf(
                    InterludeSocialAnimationCatalog.PlaceholderClipNameFragment, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return pair.Value != null ? pair.Value.name : null;
        }
        return null;
    }

    [Test]
    public void Two_social_gestures_in_a_row_play_their_own_clip_on_the_motion_graph()
    {
        var (hero, body) = BuildHero(HeroObjectId);

        EntityActionVisual.PlaySocial(hero, GreetingWireId);
        string first = GraphSocialClipName(body);
        Assert.AreEqual(ExpectedClip(GreetingWireId), first,
            "greeting must be drawn by the graph with Social_nod, not the default social01 clip");
        StringAssert.Contains("Social_nod", first);

        EntityActionVisual.PlaySocial(hero, ApplaudWireId);
        string second = GraphSocialClipName(body);
        Assert.AreEqual(ExpectedClip(ApplaudWireId), second,
            "applaud must be drawn by the graph with Social_clap");

        EntityActionVisual.PlaySocial(hero, VictoryWireId);
        Assert.AreEqual(ExpectedClip(VictoryWireId), GraphSocialClipName(body));

        string runtimeName = body.GetAnimator().runtimeAnimatorController.name;
        Assert.AreEqual(1, CountOccurrences(runtimeName, AnimatorOverrideControllerRuntime.SocialRuntimeSuffix),
            "runtime social override name must not accumulate suffixes: " + runtimeName);
        Assert.AreSame(body.GetAnimator().runtimeAnimatorController, body.EditModeOverrideController,
            "the controller owns the current runtime social override (released in OnDestroy)");
    }

    static int CountOccurrences(string text, string token)
    {
        int count = 0, at = 0;
        while (!string.IsNullOrEmpty(text) && (at = text.IndexOf(token, at, System.StringComparison.Ordinal)) >= 0)
        {
            count++;
            at += token.Length;
        }
        return count;
    }

    [Test]
    public void First_remote_gesture_releases_the_previous_runtime_wrapper_and_graph_plays_the_gesture()
    {
        var (remote, body) = BuildRemote(RemoteObjectId);
        Animator animator = body.GetAnimator();
        var wrapper = animator.runtimeAnimatorController as AnimatorOverrideController;
        Assert.IsNotNull(wrapper, "remote Initialize wraps the race override in a runtime copy");
        Assert.AreNotSame(LoadRaceOverride("FElf"), wrapper, "remote uses its own runtime wrapper");

        EntityActionVisual.PlaySocial(remote, GreetingWireId);

        // The previous runtime wrapper is retired, not destroyed inside the swap (DestroyImmediate there left the
        // Animator without its controller in EditMode); it is released on the next swap, Initialize or OnDestroy.
        Assert.IsTrue(wrapper != null, "the previous runtime wrapper stays alive until the next release point");
        Assert.AreNotSame(wrapper, animator.runtimeAnimatorController, "first gesture swaps in the social override");
        Assert.AreSame(animator.runtimeAnimatorController, body.EditModeOverrideController,
            "controller owns the new social override");
        Assert.AreEqual(ExpectedClip(GreetingWireId), GraphSocialClipName(body));

        EntityActionVisual.PlaySocial(remote, ApplaudWireId);
        // Destroying the Initialize wrapper, even one swap later, clears HasState(social01) on the current override.
        Assert.IsTrue(wrapper != null, "the Initialize runtime wrapper stays alive while the pawn uses a later override");
        Assert.IsTrue(animator.HasState(0, Animator.StringToHash("social01")), "social01 stays available after the second gesture");
        Assert.AreEqual(ExpectedClip(ApplaudWireId), GraphSocialClipName(body));
    }

    [Test]
    public void Gesture_from_wait_1HS_blends_on_the_graph_from_wait_1HS_not_wait_hand()
    {
        var (hero, body) = BuildHero(HeroObjectId);
        Animator animator = body.GetAnimator();
        Assert.IsTrue(animator.HasState(0, Animator.StringToHash("wait_1HS")), "Player_Basic has wait_1HS");

        body.CrossFadeInFixedTime("wait_1HS", 0f);
        animator.Update(0f);
        GraphController(body).GetGraph().Evaluate(0f);
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("wait_1HS"), "animator starts in wait_1HS");

        EntityActionVisual.PlaySocial(hero, GreetingWireId);
        // A CrossFade becomes visible as a transition only after the next evaluation.
        animator.Update(0.02f);
        body.EvaluateMotionGraph(0.02f);

        Assert.IsTrue(GraphInState(body, "social01", true), "graph must blend into social01, state=" + GraphStateName(body, true));
        Assert.IsFalse(GraphInState(body, "wait_hand", false),
            "graph base layer must not fall back to the default wait_hand");
        Assert.IsTrue(GraphInState(body, "wait_1HS", false),
            "graph blend into social01 starts from wait_1HS, current=" + GraphStateName(body, false));
        Assert.AreEqual(ExpectedClip(GreetingWireId), GraphSocialClipName(body));
    }

    [Test]
    public void Gesture_while_translating_does_not_swap_until_the_deferred_gesture_plays()
    {
        var (hero, body) = BuildHero(HeroObjectId);
        Animator animator = body.GetAnimator();
        RuntimeAnimatorController before = animator.runtimeAnimatorController;
        string slotBefore = AnimatorSocialSlotClip(animator);
        AnimatorControllerPlayable graphBefore = GraphController(body);

        _moves.MovingIds.Add(HeroObjectId);
        EntityActionVisual.PlaySocial(hero, ApplaudWireId);

        Assert.AreSame(before, animator.runtimeAnimatorController, "no override swap while translating");
        Assert.AreEqual(slotBefore, AnimatorSocialSlotClip(animator), "social slot unchanged while translating");
        Assert.AreEqual(graphBefore.GetHandle(), GraphController(body).GetHandle(), "graph controller playable not rebuilt while translating");

        _moves.MovingIds.Remove(HeroObjectId);
        EntityActionVisual.FlushDeferredSocialAction(hero);

        Assert.AreNotSame(before, animator.runtimeAnimatorController, "deferred gesture swaps when it plays");
        Assert.AreEqual(ExpectedClip(ApplaudWireId), GraphSocialClipName(body));
    }

    [Test]
    public void Swap_during_overlay_blend_out_and_petrify_keeps_mixer_weights_and_zero_speed()
    {
        var (hero, body) = BuildHero(HeroObjectId);
        Animator animator = body.GetAnimator();
        CastClipPlayable graph = body.EditModeCastPlayable;

        AnimationClip overlay = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            "Assets/Resources/Data/Animations/Elf/FElf/Clips/FElf_m000_b.ao_Social_dance_FElf.anim");
        Assert.IsNotNull(overlay, "overlay clip");
        Assert.IsTrue(body.TryPlayOneShot(overlay), "overlay one-shot starts");
        body.BlendOutCastClip(0.2f, CastClipExitReason.Completed);
        // Advance the blend-out partially through the production frame step (Evaluate would run the blend to its end).
        graph.Tick(0.05f);
        Assert.IsTrue(body.IsBlendingOut, "overlay is blending out");

        float w0 = graph.EditModeMixerWeight0;
        float w1 = graph.EditModeMixerWeight1;
        Assert.Greater(w1, 0f, "overlay still contributes during blend-out");

        EntityActionVisual.PlaySocial(hero, GreetingWireId);

        graph = body.EditModeCastPlayable;
        Assert.AreEqual(w0, graph.EditModeMixerWeight0, 0.0001f, "mixer weight 0 preserved across controller sync");
        Assert.AreEqual(w1, graph.EditModeMixerWeight1, 0.0001f, "mixer weight 1 preserved across controller sync");

        // Petrify: controller playable speed is 0 and must stay 0 after a swap.
        AbnormalAnimFreezeGate.SetFrozen(animator, true);
        graph.SyncAbnormalMotionFreeze();
        Assert.AreEqual(0.0, GraphController(body).GetSpeed(), 0.0001, "petrified graph speed is 0");

        RuntimeAnimatorController beforePetrifiedSwap = animator.runtimeAnimatorController;
        EntityActionVisual.PlaySocial(hero, ApplaudWireId);
        Assert.AreNotSame(beforePetrifiedSwap, animator.runtimeAnimatorController, "swap happened");
        Assert.AreEqual(0.0, GraphController(body).GetSpeed(), 0.0001, "petrified graph speed stays 0 after sync");
        Assert.AreEqual(w0, graph.EditModeMixerWeight0, 0.0001f, "mixer weight 0 preserved while petrified");
        Assert.AreEqual(w1, graph.EditModeMixerWeight1, 0.0001f, "mixer weight 1 preserved while petrified");
    }
}
