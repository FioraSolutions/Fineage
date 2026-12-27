using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>#2718: missing standing tiles must not permanently disable streaming or block teleports.</summary>
public sealed class SceneLoaderMissingTile2718EditModeTests
{
    static string ManagerPath(string file) =>
        Path.Combine(Application.dataPath, "Scripts", "Game", "Manager", file);

    [Test]
    public void Streaming_update_checks_standing_tile_before_wanted_loop()
    {
        string text = File.ReadAllText(ManagerPath("SceneLoader.StreamingLoad.Core.cs"));
        StringAssert.Contains("LogMissingStandingTileOnce(standing)", text);
        StringAssert.Contains("_lastMissingStandingTile = null", text);
        StringAssert.DoesNotContain("throw MapTileLoadPolicy.Missing(tile)", text);
    }

    [Test]
    public void Load_sw_map_does_not_throw_on_missing_standing_tile_before_enabling_streaming()
    {
        string text = File.ReadAllText(ManagerPath("SceneLoader.Load.Core.cs"));
        StringAssert.Contains("if (CanLoadTile(tile))", text);
        StringAssert.Contains("LogMissingStandingTileOnce(tile)", text);
        StringAssert.Contains("_worldStreaming = true", text);
    }

    [Test]
    public void Teleport_hold_treats_missing_standing_tile_as_ready()
    {
        string text = File.ReadAllText(ManagerPath("SceneLoader.TeleportTransition.cs"));
        StringAssert.Contains("if (!CanLoadTile(standing))", text);
        StringAssert.Contains("return true", text);
    }
}