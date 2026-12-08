using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// The one ChangeWaitType apply (EntityActionMachine.ChangeWaitType) for hero and remotes: a remote's WT_STANDING
/// must not go Idle (wait) before the stand clip ends; only the current transition's clip-end may settle it.
/// </summary>
public sealed class UnifiedPostureEditModeTests
{
    GameObject _go;
    UserEntity _remote;
    EntityActionMachine _machine;
    VContainer.IObjectResolver _savedGameContainer;

    [SetUp]
    public void SetUp()
    {
        LogAssert.ignoreFailingMessages = true;
        // Other suites leave a disposed game scope behind (its MoveAllCharacters never ran Awake); this test
        // exercises only the posture apply, so run it with no game scope.
        _savedGameContainer = App.GameContainer;
        App.GameContainer = null;
        PostureTracker.ClearAll();
        _go = new GameObject("posture-remote");
        _remote = _go.AddComponent<UserEntity>();
        _remote.Identity = new EntityIdentity { Id = 777001 };
        _machine = new EntityActionMachine(null, null, null, null, null);
    }

    [TearDown]
    public void TearDown()
    {
        if (_go != null)
            Object.DestroyImmediate(_go);
        PostureTracker.ClearAll();
        App.GameContainer = _savedGameContainer;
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
