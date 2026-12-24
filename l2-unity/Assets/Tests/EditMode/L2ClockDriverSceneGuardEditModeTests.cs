using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Runtime <c>L2ClockDriver</c> is created only via <see cref="WorldClock.EnsurePersistent"/> in play mode.
/// Serialized strays in scene YAML cause duplicate roots and pollute builds.
/// </summary>
public sealed class L2ClockDriverSceneGuardEditModeTests
{
    const string ScenesFolder = "Resources/Scenes";

    static IEnumerable<string> SceneAssetPaths()
    {
        string root = Path.Combine(Application.dataPath, ScenesFolder);
        if (!Directory.Exists(root))
            yield break;

        foreach (string file in Directory.EnumerateFiles(root, "*.unity", SearchOption.AllDirectories))
            yield return "Assets/" + file.Substring(Application.dataPath.Length + 1).Replace('\\', '/');
    }

    [Test]
    public void No_scene_YAML_contains_serialized_L2ClockDriver()
    {
        var failures = new List<string>();
        int scanned = 0;
        foreach (string assetPath in SceneAssetPaths())
        {
            scanned++;
            string diskPath = Path.Combine(
                Application.dataPath,
                assetPath.Substring("Assets/".Length).Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(diskPath))
                continue;

            string text = File.ReadAllText(diskPath);
            if (Regex.IsMatch(text, @"^  m_Name: L2ClockDriver\s*$", RegexOptions.Multiline))
                failures.Add(assetPath + " contains a serialized L2ClockDriver GameObject");
        }

        Assert.Greater(scanned, 0, "expected at least one scene under Assets/" + ScenesFolder);

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }
}