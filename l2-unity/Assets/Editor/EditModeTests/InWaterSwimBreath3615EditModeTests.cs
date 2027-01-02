using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3615: InWater locomotion, SetupGauge breath UI, underwater ambient flag.</summary>
public sealed class InWaterSwimBreath3615EditModeTests
{
    [TearDown]
    public void TearDown()
    {
        BreathGaugeOverlay.Hide();
        ClearLocalUnderwaterViaGait();
    }

    static void ClearLocalUnderwaterViaGait()
    {
        var hero = new GameObject("tearDown-underwater").AddComponent<PlayerEntity>();
        hero.Identity = new EntityIdentity { Id = 1 };
        MovementGaitApply.Apply(hero, running: false, inWater: false);
        Object.DestroyImmediate(hero.gameObject);
    }

    [Test]
    [Test]
    public void SkillAnimationDatabase_includes_interlude_swim_override_slots()
    {
        CollectionAssert.Contains(SkillAnimationDatabase.CatalogOverrideSlots, PlayerSwimAnim.SwimMove);
        CollectionAssert.Contains(SkillAnimationDatabase.CatalogOverrideSlots, PlayerSwimAnim.SwimWait);
        CollectionAssert.Contains(SkillAnimationDatabase.CatalogOverrideSlots, PlayerSwimAnim.SwimDeath);
    }

    [Test]
    public void PlayerSwimAnim_maps_ground_locomotion_requests_to_swim_states()
    {
        Assert.IsTrue(PlayerSwimAnim.TryResolveRequest("wait_1HS", out string waitState, out bool waitLoco));
        Assert.AreEqual(PlayerSwimAnim.SwimWait, waitState);
        Assert.IsTrue(waitLoco);

        Assert.IsTrue(PlayerSwimAnim.TryResolveRequest("run_dual", out string moveState, out bool moveLoco));
        Assert.AreEqual(PlayerSwimAnim.SwimMove, moveState);
        Assert.IsTrue(moveLoco);
    }

    [Test]
    public void ChangeMoveType_inWater_toggles_identity_and_local_underwater_for_hero()
    {
        var hero = new GameObject("hero").AddComponent<PlayerEntity>();
        hero.Identity = new EntityIdentity { Id = 42 };

        MovementGaitApply.Apply(hero, running: true, inWater: true);
        Assert.IsTrue(hero.Identity.InWater);
        Assert.AreEqual(1, hero.Identity.InsideZone);
        Assert.IsTrue(LocalPlayerEnvironmentState.IsLocalUnderwater);

        MovementGaitApply.Apply(hero, running: false, inWater: false);
        Assert.IsFalse(hero.Identity.InWater);
        Assert.AreEqual(0, hero.Identity.InsideZone);
        Assert.IsFalse(LocalPlayerEnvironmentState.IsLocalUnderwater);

        Object.DestroyImmediate(hero.gameObject);
    }

    [Test]
    public void MoveState_gait_without_inWater_does_not_clear_existing_water_flag()
    {
        var hero = new GameObject("hero-water").AddComponent<PlayerEntity>();
        hero.Identity = new EntityIdentity { Id = 7, InWater = true, InsideZone = 1 };

        MovementGaitApply.Apply(hero, running: true);
        Assert.IsTrue(hero.Identity.InWater);

        Object.DestroyImmediate(hero.gameObject);
    }

    [Test]
    public void SetupGauge_codec_round_trips_interlude_layout()
    {
        var sent = new SetupGaugeNetMsg
        {
            Color = SetupGaugeColor.Cyan,
            CurrentMs = 45000,
            MaxMs = 60000,
        };

        byte[] payload = NetCodec.EncodeSetupGauge(sent);
        Assert.AreEqual(12, payload.Length);

        SetupGaugeNetMsg decoded = NetCodec.DecodeSetupGauge(payload);
        Assert.AreEqual(SetupGaugeColor.Cyan, decoded.Color);
        Assert.AreEqual(45000, decoded.CurrentMs);
        Assert.AreEqual(60000, decoded.MaxMs);
    }

    [Test]
    public void SetupGauge_cyan_drives_breath_overlay_lifecycle()
    {
        NetGaugeApply.ApplySetupGauge(new SetupGaugeNetMsg
        {
            Color = SetupGaugeColor.Cyan,
            CurrentMs = 30000,
            MaxMs = 30000,
        });

        Assert.IsTrue(BreathGaugeOverlay.IsActive);
        Assert.Greater(BreathGaugeOverlay.Remaining01, 0.9f);

        NetGaugeApply.ApplySetupGauge(new SetupGaugeNetMsg
        {
            Color = SetupGaugeColor.Cyan,
            CurrentMs = 0,
            MaxMs = 60000,
        });

        Assert.IsFalse(BreathGaugeOverlay.IsActive);
        Assert.AreEqual(-1f, BreathGaugeOverlay.Remaining01);
    }

    [Test]
    public void OfficialAmbientSound_water_type_follows_local_underwater_state()
    {
        LocalPlayerEnvironmentState.NotifyInWater(new GameObject("p").AddComponent<PlayerEntity>(), true);
        Assert.IsTrue(
            OfficialAmbientSoundUnits.IsTypeActive(
                AmbientSoundType.AST1_Water,
                isNight: false,
                isUnderwater: LocalPlayerEnvironmentState.IsLocalUnderwater));

        ClearLocalUnderwaterViaGait();
        Assert.IsFalse(
            OfficialAmbientSoundUnits.IsTypeActive(
                AmbientSoundType.AST1_Water,
                isNight: false,
                isUnderwater: LocalPlayerEnvironmentState.IsLocalUnderwater));
    }
}