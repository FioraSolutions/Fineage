using NUnit.Framework;

/// The original has no per-item "equip" animation event. Interlude <c>LineageWarrior.AnimateStanding()</c> asks the
/// pawn for <c>GetCurWaitAnimName()</c> and passes it through <c>LoopIfNeeded(name, 1.0, 0.2)</c>; when the Animator
/// already plays that clip the call is a no-op.
///
/// Fineage received equips as events, so a swap applied from one inventory batch ("take the sword off, put a sword
/// on") posed the pawn for the intermediate state and then for the final one. Unity drops the second same-frame
/// crossfade, the Animator stayed on <c>wait_hand</c>, and the sword hung from <c>Weapon_R_Bone</c> pointing up until
/// a walk produced a different state name. The pose is a function of the final equipment, so it is resolved once,
/// from that final equipment, against the clip actually playing.
public sealed class EquipPoseBatchEditModeTests
{
    const string BareHand = "hand";
    const string OneHandSword = "1HS";

    [Test]
    public void BareHandStand_IsWaitHand()
    {
        Assert.AreEqual("wait_hand", PlayerLocomotionPose.Resolve(BareHand, PlayerLocomotionPose.WaitFamily));
    }

    [Test]
    public void EquippedSwordStand_IsWait1HS_NotBareHand()
    {
        // The bug: after the batch the pawn kept the bare-hand clip while the sword was already parented.
        Assert.AreEqual("wait_1HS", PlayerLocomotionPose.Resolve(OneHandSword, PlayerLocomotionPose.WaitFamily));
    }

    [Test]
    public void SwapBatch_SettlesOnTheFinalEquipment_NotTheUnequipHalf()
    {
        // The batch applies unequip then equip; only the resulting equipment is visible.
        string afterUnequipHalf = PlayerLocomotionPose.Resolve(BareHand, PlayerLocomotionPose.WaitFamily);
        string afterBatch = PlayerLocomotionPose.Resolve(OneHandSword, PlayerLocomotionPose.WaitFamily);

        Assert.AreEqual("wait_hand", afterUnequipHalf, "the unequip half alone is the bare-hand pose");
        Assert.AreEqual("wait_1HS", afterBatch, "the batch ends with a sword equipped");
        Assert.AreNotEqual(afterUnequipHalf, afterBatch,
            "a swap must not settle on the intermediate bare-hand pose");
    }

    [Test]
    public void SwapBatch_TargetIsARealTransitionAwayFromTheLingeringClip()
    {
        // LoopIfNeeded does nothing when the wanted name already plays, so the final pose must differ from the stale
        // bare-hand clip, otherwise the stance is never corrected.
        string lingering = PlayerLocomotionPose.Resolve(BareHand, PlayerLocomotionPose.WaitFamily);
        string wanted = PlayerLocomotionPose.Resolve(OneHandSword, PlayerLocomotionPose.WaitFamily);

        Assert.AreEqual("wait_hand", lingering);
        Assert.AreNotEqual(lingering, wanted, "the final pose must be a real transition away from wait_hand");
    }

    [Test]
    public void EveryLocomotionFamily_CarriesTheEquipSuffix()
    {
        Assert.AreEqual("wait_1HS", PlayerLocomotionPose.Resolve(OneHandSword, PlayerLocomotionPose.WaitFamily));
        Assert.AreEqual("atkwait_1HS", PlayerLocomotionPose.Resolve(OneHandSword, PlayerLocomotionPose.AtkWaitFamily));
        Assert.AreEqual("walk_1HS", PlayerLocomotionPose.Resolve(OneHandSword, PlayerLocomotionPose.WalkFamily));
        Assert.AreEqual("run_1HS", PlayerLocomotionPose.Resolve(OneHandSword, PlayerLocomotionPose.RunFamily));
    }

    [Test]
    public void NonLocomotionFamily_ResolvesToNothing()
    {
        // Sit / social / swing / cast / death are not locomotion; the sync must not invent a pose for them.
        Assert.IsNull(PlayerLocomotionPose.Resolve(OneHandSword, "sit"));
        Assert.IsNull(PlayerLocomotionPose.Resolve(OneHandSword, "social01"));
        Assert.IsNull(PlayerLocomotionPose.Resolve(OneHandSword, "death"));
        Assert.IsNull(PlayerLocomotionPose.Resolve(OneHandSword, null));
    }

    [Test]
    public void FamilyOf_KeepsTheLiveSuffixOutOfTheRequest()
    {
        // PlayAnimation appends the equip suffix itself; the request only names the family, so the suffix can never
        // come from a cached/previous weapon.
        Assert.AreEqual("wait_", PlayerLocomotionPose.FamilyOf("wait_1HS").ToString());
        Assert.AreEqual("atkwait_", PlayerLocomotionPose.FamilyOf("atkwait_1HS").ToString());
        Assert.AreEqual("run_", PlayerLocomotionPose.FamilyOf("run_1HS").ToString());
        Assert.AreEqual("walk_", PlayerLocomotionPose.FamilyOf("walk_hand").ToString());
        Assert.IsNull(PlayerLocomotionPose.FamilyOf("sit"));
    }

    [Test]
    public void PlayingFamily_ReadsThePlayedClipName_NotACachedToken()
    {
        // Real extracted Interlude clip names: the stance is the token right after the ".ao_" marker.
        Assert.AreEqual("wait", PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_wait_Hand_MFighter"));
        Assert.AreEqual("wait", PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_wait_1HS_MFighter"));
        Assert.AreEqual("atkwait", PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_atkwait_1HS_MFighter"));
        Assert.AreEqual("run", PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_run_Dual_MFighter"));
        Assert.AreEqual("walk", PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_walk_Bow_MFighter"));
    }

    [Test]
    public void PlayingFamily_IgnoresNonLocomotionClips_SoPosesSurvive()
    {
        // While sitting / gesturing / swinging the sync must do nothing — the state, not an exception list.
        Assert.IsNull(PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_SitWait_MFighter"));
        Assert.IsNull(PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_ChairSit_MFighter"));
        Assert.IsNull(PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_Social01_MFighter"));
        Assert.IsNull(PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_jatk01_1HS_MFighter"));
        Assert.IsNull(PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_CastMid_MFighter"));
        Assert.IsNull(PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_Death_MFighter"));
        Assert.IsNull(PlayerLocomotionPose.PlayingFamily(null));
    }

    [Test]
    public void PlayingFamily_IsCaseInsensitive_LikeUnityClipNames()
    {
        Assert.AreEqual("wait", PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_Wait_Hand_MFighter"));
        Assert.AreEqual("run", PlayerLocomotionPose.PlayingFamily("MFighter_m000_b.ao_Run_Dual_MFighter"));
    }
}
