using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Character-select pawn animation triggers vs Interlude retail (#2790).
/// </summary>
public sealed class LobbyCharSelectMotion2790EditModeTests
{
    [Test]
    public void Locomotion_prefixes_match_AnimationManager_wait_and_walk_tokens()
    {
        Assert.AreEqual(AnimationNames.WAIT.ToString(), LobbyCharSelectMotionPolicy.WaitLocomotionPrefix);
        Assert.AreEqual(AnimationNames.WALK.ToString(), LobbyCharSelectMotionPolicy.WalkLocomotionPrefix);
    }

    [Test]
    public void Victory_wire_id_maps_to_Social_victory_stem()
    {
        Assert.IsTrue(
            LobbyCharSelectMotionPolicy.TryGetVictoryClipStem(out string stem),
            "Victory wire SocialAction must resolve in InterludeSocialAnimationCatalog");
        Assert.AreEqual("Social_victory", stem);
        Assert.AreEqual(
            (int)ActionType.SocialVictory,
            13,
            "ActionWnd panel id (documented; wire id is VictoryWireSocialActionId)");
        Assert.AreEqual(3, LobbyCharSelectMotionPolicy.VictoryWireSocialActionId);
    }

    [Test]
    public void Click_policy_matches_retail_select_vs_victory()
    {
        Assert.IsFalse(LobbyCharSelectMotionPolicy.ShouldPlayVictoryOnPawnClick(false, false));
        Assert.IsFalse(LobbyCharSelectMotionPolicy.ShouldPlayVictoryOnPawnClick(false, true));
        Assert.IsTrue(LobbyCharSelectMotionPolicy.ShouldPlayVictoryOnPawnClick(true, false));
        Assert.IsFalse(LobbyCharSelectMotionPolicy.ShouldPlayVictoryOnPawnClick(true, true));

        Assert.IsTrue(LobbyCharSelectMotionPolicy.ShouldChangeSelectionOnPawnClick(false));
        Assert.IsFalse(LobbyCharSelectMotionPolicy.ShouldChangeSelectionOnPawnClick(true));
    }

    [Test]
    public void Every_player_race_has_imported_Social_victory_clip()
    {
        foreach ((CharacterRaceAnimation race, string _, string _) in InterludeSocialAnimationCatalog.AllRaces())
        {
            Assert.IsTrue(
                LobbyCharSelectMotionPolicy.TryLoadVictoryClip(race, out AnimationClip clip),
                "missing victory clip for " + race);
            Assert.IsNotNull(clip);
            StringAssert.Contains(
                InterludeSocialAnimationCatalog.ExpectedClipFileSubstring(race, "Social_victory"),
                clip.name);
        }
    }

    [Test]
    public void Character_select_sources_use_shared_motion_policy()
    {
        string root = Path.Combine(
            Application.dataPath,
            "Scripts/Game/Character");
        string selectable = File.ReadAllText(Path.Combine(root, "SelectableCharacterEntity.Helpers.cs"));
        string selector = File.ReadAllText(Path.Combine(root, "CharacterSelector.Select.Helpers.cs"));
        string creator = File.ReadAllText(Path.Combine(root, "CharacterCreator.Create.cs"));

        StringAssert.Contains("LobbyCharSelectMotionPolicy", selectable);
        StringAssert.Contains("LobbyCharSelectMotionPolicy.TryLoadVictoryClip", selectable);
        StringAssert.DoesNotContain("ao_Social_victory_", selectable);

        StringAssert.Contains("LobbyCharSelectMotionPolicy.ShouldPlayVictoryOnPawnClick", selector);
        StringAssert.Contains("LobbyCharSelectMotionPolicy.WaitLocomotionPrefix", creator);
    }
}