using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2222: PvP flag nameplate colours follow Mobius pvpFlag 0/1/2 (blink only on 2, server-driven).
/// </summary>
public sealed class PvpFlagNameplate2222EditModeTests
{
    static readonly Color DefaultWhite = Color.white;

    [Test]
    public void PvpFlag0_returnsDefaultColor()
    {
        Color c = NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagOff, 0d);
        Assert.AreEqual(DefaultWhite, c);
    }

    [Test]
    public void PvpFlag1_isSolidPurple_atAllTimes()
    {
        Color at0 = NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagSolid, 0d);
        Color at99 = NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagSolid, 99.25d);
        Assert.AreEqual(NameplateColors.PurpleFlag, at0);
        Assert.AreEqual(NameplateColors.PurpleFlag, at99);
    }

    [Test]
    public void PvpFlag2_blinksPurpleAndWhite_onlyOnServerFlag2()
    {
        Color phasePurple = NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagBlink, 0d);
        Color phaseWhite = NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagBlink, 0.5d);
        Assert.AreEqual(NameplateColors.PurpleFlag, phasePurple);
        Assert.AreEqual(DefaultWhite, phaseWhite);
    }

    [Test]
    public void PvpFlag1_isNotBlinking()
    {
        Color c = NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagSolid, 0.5d);
        Assert.AreEqual(NameplateColors.PurpleFlag, c);
        Assert.AreNotEqual(DefaultWhite, c);
    }

    [Test]
    public void Transitions_0_to_1_to_2_to_0()
    {
        Assert.AreEqual(DefaultWhite,
            NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagOff, 0d));
        Assert.AreEqual(NameplateColors.PurpleFlag,
            NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagSolid, 1d));
        Assert.AreEqual(NameplateColors.PurpleFlag,
            NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagBlink, 1.0d));
        Assert.AreEqual(DefaultWhite,
            NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagBlink, 1.5d));
        Assert.AreEqual(DefaultWhite,
            NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagOff, 2d));
    }

    [Test]
    public void Karma_overridesPvpFlag()
    {
        Color c = NameplateColors.Resolve(DefaultWhite, 500, NameplateColors.PvpFlagSolid, 0d);
        Assert.AreNotEqual(NameplateColors.PurpleFlag, c);
        Assert.Greater(c.r, 0.5f);
    }

    [Test]
    public void StatusUpdateSocialAttributes_appliesPvpFlagAndKarma()
    {
        var status = new PlayerStatus();
        var stats = new PlayerStats();
        Assert.IsTrue(StatusUpdateSocialAttributes.TryApply(
            status, stats, (int)StatusUpdate.AttributeType.PVP_FLAG, NameplateColors.PvpFlagBlink));
        Assert.IsTrue(StatusUpdateSocialAttributes.TryApply(
            status, stats, (int)StatusUpdate.AttributeType.KARMA, 42));
        Assert.AreEqual(NameplateColors.PvpFlagBlink, status.PvpFlag);
        Assert.AreEqual(42, stats.Karma);
    }

    [Test]
    public void PlayerSocialStatusApply_updatesEntity()
    {
        var go = new GameObject("pvp_apply_test");
        var entity = go.AddComponent<PlayerEntity>();
        entity.Status = new PlayerStatus();
        entity.Stats = new PlayerStats();

        PlayerSocialStatusApply.Apply(entity, 7, NameplateColors.PvpFlagSolid);
        Assert.AreEqual(7, ((PlayerStats)entity.Stats).Karma);
        Assert.AreEqual(NameplateColors.PvpFlagSolid, ((PlayerStatus)entity.Status).PvpFlag);

        Object.DestroyImmediate(go);
    }

    [Test]
    public void NameplateColorsEntity_readsLiveStatus()
    {
        var go = new GameObject("pvp_entity_bridge");
        var entity = go.AddComponent<PlayerEntity>();
        var playerStatus = new PlayerStatus();
        playerStatus.PvpFlag = NameplateColors.PvpFlagBlink;
        entity.Status = playerStatus;
        entity.Stats = new PlayerStats();

        Color purple = NameplateColorsEntity.Resolve(entity, DefaultWhite, 0d);
        Color white = NameplateColorsEntity.Resolve(entity, DefaultWhite, 0.5d);
        Assert.AreEqual(NameplateColors.PurpleFlag, purple);
        Assert.AreEqual(DefaultWhite, white);

        Object.DestroyImmediate(go);
    }
}