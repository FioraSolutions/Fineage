using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>Char-select world entry must send SelectCharacter before Menu unloads (#2779 P0).</summary>
public sealed class WorldEntryHandoffOrderEditModeTests
{
    const string WorldEntrySourceRel =
        "Assets/Scripts/Game/Manager/SceneLoader.WorldEntry.cs";

    [Test]
    public void World_entry_routine_sends_SelectCharacter_before_lobby_unload()
    {
        string path = Path.Combine(Application.dataPath, "..", WorldEntrySourceRel);
        string text = File.ReadAllText(path);
        int routine = text.IndexOf("IEnumerator WorldEntryFromCharSelectRoutine", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(routine, 0, "WorldEntryFromCharSelectRoutine missing");
        int routineEnd = text.IndexOf("IEnumerator BeginWorldEntryAfterSpawnRoutine", routine, System.StringComparison.Ordinal);
        Assert.Greater(routineEnd, routine);
        string body = text.Substring(routine, routineEnd - routine);

        Assert.IsTrue(body.Contains("SelectCharacter"), "routine must send SelectCharacter");
        Assert.IsFalse(
            body.Contains("UnloadLobbyScenesAfterGameActive"),
            "Menu must stay loaded through the network phase");
    }

    [Test]
    public void Tile_load_unloads_lobby_after_spawn_handoff()
    {
        string path = Path.Combine(Application.dataPath, "..", WorldEntrySourceRel);
        string text = File.ReadAllText(path);
        Assert.IsTrue(
            text.Contains("BeginWorldEntryAfterSpawnSteps")
            && text.Contains("UnloadLobbyScenesAfterGameActive"),
            "spawn handoff must unload lobby before tile load");
    }

    [Test]
    public void Network_phase_timeout_matches_char_select_guard()
    {
        Assert.IsTrue(CharSelectNetworkPhase.HasTimedOut(CharSelectEnterGuard.TimeoutSeconds, true));
        Assert.IsFalse(CharSelectNetworkPhase.HasTimedOut(CharSelectEnterGuard.TimeoutSeconds - 0.01f, true));
        Assert.IsFalse(CharSelectNetworkPhase.HasTimedOut(CharSelectEnterGuard.TimeoutSeconds, false));
    }
}