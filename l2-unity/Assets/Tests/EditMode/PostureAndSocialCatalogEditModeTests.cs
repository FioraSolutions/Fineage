using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Wire-keyed social catalog (L2J Mobius CT_0_Interlude RequestActionUse lines 529–598: panel 12→2 … 66→15; the
/// zone translates, the client keys by wire id) and the one posture store with its stale-callback guard.
/// </summary>
public sealed class PostureAndSocialCatalogEditModeTests
{
    [TearDown]
    public void TearDown() => PostureTracker.ClearAll();

    [Test]
    public void Social_catalog_is_keyed_by_wire_SocialAction_ids()
    {
        int[] wire = { 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 };
        string[] stems =
        {
            "Social_nod", "Social_victory", "Social_Atk", "Social_no", "Social_yes", "Social_bow", "Social_unaware",
            "Social_waiting_a", "Social_laugh", "Social_clap", "Social_dance", "Social_sad", "Social_SpWait01",
            "Social_SpWait02",
        };
        for (int i = 0; i < wire.Length; i++)
        {
            Assert.IsTrue(InterludeSocialAnimationCatalog.TryGetClipStem(wire[i], out string stem), "wire id=" + wire[i]);
            Assert.AreEqual(stems[i], stem, "wire id=" + wire[i]);
        }
    }

    [Test]
    public void Social_catalog_rejects_panel_ids_with_an_error_naming_the_id()
    {
        // 34 is the Dance panel id; on the wire Dance is 12. No fallback clip.
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("unknown wire SocialAction id=34"));
        Assert.IsFalse(InterludeSocialAnimationCatalog.TryGetClipStem(34, out string stem));
        Assert.IsNull(stem);
    }

    [Test]
    public void Stand_holds_the_seat_pose_until_its_own_clip_completes()
    {
        const int id = 9001;
        PostureTracker.ApplyServer(id, sitting: true);
        Assert.IsTrue(PostureTracker.HoldsSeatPose(id));

        int standGen = PostureTracker.ApplyServer(id, sitting: false);
        Assert.AreEqual(PostureLogical.Standing, PostureTracker.LogicalOf(id));
        Assert.AreEqual(PostureTransition.StandingUp, PostureTracker.TransitionOf(id));
        Assert.IsTrue(PostureTracker.HoldsSeatPose(id), "stand-up clip still playing keeps the pose");

        Assert.IsTrue(PostureTracker.TryCompleteTransition(id, standGen, out PostureTransition done));
        Assert.AreEqual(PostureTransition.StandingUp, done);
        Assert.IsFalse(PostureTracker.HoldsSeatPose(id));
    }

    [Test]
    public void Stale_stand_completion_is_ignored_after_a_newer_sit()
    {
        const int id = 9002;
        PostureTracker.ApplyServer(id, sitting: true);
        int staleStand = PostureTracker.ApplyServer(id, sitting: false);
        PostureTracker.ApplyServer(id, sitting: true);

        Assert.IsFalse(PostureTracker.TryCompleteTransition(id, staleStand, out _));
        Assert.AreEqual(PostureLogical.Sitting, PostureTracker.LogicalOf(id));
        Assert.AreEqual(PostureTransition.SittingDown, PostureTracker.TransitionOf(id));
        Assert.IsTrue(PostureTracker.HoldsSeatPose(id));
    }

    [Test]
    public void Movement_or_death_interrupt_makes_the_pending_stand_stale()
    {
        const int id = 9003;
        PostureTracker.ApplyServer(id, sitting: true);
        int standGen = PostureTracker.ApplyServer(id, sitting: false);
        PostureTracker.Interrupt(id);

        Assert.IsFalse(PostureTracker.HoldsSeatPose(id));
        Assert.IsFalse(PostureTracker.TryCompleteTransition(id, standGen, out _));
    }
}
