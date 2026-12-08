#if UNITY_EDITOR
using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Declares the deco StaticMesh errors that parsing a tile is expected to log, read from that tile's
/// own dump in file order.
///
/// Parsing a TerrainInfo also parses its deco layers, and a deco layer may name a static mesh the repo
/// never imported (#2016). Those errors are real and must keep failing the build until the assets land,
/// so the test states them explicitly instead of ignoring failing messages. Two properties matter:
///
/// 1. every expected line must actually arrive (LogAssert requires it), and
/// 2. every unexpected log still fails the test — nothing is globally silenced.
///
/// The list is derived from the dump rather than hand-written, so it cannot drift from the data and
/// cannot hide a mesh that starts missing later. Order is dump order, which is parser order, so the
/// strict in-order comparison is kept instead of turning order checking off.
/// </summary>
public static class TerrainDecoGapExpectations
{
    /// <summary>
    /// Registers one expectation per DecoLayers line whose StaticMesh is absent from the repo, in dump
    /// order. Call before parsing the tile; a tile whose parse throws before its DecoLayers section is
    /// reached must not call this, because nothing would be logged.
    /// </summary>
    public static void ExpectMissingDecoMeshes(string tile)
    {
        string dump = Path.Combine(Application.dataPath, "Resources/Data/Maps", tile, "Meta", "TerrainInfo0.txt");
        if (!File.Exists(dump))
            throw new FileNotFoundException("TerrainInfo0 for tile '" + tile + "' is missing at '" + dump + "'.", dump);

        foreach (string raw in File.ReadAllLines(dump))
        {
            string line = raw.Trim();
            if (!line.StartsWith("DecoLayers", StringComparison.Ordinal))
                continue;

            Match mesh = Regex.Match(line, @"StaticMesh=StaticMesh'([^']+)'");
            if (!mesh.Success)
                continue;

            string reference = mesh.Groups[1].Value;
            if (reference.IndexOf("None", StringComparison.Ordinal) >= 0)
                continue;
            if (DecoMeshExists(reference))
                continue;

            // The parser logs the whole "StaticMesh='Package.Group.Name'" argument, so match it verbatim.
            LogAssert.Expect(LogType.Error,
                new Regex(@"\[Interlude deco\] missing StaticMesh .*" + Regex.Escape(reference) + ".*"));
        }
    }

    /// <summary>
    /// Same resolution the loader uses: <c>StaticMeshes/&lt;package&gt;/&lt;name&gt;.fbx</c>, or the baked
    /// <c>Prefab/&lt;name&gt;.prefab</c> beside it. A reference with three parts takes package and last
    /// name, exactly like <c>L2MetaDataUtils.GetFolderAndFileFromInfo</c>.
    /// </summary>
    static bool DecoMeshExists(string reference)
    {
        string[] parts = reference.Split('.');
        string package = parts[0];
        string name = parts.Length > 2 ? parts[2] : parts[parts.Length - 1];
        string folder = Path.Combine(Application.dataPath, "Resources/Data/StaticMeshes", package);

        return File.Exists(Path.Combine(folder, name + ".fbx"))
            || File.Exists(Path.Combine(folder, "Prefab", name + ".prefab"));
    }
}
#endif
