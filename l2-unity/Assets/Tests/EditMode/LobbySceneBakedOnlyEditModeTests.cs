using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The l2_lobby scene is a host for the baked Lobby.unr prefabs only
/// (Brushes, StaticMeshes, terrain, deco, sky). A visible renderer authored
/// directly in the scene is not an original actor. The hand-placed harbor
/// "Water" planes were one: an opaque Cull Off teal sheet at Unity y -122.6
/// that crossed the login camera (teal band over Jungle03) and sat under the
/// character-select hall (teal floor). Lobby.unr has no such actor; its only
/// water is the BSP sheet Brush14 (FX_E_T.WaterSurfaceShaderSet.WaterShader01).
/// </summary>
public sealed class LobbySceneBakedOnlyEditModeTests
{
    const string ScenePath = "Resources/Scenes/l2_lobby.unity";

    [Test]
    public void LobbySceneHasNoEnabledHandPlacedRenderer()
    {
        string path = Path.Combine(Application.dataPath, ScenePath);
        if (!File.Exists(path))
            Assert.Fail("missing scene Assets/" + ScenePath);

        string text = File.ReadAllText(path);
        string[] docs = Regex.Split(text, @"(?=^--- !u!)", RegexOptions.Multiline);
        var names = new Dictionary<string, string>();
        foreach (string doc in docs)
        {
            Match go = Regex.Match(doc, @"^--- !u!1 &(-?\d+)");
            if (!go.Success)
                continue;
            Match name = Regex.Match(doc, @"^  m_Name: (.*)$", RegexOptions.Multiline);
            names[go.Groups[1].Value] = name.Success ? name.Groups[1].Value.Trim() : "";
        }

        var failures = new List<string>();
        foreach (string doc in docs)
        {
            // MeshRenderer (23) and SkinnedMeshRenderer (137) authored in the scene file.
            Match r = Regex.Match(doc, @"^--- !u!(23|137) &(-?\d+)");
            if (!r.Success)
                continue;
            if (Regex.IsMatch(doc, @"^  m_Enabled: 0$", RegexOptions.Multiline))
                continue;
            Match owner = Regex.Match(doc, @"m_GameObject: \{fileID: (-?\d+)\}");
            string id = owner.Success ? owner.Groups[1].Value : "?";
            names.TryGetValue(id, out string goName);
            failures.Add("enabled renderer &" + r.Groups[2].Value + " on GameObject '" + goName
                + "' (&" + id + ") in Assets/" + ScenePath
                + "; visible lobby geometry must come from the baked Lobby.unr prefabs");
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    [Test]
    public void LobbySceneHasOneTerrainSheet()
    {
        // The sheet is the baked mesh (Maps/l2_lobby/l2_lobby.prefab), as for streamed
        // tiles. A Unity Terrain copy of it at the same place z-fights the mesh (path
        // with gaps, layers missing) and draws with a material template that does not exist.
        string path = Path.Combine(Application.dataPath, ScenePath);
        string text = File.ReadAllText(path);
        var failures = new List<string>();
        if (Regex.IsMatch(text, @"^--- !u!218 ", RegexOptions.Multiline))
            failures.Add("Terrain component authored in Assets/" + ScenePath);

        string unityTerrain = Path.Combine(Application.dataPath, "Resources/Data/Maps/l2_lobby/UnityTerrain");
        if (Directory.Exists(unityTerrain))
        {
            foreach (string meta in Directory.EnumerateFiles(unityTerrain, "*.prefab.meta"))
            {
                Match guid = Regex.Match(File.ReadAllText(meta), @"^guid: (\w+)", RegexOptions.Multiline);
                if (guid.Success && text.Contains("guid: " + guid.Groups[1].Value))
                    failures.Add("Assets/" + ScenePath + " instantiates " + meta.Substring(Application.dataPath.Length)
                        .Replace(".meta", "") + "; the terrain sheet is Maps/l2_lobby/l2_lobby.prefab");
            }
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }
}
