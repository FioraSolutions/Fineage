using NUnit.Framework;
using UnityEngine;

public sealed class LocomotionStateCatalogEditModeTests
{
    [Test]
    public void Creature_walk_and_run_hashes_are_locomotion_gaits()
    {
        Assert.IsTrue(LocomotionStateCatalog.IsCreatureLocomotionGait(LocomotionStateCatalog.CreatureWalkHash));
        Assert.IsTrue(LocomotionStateCatalog.IsCreatureLocomotionGait(LocomotionStateCatalog.CreatureRunHash));
        Assert.IsFalse(LocomotionStateCatalog.IsCreatureLocomotionGait(Animator.StringToHash("wait")));
    }

    [Test]
    public void Player_gait_hashes_match_weapon_suffix_without_runtime_name_scan()
    {
        int runHand = Animator.StringToHash("run_hand");
        int waitBow = Animator.StringToHash("wait_bow");
        Assert.IsTrue(LocomotionStateCatalog.IsPlayerLocomotionGait(runHand, "hand"));
        Assert.IsFalse(LocomotionStateCatalog.IsPlayerLocomotionGait(waitBow, "bow"));
    }
}