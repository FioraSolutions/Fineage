using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #3555: committed tree bark materials must resolve <c>_BaseMap</c> to the package diffuse PNG.
/// Stale serialized guids sample Unity's default white albedo on <see cref="L2Ue2MaterialApply.TreeLeafShaderName"/>'s
/// bark sibling <c>L2/World/TreeModulate2X</c>.
/// </summary>
public sealed class Issue3555TreeBarkAlbedoEditModeTests
{
    const string TreeBarkShader = "L2/World/TreeModulate2X";
    const string GludioBark1 =
        "Assets/Resources/Data/Textures/gludio_tree_t/Materials/gludio_tree6_bark1.mat";
    const string SwayMeshTable = "Data/Meta/World/ue2-staticmesh-sway.tsv";
    const string SlotTable = "Data/Meta/World/ue2-staticmesh-material-slots.tsv";

    [Test]
    public void Gludio_tree6_bark1_has_tree_shader_and_resolved_albedo()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(GludioBark1);
        Assert.IsNotNull(mat, GludioBark1);
        Assert.AreEqual(TreeBarkShader, mat.shader.name, GludioBark1);
        Assert.IsTrue(TryGetBoundAlbedo(mat, out Texture albedo, out string path), GludioBark1 + " _BaseMap");
        Assert.IsNotNull(albedo, GludioBark1 + ": missing albedo (stale guid -> white trunk)");
        StringAssert.Contains("gludio_tree6_bark1", path, "diffuse png stem");
    }

    [Test]
    public void Sway_mesh_tree_bark_committed_mats_use_tree_shader_and_resolve_albedo()
    {
        var failures = new List<string>();
        foreach (var key in LoadSwayTreeBarkMaterialKeys())
        {
            if (!L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(key.Package, key.MaterialName, out string matPath))
                continue;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null || mat.shader == null)
            {
                failures.Add(matPath + ": missing material/shader");
                continue;
            }

            if (mat.shader.name != TreeBarkShader
                && mat.shader.name != L2StaticMeshMaterialRole.StaticMeshShaderName)
            {
                failures.Add(matPath + ": shader " + mat.shader.name);
                continue;
            }

            if (!TryGetBoundAlbedo(mat, out Texture albedo, out _))
                failures.Add(matPath + ": has no _BaseMap/_MainTex slot");
            else if (albedo == null)
                failures.Add(matPath + ": albedo guid unresolved (white trunk)");
        }

        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    [Test]
    public void Bare_bark_apply_keeps_existing_albedo()
    {
        var source = AssetDatabase.LoadAssetAtPath<Material>(GludioBark1);
        Assert.IsNotNull(source);
        Assert.IsTrue(TryGetBoundAlbedo(source, out Texture before, out _), "precondition");
        Assert.IsNotNull(before);

        var instance = new Material(source);
        try
        {
            L2Ue2MaterialApply.Apply(
                instance,
                L2Ue2MaterialChain.BareTexture("gludio_tree6_bark1"),
                0f,
                _ => null,
                "gludio_tree_t");
            Assert.AreEqual(TreeBarkShader, instance.shader.name);
            Assert.IsTrue(TryGetBoundAlbedo(instance, out Texture after, out _), "after apply");
            Assert.IsNotNull(after, "Apply must not strip serialized bark albedo");
            Assert.AreEqual(before, after);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    static bool TryGetBoundAlbedo(Material mat, out Texture tex, out string assetPath)
    {
        tex = null;
        assetPath = null;
        if (mat == null)
            return false;
        if (mat.HasProperty("_BaseMap"))
            tex = mat.GetTexture("_BaseMap");
        if (tex == null && mat.HasProperty("_MainTex"))
            tex = mat.GetTexture("_MainTex");
        if (tex == null)
            return mat.HasProperty("_BaseMap") || mat.HasProperty("_MainTex");
        assetPath = AssetDatabase.GetAssetPath(tex);
        return true;
    }

    readonly struct BarkKey
    {
        public readonly string Package;
        public readonly string MaterialName;
        public BarkKey(string package, string materialName)
        {
            Package = package;
            MaterialName = materialName;
        }
    }

    static HashSet<BarkKey> LoadSwayTreeBarkMaterialKeys()
    {
        var swayMeshes = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        string meshPath = Path.Combine(Application.streamingAssetsPath, SwayMeshTable);
        if (!File.Exists(meshPath))
            Assert.Fail("missing " + meshPath);
        foreach (string line in File.ReadAllLines(meshPath))
        {
            if (line.StartsWith("mesh\t", System.StringComparison.Ordinal))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length >= 3 && cells[2] == "1")
                swayMeshes.Add(cells[0]);
        }

        var keys = new HashSet<BarkKey>();
        string slotPath = Path.Combine(Application.streamingAssetsPath, SlotTable);
        if (!File.Exists(slotPath))
            Assert.Fail("missing " + slotPath);
        string[] slotLines = File.ReadAllLines(slotPath);
        for (int i = 0; i < slotLines.Length; i++)
        {
            string line = slotLines[i];
            if (i == 0 && line.StartsWith("mesh\t", System.StringComparison.Ordinal))
                continue;
            if (string.IsNullOrEmpty(line))
                continue;
            string[] c = line.Split('\t');
            if (c.Length < 8)
                continue;
            if (!swayMeshes.Contains(c[0]) || c[6] != "Texture")
                continue;
            string[] parts = c[7].Split('.');
            if (parts.Length < 2)
                continue;
            keys.Add(new BarkKey(parts[0], parts[parts.Length - 1]));
        }

        Assert.Greater(keys.Count, 0, "expected sway tree bark Texture slots in " + SlotTable);
        return keys;
    }
}