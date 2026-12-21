using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Interlude locomotion speed, stride length, weapon-swap clip parity, and footstep notify sync
/// across all 14 player race/gender bodies (#2527).
/// </summary>
public sealed class InterludeLocomotionStrideSync2527EditModeTests
{
    readonly struct RaceExpectation
    {
        public readonly CharacterRaceAnimation Profile;
        public readonly int BaseRunUu;
        public readonly int BaseWalkUu;

        public RaceExpectation(CharacterRaceAnimation profile, int baseRunUu, int baseWalkUu)
        {
            Profile = profile;
            BaseRunUu = baseRunUu;
            BaseWalkUu = baseWalkUu;
        }
    }

    static readonly RaceExpectation[] AllFourteenRaces =
    {
        new RaceExpectation(CharacterRaceAnimation.MFighter, 115, 80),
        new RaceExpectation(CharacterRaceAnimation.FFighter, 115, 80),
        new RaceExpectation(CharacterRaceAnimation.MMagic,   120, 78),
        new RaceExpectation(CharacterRaceAnimation.FMagic,   120, 78),
        new RaceExpectation(CharacterRaceAnimation.MElf,     125, 90),
        new RaceExpectation(CharacterRaceAnimation.FElf,     125, 90),
        new RaceExpectation(CharacterRaceAnimation.MDarkElf, 122, 85),
        new RaceExpectation(CharacterRaceAnimation.FDarkElf, 122, 85),
        new RaceExpectation(CharacterRaceAnimation.MOrc,     117, 70),
        new RaceExpectation(CharacterRaceAnimation.FOrc,     117, 70),
        new RaceExpectation(CharacterRaceAnimation.MShaman,  121, 70),
        new RaceExpectation(CharacterRaceAnimation.FShaman,  121, 70),
        new RaceExpectation(CharacterRaceAnimation.MDwarf,   115, 80),
        new RaceExpectation(CharacterRaceAnimation.FDwarf,   115, 80),
    };

    static readonly string[] AllWeaponTokens = { "Hand", "1HS", "2HS", "Dual", "Pole", "Bow" };

    [SetUp]
    public void SetUp()
    {
        AnimNotifyTable.Load();
    }

    [Test]
    public void LineageWarrior_authored_player_speeds_match_original_Interlude_constants()
    {
        Assert.AreEqual(120f, LocomotionGait.InterludePlayerBaseRunSpeedUu, 0.0001f);
        Assert.AreEqual(0.4f, LocomotionGait.InterludePlayerWalkingPct, 0.0001f);
        Assert.AreEqual(48f, LocomotionGait.InterludePlayerBaseWalkSpeedUu, 0.0001f);
        Assert.AreEqual(120f, LocomotionGait.InterludePlayerAuthoredSpeedUu(walk: false), 0.0001f);
        Assert.AreEqual(48f, LocomotionGait.InterludePlayerAuthoredSpeedUu(walk: true), 0.0001f);
    }

    [Test]
    public void All_14_player_races_have_valid_stride_clock_loop_and_two_surface_footsteps_for_every_weapon()
    {
        Assert.IsTrue(AnimNotifyTable.IsLoaded, "AnimNotifyTable failed to load: " + AnimNotifyTable.LoadError);

        foreach (RaceExpectation race in AllFourteenRaces)
        {
            Assert.IsTrue(
                PlayerLocomotionBodyCatalog.TryGet(race.Profile, out PlayerLocomotionBodyCatalog.Row row),
                "Missing PlayerLocomotionBodyCatalog row for " + race.Profile);

            string owner = race.Profile + "_anim";

            foreach (string weapon in AllWeaponTokens)
            {
                AssertGaitClip(race, row.RunHandClipResources, owner, weapon, walk: false);
                AssertGaitClip(race, row.WalkHandClipResources, owner, weapon, walk: true);
            }
        }
    }

    [Test]
    public void All_14_player_races_walk_rate_scales_against_48uu_and_run_rate_scales_against_120uu()
    {
        foreach (RaceExpectation race in AllFourteenRaces)
        {
            PlayerLocomotionPlayback.Subject subject = PlayerLocomotionPlayback.Subject.FromProfile(race.Profile);
            AnimationClip runClip = PlayerLocomotionBodyCatalog.LoadHandClip(race.Profile, walk: false);
            AnimationClip walkClip = PlayerLocomotionBodyCatalog.LoadHandClip(race.Profile, walk: true);
            Assert.IsNotNull(runClip, "Missing run_Hand clip for " + race.Profile);
            Assert.IsNotNull(walkClip, "Missing walk_Hand clip for " + race.Profile);

            float runCurrentMps = NumberUtils.ScaleToUnity(race.BaseRunUu);
            float runAuthoredMps = NumberUtils.ScaleToUnity(LocomotionGait.InterludePlayerBaseRunSpeedUu);
            float runRate = PlayerLocomotionPlayback.ResolveRunRate(subject, null, "run_hand", runCurrentMps, runAuthoredMps);

            float walkCurrentMps = NumberUtils.ScaleToUnity(race.BaseWalkUu);
            float walkAuthoredMps = NumberUtils.ScaleToUnity(LocomotionGait.InterludePlayerBaseWalkSpeedUu);
            float walkRate = PlayerLocomotionPlayback.ResolveWalkRate(subject, null, "walk_hand", walkCurrentMps, walkAuthoredMps);

            float runOfficial = GetOfficialCycle(race.Profile + "_anim", "Run_Hand_" + race.Profile);
            float walkOfficial = GetOfficialCycle(race.Profile + "_anim", "Walk_Hand_" + race.Profile);

            float expectedRun = (race.BaseRunUu / 120f) * (runClip.length / runOfficial);
            float expectedWalk = (race.BaseWalkUu / 48f) * (walkClip.length / walkOfficial);

            Assert.AreEqual(expectedRun, runRate, 0.001f, race.Profile + " run rate mismatch");
            Assert.AreEqual(expectedWalk, walkRate, 0.001f, race.Profile + " walk rate mismatch");
            Assert.Greater(walkRate, (walkClip.length / walkOfficial) * 1.4f, race.Profile + " walk rate too slow");
        }
    }

    [Test]
    public void MMagic_weapon_swap_between_10f_Hand_and_20f_2HS_preserves_exact_real_time_cycle()
    {
        PlayerLocomotionPlayback.Subject subject = PlayerLocomotionPlayback.Subject.FromProfile(CharacterRaceAnimation.MMagic);
        float liveMps = NumberUtils.ScaleToUnity(120f);
        float authoredMps = NumberUtils.ScaleToUnity(LocomotionGait.InterludePlayerBaseRunSpeedUu);

        Assert.IsTrue(PlayerLocomotionBodyCatalog.TryGet(CharacterRaceAnimation.MMagic, out var row));
        Assert.IsTrue(LocomotionStrideCatalog.TryResolveResourcesPath(row.RunHandClipResources, "Hand", out string handPath));
        Assert.IsTrue(LocomotionStrideCatalog.TryResolveResourcesPath(row.RunHandClipResources, "2HS", out string twoHandPath));

        AnimationClip handClip = Resources.Load<AnimationClip>(handPath);
        AnimationClip twoHandClip = Resources.Load<AnimationClip>(twoHandPath);
        Assert.IsNotNull(handClip);
        Assert.IsNotNull(twoHandClip);
        Assert.AreNotEqual(handClip.length, twoHandClip.length, "MMagic Run_Hand and Run_2HS have distinct Unity clip lengths");

        float handRate = PlayerLocomotionPlayback.ResolveRunRate(subject, null, "run_hand", liveMps, authoredMps);
        float twoHandRate = PlayerLocomotionPlayback.ResolveRunRate(subject, null, "run_2HS", liveMps, authoredMps);

        Assert.Greater(handRate, 0f);
        Assert.Greater(twoHandRate, 0f);
        Assert.AreEqual(handClip.length / handRate, twoHandClip.length / twoHandRate, 0.002f);
        Assert.AreEqual(10f / 12f, handClip.length / handRate, 0.002f);
    }

    [Test]
    public void Buffed_spawn_on_player_body_still_scales_against_120uu_not_buffed_speed()
    {
        var stats = new PlayerStats();
        PawnMoveSpeed.Apply(stats, 148f, 80f, templateChanged: true);
        Assert.AreEqual(148, stats.BaseRunSpeed);

        float authoredRunMps = NumberUtils.ScaleToUnity(LocomotionGait.InterludePlayerAuthoredSpeedUu(walk: false));
        float buffedMps = NumberUtils.ScaleToUnity(stats.RunRealSpeed);
        float buffedRate = LocomotionGait.PlaybackRateForSequence(
            buffedMps, authoredRunMps, 1f, 1f, LocomotionGait.MinRunRate, LocomotionGait.MaxRate);
        Assert.AreEqual(148f / 120f, buffedRate, 0.001f);

        PawnMoveSpeed.Apply(stats, 115f, 80f, templateChanged: false);
        float unbuffedMps = NumberUtils.ScaleToUnity(stats.RunRealSpeed);
        float unbuffedRate = LocomotionGait.PlaybackRateForSequence(
            unbuffedMps, authoredRunMps, 1f, 1f, LocomotionGait.MinRunRate, LocomotionGait.MaxRate);
        Assert.AreEqual(115f / 120f, unbuffedRate, 0.001f);
        Assert.Greater(buffedRate, unbuffedRate);
    }

    [Test]
    public void Hitch_latestOnly_never_lets_cotimed_breath_overwrite_surface_footstep()
    {
        const float step1Time = 0.181818187f;
        const float step2Time = 0.636363626f;

        Assert.IsFalse(AnimNotifyPlaybackWindow.ShouldReplaceChosenSound(
            hasChosen: true,
            candidateKey: step1Time, candidateSurfaceStep: false, candidateRandom: 5,
            chosenKey: step1Time, chosenSurfaceStep: true, chosenRandom: 100));

        Assert.IsTrue(AnimNotifyPlaybackWindow.ShouldReplaceChosenSound(
            hasChosen: true,
            candidateKey: step1Time, candidateSurfaceStep: true, candidateRandom: 100,
            chosenKey: step1Time, chosenSurfaceStep: false, chosenRandom: 5));

        Assert.IsTrue(AnimNotifyPlaybackWindow.ShouldReplaceChosenSound(
            hasChosen: true,
            candidateKey: step2Time, candidateSurfaceStep: true, candidateRandom: 100,
            chosenKey: step1Time, chosenSurfaceStep: true, chosenRandom: 100));

        Assert.IsFalse(AnimNotifyPlaybackWindow.ShouldReplaceChosenSound(
            hasChosen: true,
            candidateKey: step1Time, candidateSurfaceStep: true, candidateRandom: 100,
            chosenKey: step2Time, chosenSurfaceStep: true, chosenRandom: 100));
    }

    static void AssertGaitClip(
        RaceExpectation race,
        string handResourcesPath,
        string owner,
        string weapon,
        bool walk)
    {
        string gait = walk ? "Walk" : "Run";
        string label = race.Profile + " " + gait + "_" + weapon;

        Assert.IsTrue(
            LocomotionStrideCatalog.TryResolveResourcesPath(handResourcesPath, weapon, out string resPath),
            "Could not resolve Resources path for " + label);

        AnimationClip clip = Resources.Load<AnimationClip>(resPath);
        Assert.IsNotNull(clip, "Missing AnimationClip at " + resPath + " for " + label);
        Assert.IsTrue(clip.isLooping, "Locomotion clip is not looping: " + label);

        Assert.IsTrue(
            LocomotionStrideCatalog.TryGet(clip.name, out float strideMeters),
            "Missing baked stride for " + label + " (" + clip.name + ")");
        Assert.GreaterOrEqual(strideMeters, LocomotionGait.MinStrideMeters, "Invalid stride for " + label);

        string sequence = gait + "_" + weapon + "_" + race.Profile;
        Assert.IsTrue(
            AnimNotifyTable.TryGetByMeshSequence(owner, sequence, out IReadOnlyList<AnimNotifyBinding> bindings)
            && bindings != null && bindings.Count > 0,
            "Missing AnimNotifyTable row for " + owner + "/" + sequence);

        Assert.Greater(bindings[0].FrameCount, 0, "Missing frame_count for " + label);
        Assert.Greater(bindings[0].Rate, 0f, "Missing ukx rate for " + label);

        int surfaceSteps = 0;
        for (int i = 0; i < bindings.Count; i++)
        {
            AnimNotifyBinding b = bindings[i];
            if (b.ClassName == "AnimNotify_Sound" && b.SurfaceStep)
            {
                surfaceSteps++;
                Assert.Greater(b.Time, 0f, "Step time <= 0 for " + label);
                Assert.Less(b.Time, 1f, "Step time >= 1 for " + label);
                Assert.AreEqual(100, b.Random, "Step notify Random != 100 for " + label);
            }
        }

        Assert.AreEqual(2, surfaceSteps, "Expected exactly 2 surface footstep notifies for " + label);
    }

    static float GetOfficialCycle(string owner, string sequence)
    {
        Assert.IsTrue(
            AnimNotifyTable.TryGetByMeshSequence(owner, sequence, out var bindings)
            && bindings != null && bindings.Count > 0,
            "Missing notify row for " + owner + "/" + sequence);
        return bindings[0].FrameCount / bindings[0].Rate;
    }
}
