using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #2735: servitor Kat the Cat (npc 14111 / cat_the_cat_m00) must play run locomotion while following, not slide in a frozen pose.</summary>
public sealed class SummonKatTheCat2735EditModeTests
{
    const int KatServitorNpcId = 14111;
    const int SummonObjectId = 2_735_001;
    const string CatPrefab =
        "Assets/Resources/Data/Animations/LineageMonsters/cat_the_cat_m00/cat_the_cat_m00.prefab";
    const string CatOverride =
        "Assets/Resources/Data/Animations/Animator/Monster/cat_the_cat.overrideController";

    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    EditModeNpcMetaTablesBootstrap.SavedBindings _savedNpcMeta;
    AnimationManager _animations;
    IAnimationManager _previousAnimations;
    RecordingMoves _moves;
    object _savedControllerMoves;
    readonly List<GameObject> _roots = new List<GameObject>();
    readonly List<EntityHandle> _handles = new List<EntityHandle>();

    sealed class RecordingMoves : IMoveAllCharacters
    {
        public readonly HashSet<int> MovingIds = new HashSet<int>();
        public void AddMoveData(int id, MovementData data) => MovingIds.Add(id);
        public void CancelMove(int objId) => MovingIds.Remove(objId);
        public MovementData GetMove(int objId) => null;
        public bool IsMoving(int objId) => MovingIds.Contains(objId);
        public void Forget(int objId) { }
        public void ReplayUserGait(int objId) { }
    }

    [SetUp]
    public void SetUp()
    {
        _savedNpcMeta = EditModeNpcMetaTablesBootstrap.CaptureBindings();
        EditModeNpcMetaTablesBootstrap.BindFreshAndInitialize();
        AnimTweenTable.Instance.Initialize();
        InterludeSkeletalMeshAnimationTable.EnsureLoaded();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        AnimNotifyTable.Load();
        LocomotionGait.ClearMissingClipLogForTests();

        _animations = new AnimationManager();
        _previousAnimations = ControllerPacketServices.Animations;
        _moves = new RecordingMoves();
        _savedControllerMoves = typeof(ControllerPacketServices).GetField("_moves", BindingFlags.Static | BindingFlags.NonPublic)
            ?.GetValue(null);
        ControllerPacketServices.Bind(animations: _animations, moves: _moves);
        MoveAllCharactersPacketServices.Bind(_moves);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _handles.Count; i++)
            _animations.UnregisterController(_handles[i]);
        _handles.Clear();
        ControllerPacketServices.Bind(animations: _previousAnimations, moves: null);
        MoveAllCharactersPacketServices.Bind(null);
        typeof(ControllerPacketServices).GetField("_moves", BindingFlags.Static | BindingFlags.NonPublic)
            ?.SetValue(null, _savedControllerMoves);
        for (int i = 0; i < _roots.Count; i++)
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        _roots.Clear();
        EditModeNpcMetaTablesBootstrap.RestoreBindings(_savedNpcMeta);
    }

    [Test]
    public void cat_the_cat_m00_locomotion_clips_load_from_resources()
    {
        foreach (string slot in new[] { "wait", "walk", "run" })
        {
            AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
                "cat_the_cat_m00",
                "cat_the_cat_m00",
                "cat_the_cat_anim",
                slot,
                null);
            Assert.IsNotNull(clip, "cat_the_cat_m00 " + slot);
            StringAssert.StartsWith("cat_the_cat_m00.ao_", clip.name);
        }
    }

    [Test]
    public void RefreshLocomotion_seeds_authored_run_from_RunReal_when_BaseRun_missing()
    {
        Assert.IsTrue(TablePacketServices.NpcGrps.Npcgrps.TryGetValue(KatServitorNpcId, out Npcgrp grp), "npcgrp 14111");

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CatPrefab);
        GameObject root = Object.Instantiate(prefab);
        _roots.Add(root);
        MotionGraphAvatar.EnsureForBarePawn(root);
        root.SetActive(true);

        MonsterEntity summon = root.GetComponent<MonsterEntity>();
        NetworkAnimationController nac = root.GetComponentInChildren<NetworkAnimationController>(true);
        summon.Identity = new EntityIdentity { Id = SummonObjectId, NpcId = KatServitorNpcId, EntityType = EntityType.Monster };
        summon.NpcData = new NpcData(new NpcName(), grp);
        summon.Stats = new Stats();
        summon.Stats.RunRealSpeed = 120f;
        summon.Stats.WalkRealSpeed = 48f;
        summon.Stats.UnitySpeedRun = StatsConverterPacketServices.Converter.ConvertStat(Stat.SPEED, 120f);
        summon.Stats.UnitySpeedWalking = StatsConverterPacketServices.Converter.ConvertStat(Stat.SPEED, 48f);
        Assert.AreEqual(0, summon.Stats.BaseRunSpeed);
        Assert.AreEqual(0, summon.Stats.BaseWalkingSpeed);
        typeof(Entity).GetField("_networkAnimationReceive", Inst)?.SetValue(summon, nac);
        _handles.Add(_animations.RegisterController(SummonObjectId, nac, summon));

        EntitySpawnShared.InitializeNpcAnimation(nac);

        summon.RefreshLocomotionAnimRates();
        Assert.Greater(summon.Stats.BaseRunSpeed, 0, "authored template must be seeded from live run speed");
        Assert.Greater(nac.GetAnimator().GetFloat("run_speed"), 0.05f,
            "run_speed must be non-zero so Monster_Basic run state advances");
    }

    [Test]
    public void Summon_follow_start_run_crossfades_and_positive_run_speed_advances_time()
    {
        Assert.IsTrue(TablePacketServices.NpcGrps.Npcgrps.TryGetValue(KatServitorNpcId, out Npcgrp grp), "npcgrp 14111");

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CatPrefab);
        Assert.IsNotNull(prefab, CatPrefab);
        GameObject root = Object.Instantiate(prefab);
        _roots.Add(root);
        MotionGraphAvatar.EnsureForBarePawn(root);
        root.SetActive(true);

        MonsterEntity summon = root.GetComponent<MonsterEntity>();
        NetworkAnimationController nac = root.GetComponentInChildren<NetworkAnimationController>(true);
        Assert.IsNotNull(summon);
        Assert.IsNotNull(nac);

        summon.Identity = new EntityIdentity
        {
            Id = SummonObjectId,
            NpcId = KatServitorNpcId,
            EntityType = EntityType.Monster,
            Owned = true,
            SummonState = 1,
            IsRunning = true,
        };
        summon.NpcData = new NpcData(new NpcName { Name = "Kat the Cat" }, grp);
        summon.Status = new Status();
        summon.Stats = new Stats();
        PawnMoveSpeed.Apply(summon.Stats, liveRun: 120f, liveWalk: 48f, templateChanged: true);
        summon.Running = true;

        typeof(Entity).GetField("_networkAnimationReceive", Inst)?.SetValue(summon, nac);
        _handles.Add(_animations.RegisterController(SummonObjectId, nac, summon));

        EntitySpawnShared.InitializeNpcAnimation(nac);
        EntitySpawnShared.ApplyNpcMoveSpeeds(summon, useRealPAtk: true);

        Animator animator = nac.GetAnimator();
        Assert.IsNotNull(animator);
        float runSpeedParam = animator.GetFloat("run_speed");
        Assert.Greater(runSpeedParam, 0.05f,
            "run_speed must be set after spawn speeds; 0 freezes Monster_Basic run state");

        _moves.MovingIds.Add(SummonObjectId);
        EntityActionVisual.StartMove(summon, walking: false, force: true);
        animator.Update(0.02f);

        Assert.IsTrue(
            PlayerLocomotionCrossFade.IsAlreadyPlaying(animator, MonsterAnim.Run),
            "follow must enter run state");

        float t0 = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        for (int i = 0; i < 5; i++)
            animator.Update(0.1f);
        float t1 = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        Assert.Greater(t1, t0 + 0.01f, "run clip normalized time must advance (not a frozen pose)");
    }
}