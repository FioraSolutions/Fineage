using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// The one ChangeWaitType apply (EntityActionMachine.ChangeWaitType) for hero and remotes: a remote's WT_STANDING
/// must not go Idle (wait) before the stand clip ends; only the current transition's clip-end may settle it.
/// </summary>
public sealed class UnifiedPostureEditModeTests
{
    GameObject _floor;
    GameObject _go;
    UserEntity _remote;
    EntityActionMachine _machine;
    VContainer.IObjectResolver _savedGameContainer;
    object[] _savedStatics;

    const System.Reflection.BindingFlags StaticPrivate =
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;

    // Static service slots earlier suites leave bound to destroyed scene objects. Swapped for the test, restored after.
    static readonly System.Reflection.FieldInfo[] IsolatedStatics =
    {
        typeof(ControllerPacketServices).GetField("_moves", StaticPrivate),
        typeof(ControllerPacketServices).GetField("_animations", StaticPrivate),
        typeof(GamePacketServices).GetField("_animations", StaticPrivate),
    };

    /// <summary>Records cancels; replaces whatever roster an earlier suite left bound (often a destroyed scene one).</summary>
    sealed class RecordingMoves : IMoveAllCharacters
    {
        public int Cancels;
        public void AddMoveData(int id, MovementData data) { }
        public void CancelMove(int objId) => Cancels++;
        public MovementData GetMove(int objId) => null;
        public bool IsMoving(int objId) => false;
        public void Forget(int objId) { }
        public void ReplayUserGait(int objId) { }
    }

    [SetUp]
    public void SetUp()
    {
        LogAssert.ignoreFailingMessages = true;
        // Prior suites may leave AnimationManager.Instance bound; posture apply does not register animators.
        AnimationManager.Unbind();
        // Other suites leave a disposed game scope and a dead move roster bound; this test
        // exercises only the posture apply, so run it with no game scope.
        _savedGameContainer = App.GameContainer;
        App.GameContainer = null;
        _savedStatics = new object[IsolatedStatics.Length];
        for (int i = 0; i < IsolatedStatics.Length; i++)
        {
            Assert.IsNotNull(IsolatedStatics[i], "isolated static slot #" + i);
            _savedStatics[i] = IsolatedStatics[i].GetValue(null);
            IsolatedStatics[i].SetValue(null, null);
        }
        IsolatedStatics[0].SetValue(null, new RecordingMoves());
        PostureTracker.ClearAll();
        _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _floor.name = "posture_floor";
        _floor.transform.position = new Vector3(0f, -0.5f, 0f);
        _floor.transform.localScale = new Vector3(20f, 1f, 20f);
        Physics.SyncTransforms();

        _go = new GameObject("posture-remote");
        _go.AddComponent<CharacterController>();
        _remote = _go.AddComponent<UserEntity>();
        _remote.Identity = new EntityIdentity { Id = 777001, Name = "Remote" };
        _remote.RaceId = CharacterRaceAnimation.FElf;
        Assert.IsTrue(EntitySpawnShared.PlaceUserPawnAtServer(
            _go,
            _remote.Identity,
            _remote.RaceId,
            new Vector3(0f, 0.5f, 0f),
            Quaternion.identity));
        _machine = new EntityActionMachine(null, null, null, null, null);
    }

    [TearDown]
    public void TearDown()
    {
        if (_floor != null)
            Object.DestroyImmediate(_floor);
        if (_go != null)
            Object.DestroyImmediate(_go);
        PostureTracker.ClearAll();
        PawnFeetProfile.ResetForTests();
        App.GameContainer = _savedGameContainer;
        if (_savedStatics != null)
            for (int i = 0; i < IsolatedStatics.Length; i++)
                if (IsolatedStatics[i] != null)
                    IsolatedStatics[i].SetValue(null, _savedStatics[i]);
        LogAssert.ignoreFailingMessages = false;
    }

    ChangeWaitTypeDto Wait(WaitType type)
    {
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(_go.transform.position);
        return ChangeWaitTypeDto.FromNet(_remote.Identity.Id, (int)type,
            Mathf.RoundToInt(l2.x), Mathf.RoundToInt(l2.y), Mathf.RoundToInt(l2.z));
    }

    [Test]
    public void Remote_standing_does_not_enter_Idle_before_the_stand_clip_ends()
    {
        _machine.ChangeWaitType(_remote, Wait(WaitType.WT_SITTING));
        Assert.AreEqual(EntityActionKind.Stop, _remote.ActionSlot.Action);

        _machine.ChangeWaitType(_remote, Wait(WaitType.WT_STANDING));
        Assert.AreNotEqual(EntityActionKind.Idle, _remote.ActionSlot.Action, "stand must not jump to Idle/wait");
        Assert.AreEqual(PostureTransition.StandingUp, PostureTracker.TransitionOf(_remote.Identity.Id));
        Assert.IsTrue(EntityActionVisual.IsSitPoseHeld(_remote), "wait CrossFade stays blocked while standing up");

        _machine.CompletePostureTransition(_remote, PostureTracker.GenerationOf(_remote.Identity.Id));
        Assert.AreEqual(EntityActionKind.Idle, _remote.ActionSlot.Action);
        Assert.IsFalse(EntityActionVisual.IsSitPoseHeld(_remote));
    }

    [Test]
    public void Stale_stand_clip_end_is_ignored_after_a_newer_sit()
    {
        _machine.ChangeWaitType(_remote, Wait(WaitType.WT_SITTING));
        _machine.ChangeWaitType(_remote, Wait(WaitType.WT_STANDING));
        int staleStand = PostureTracker.GenerationOf(_remote.Identity.Id);
        _machine.ChangeWaitType(_remote, Wait(WaitType.WT_SITTING));

        _machine.CompletePostureTransition(_remote, staleStand);

        Assert.AreEqual(EntityActionKind.Stop, _remote.ActionSlot.Action);
        Assert.AreEqual(PostureLogical.Sitting, PostureTracker.LogicalOf(_remote.Identity.Id));
        Assert.IsTrue(EntityActionVisual.IsSitPoseHeld(_remote));
    }
}
