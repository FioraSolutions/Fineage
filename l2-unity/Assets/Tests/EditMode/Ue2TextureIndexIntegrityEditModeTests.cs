using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// ue2-texture-index.tsv must list every committed texture under Resources/Data/Textures.
/// A stale index produces "[Ue2Material] ... texture ... missing" at login (e.g. Orc_Dgn_light002).
/// Regenerate with tools/interlude-extract/build_ue2_material_gap.py.
/// </summary>
public sealed class Ue2TextureIndexIntegrityEditModeTests
{
    static readonly string[] TextureExtensions = { ".png", ".tga", ".jpg", ".jpeg", ".dds" };

    static string TexturesRoot =>
        Path.Combine(Application.dataPath, "Resources", "Data", "Textures");

    static string TextureIndexPath =>
        Path.GetFullPath(Path.Combine(
            Application.dataPath, "..", "Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-index.tsv"));

    static void ParseIndexRows(List<(string name, string package, string resourcePath)> rows)
    {
        foreach (string line in File.ReadAllLines(TextureIndexPath))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("name\t", StringComparison.Ordinal))
                continue;
            string[] parts = line.Split('\t');
            if (parts.Length < 3)
                continue;
            rows.Add((parts[0], parts[1], parts[2]));
        }
    }

    static HashSet<(string package, string name)> LoadIndexKeys()
    {
        var keys = new HashSet<(string, string)>();
        var rows = new List<(string name, string package, string resourcePath)>();
        ParseIndexRows(rows);
        for (int i = 0; i < rows.Count; i++)
            keys.Add((rows[i].package.ToLowerInvariant(), rows[i].name.ToLowerInvariant()));
        return keys;
    }

    static bool TextureFileExists(string resourcePathWithoutDataPrefix)
    {
        // resource_path is Resources-relative and always includes the Data/ segment,
        // e.g. Data/Textures/pkg/name — not Textures/pkg/name.
        string rel = resourcePathWithoutDataPrefix.StartsWith("Data/", StringComparison.Ordinal)
            ? resourcePathWithoutDataPrefix
            : "Data/" + resourcePathWithoutDataPrefix.TrimStart('/');
        string basePath = Path.Combine(Application.dataPath, "Resources",
            rel.Replace('/', Path.DirectorySeparatorChar));
        for (int i = 0; i < TextureExtensions.Length; i++)
        {
            if (File.Exists(basePath + TextureExtensions[i]))
                return true;
        }
        if (File.Exists(basePath + ".cubemap"))
            return true;
        return false;
    }

    [Test]
    public void Every_committed_texture_file_has_a_case_insensitive_index_row()
    {
        Assert.IsTrue(Directory.Exists(TexturesRoot), "textures root missing: " + TexturesRoot);
        Assert.IsTrue(File.Exists(TextureIndexPath), "texture index missing: " + TextureIndexPath);

        HashSet<(string package, string name)> keys = LoadIndexKeys();
        var missing = new List<string>();
        foreach (string path in Directory.EnumerateFiles(TexturesRoot, "*.*", SearchOption.AllDirectories))
        {
            string ext = Path.GetExtension(path);
            bool listed = false;
            for (int i = 0; i < TextureExtensions.Length; i++)
            {
                if (string.Equals(ext, TextureExtensions[i], StringComparison.OrdinalIgnoreCase))
                {
                    listed = true;
                    break;
                }
            }
            if (!listed)
            {
                if (string.Equals(ext, ".cubemap", StringComparison.OrdinalIgnoreCase))
                    listed = true;
                else
                    continue;
            }

            string rel = Path.GetRelativePath(TexturesRoot, path).Replace('\\', '/');
            string package = rel.Contains('/') ? rel.Split('/')[0] : "";
            string name = Path.GetFileNameWithoutExtension(path);
            if (!keys.Contains((package.ToLowerInvariant(), name.ToLowerInvariant())))
                missing.Add(rel);
        }

        Assert.AreEqual(0, missing.Count,
            missing.Count + " texture(s) missing from ue2-texture-index.tsv; first: "
            + string.Join(", ", missing.Count > 20 ? missing.GetRange(0, 20) : missing));
    }

    [Test]
    public void Every_index_row_points_at_an_existing_texture_file_on_disk()
    {
        Assert.IsTrue(File.Exists(TextureIndexPath), "texture index missing: " + TextureIndexPath);
        var rows = new List<(string name, string package, string resourcePath)>();
        ParseIndexRows(rows);
        var missing = new List<string>();
        for (int i = 0; i < rows.Count; i++)
        {
            if (!TextureFileExists(rows[i].resourcePath))
                missing.Add(rows[i].package + "." + rows[i].name + " -> " + rows[i].resourcePath);
        }

        Assert.AreEqual(0, missing.Count,
            missing.Count + " index row(s) with no texture file; first: "
            + string.Join(", ", missing.Count > 20 ? missing.GetRange(0, 20) : missing));
    }

    [Test]
    public void Orc_Dgn_light002_resolves_through_committed_texture_index()
    {
        var names = new List<string>();
        var packages = new List<string>();
        var paths = new List<string>();
        L2Ue2MaterialApply.LoadIndex(TextureIndexPath, names, packages, paths);
        var errors = new List<string>();
        string picked = L2Ue2MaterialApply.PickTexturePath(
            names, packages, paths, "rhion_orc_dungeon_t.Orc_Dgn_light002", errors, "Orc_Dgn_light001_shader");
        Assert.AreEqual("Data/Textures/rhion_orc_dungeon_t/Orc_Dgn_light002", picked, string.Join("; ", errors));
        Assert.AreEqual(0, errors.Count);

        string disk = Path.Combine(TexturesRoot, "rhion_orc_dungeon_t", "Orc_Dgn_light002.png");
        Assert.IsTrue(File.Exists(disk), "Orc_Dgn_light002.png missing at " + disk);
    }

    [Test]
    public void Orc_Dgn_light001_shader_specular_panner_leaf_resolves_in_texture_index()
    {
        const string pkg = "rhion_orc_dungeon_t";
        const string shaderName = "Orc_Dgn_light001_shader";
        IReadOnlyDictionary<string, string> chain =
            L2TwoSidedMaterials.RequirePackageChainProps(pkg, shaderName);
        var props = new Dictionary<string, string>(chain, StringComparer.OrdinalIgnoreCase);
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(pkg, shaderName, props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        Assert.AreEqual("rhion_orc_dungeon_t.Orc_Dgn_light002", eval.SpecularTexture);

        var names = new List<string>();
        var packages = new List<string>();
        var paths = new List<string>();
        L2Ue2MaterialApply.LoadIndex(TextureIndexPath, names, packages, paths);
        var errors = new List<string>();
        string picked = L2Ue2MaterialApply.PickTexturePath(
            names, packages, paths, eval.SpecularTexture, errors, shaderName);
        Assert.AreEqual("Data/Textures/rhion_orc_dungeon_t/Orc_Dgn_light002", picked, string.Join("; ", errors));
        Assert.AreEqual(0, errors.Count);
    }
}