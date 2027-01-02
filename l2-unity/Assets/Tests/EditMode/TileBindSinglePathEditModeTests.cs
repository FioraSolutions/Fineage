using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Baked tile parts are bound (two-sided materials, StaticMesh sway) by one method,
/// SceneLoader.BindMapTilePart, for streamed tiles and the additive l2_lobby scene.
/// The lobby used to skip it, so none of its 822 swaying actors moved; a login-only
/// FoliageSway list sat unused next to it.
/// </summary>
public sealed class TileBindSinglePathEditModeTests
{
    const string Owner = "SceneLoader.StreamingUnload.Helpers.cs";

    [Test]
    public void StaticMeshes_tile_bind_upgrades_ue2_materials_on_streamed_root()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/Game/Manager", Owner);
        Assert.IsTrue(File.Exists(path), path);
        string text = File.ReadAllText(path);
        Assert.IsTrue(
            text.Contains("L2Ue2MaterialRuntime.EnsureOn(_instance.gameObject)"),
            Owner + " must ensure L2Ue2MaterialRuntime before hierarchy rebuild (#3515 login fern bind race)");
        Assert.IsTrue(
            text.Contains("L2Ue2MaterialRuntime.RebuildHierarchyAll(go)"),
            Owner + " must call L2Ue2MaterialRuntime.RebuildHierarchyAll when binding StaticMeshes "
            + "(#2842 flat tree crowns on stale baked URP Lit forks)");
        Assert.IsTrue(
            text.Contains("L2StaticMeshRenderFlagsSystem.BindTile(tile, go)"),
            Owner + " must bind StaticMesh render flags from staticmesh-actor-render.tsv (#1688)");
        Assert.IsTrue(
            text.Contains("L2StaticMeshLodCullSystem.BindTile(tile, go)"),
            Owner + " must bind StaticMesh L2 LOD distance culling (#1692)");
    }

    [Test]
    public void SwayBindHasOneCaller()
    {
        string scripts = Path.Combine(Application.dataPath, "Scripts");
        var failures = new List<string>();
        foreach (string file in Directory.EnumerateFiles(scripts, "*.cs", SearchOption.AllDirectories))
        {
            string name = Path.GetFileName(file);
            if (name == Owner || name.StartsWith("L2StaticMeshSway"))
                continue;
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimStart();
                if (line.StartsWith("//") || line.StartsWith("///"))
                    continue;
                if (line.Contains("L2StaticMeshSwaySystem.BindTile("))
                    failures.Add(file.Substring(Application.dataPath.Length) + ":" + (i + 1)
                        + " binds sway outside SceneLoader.BindMapTilePart");
            }
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }
}
