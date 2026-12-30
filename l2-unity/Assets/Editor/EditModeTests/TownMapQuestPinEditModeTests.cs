using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>#2888 — quest push pin on the town/dungeon map layer.</summary>
public sealed class TownMapQuestPinEditModeTests
{
    static string ReadAsset(string relative)
    {
        string path = Path.Combine(Application.dataPath, relative);
        Assert.IsTrue(File.Exists(path), "missing " + path);
        return File.ReadAllText(path);
    }

    [Test]
    public void Detailed_map_overlay_draws_quest_pin_with_shared_map_mark()
    {
        string overlay = ReadAsset("Scripts/UI/Game/Map/DetailedMapOverlay.cs");
        StringAssert.Contains("PlaceQuestPin", overlay);
        StringAssert.Contains("MapWindow.QuestPinTexture", overlay);
        StringAssert.Contains("MapWindow.QuestPinSizePx", overlay);
        StringAssert.Contains("town-quest-pin", overlay);
        StringAssert.Contains("QuestTargetService.TryPrimary", overlay);
    }

    [Test]
    public void Town_quest_pin_uses_fixed_pixel_size_and_hides_when_quest_ends()
    {
        string overlay = ReadAsset("Scripts/UI/Game/Map/DetailedMapOverlay.cs");
        StringAssert.Contains("_questPin.style.width = MapWindow.QuestPinSizePx", overlay);
        StringAssert.Contains("_questPin.style.height = MapWindow.QuestPinSizePx", overlay);
        StringAssert.Contains("_questPin.style.display = DisplayStyle.None", overlay);
        StringAssert.Contains("ContainsWorldPosition(_openZone", overlay);
    }

    [Test]
    public void Town_map_close_clears_quest_pin()
    {
        string overlay = ReadAsset("Scripts/UI/Game/Map/DetailedMapOverlay.cs");
        int close = overlay.IndexOf("public void Close()", System.StringComparison.Ordinal);
        Assert.Greater(close, 0);
        string block = overlay.Substring(close, overlay.IndexOf("void SetHotspotsVisible", close, System.StringComparison.Ordinal) - close);
        StringAssert.Contains("_questPin", block);
        StringAssert.Contains("DisplayStyle.None", block);
    }
}