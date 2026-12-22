using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2526: committed world <c>static_mesh</c> materials migrated off URP Lit must stay on fog-capable Modulate2X shaders.
/// </summary>
public sealed class WorldMigratedStaticMeshMaterialsEditModeTests
{
    const string StaticMeshShaderName = "L2/World/StaticMeshModulate2X";
    const string StaticMeshShaderAsset =
        "Assets/Resources/Data/Shaders/World/L2StaticMeshModulate2X.shader";
    const string UrpLitShaderName = "Universal Render Pipeline/Lit";

    static readonly HashSet<string> AllowedStaticMeshRoleShaderNames = new(StringComparer.Ordinal)
    {
        StaticMeshShaderName,
        "L2/World/TreeModulate2X",
        "L2/World/WoodPlankModulate2X",
        L2Ue2MaterialChain.ChainShaderName,
    };

    /// <summary>Props name a diffuse texture that is not imported under Resources yet; shader migration only (#2526).</summary>
    static readonly HashSet<string> KnownSpeedTreeStaticMeshMatPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t006.mat",
        "Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t008.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_wood02.mat",
        "Assets/Resources/Data/Textures/rune_village_01_t/Materials/rune_sapling.mat",
        "Assets/Resources/Data/Textures/schtgart_dwarf_startpoint_t/Materials/DW_fcrank_rail.mat",
    };

    static readonly HashSet<string> KnownMissingAlbedoMatPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "Assets/Resources/Data/Textures/dion_northvillage_t/Materials/di_deco03_m.mat",
        "Assets/Resources/Data/Textures/dion_northvillage_t/Materials/di_deco04_2sm.mat",
        "Assets/Resources/Data/Textures/dion_northvillage_t/Materials/di_deco06_2sm.mat",
        "Assets/Resources/Data/Textures/dion_northvillage_t/Materials/di_tent02b_2sm.mat",
        "Assets/Resources/Data/Textures/dion_northvillage_t/Materials/di_tent03_2s.mat",
        "Assets/Resources/Data/Textures/dion_punish_t/Materials/coffin_gray10_mask.mat",
        "Assets/Resources/Data/Textures/dion_punish_t/Materials/cut_gray01_mask.mat",
        "Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray01_mask.mat",
        "Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray08_side.mat",
        "Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray09_mask.mat",
        "Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray10_mask.mat",
        "Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray11_side.mat",
        "Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray12_mask.mat",
        "Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray13_mask.mat",
        "Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray14_mask.mat",
        "Assets/Resources/Data/Textures/dion_punish_t/Materials/tree_gray06_mask.mat",
        "Assets/Resources/Data/Textures/giran_port_t/Materials/Giran_Port_T_alpha.mat",
        "Assets/Resources/Data/Textures/world_bridge_t/Materials/Innadrile_bridge12m.mat",
        "Assets/Resources/Data/Textures/world_bridge_t/Materials/Innadrile_bridge16m.mat",
    };

    [Test]
    public void Static_mesh_modulate2x_shader_uses_L2_linear_distance_fog()
    {
        Assert.IsTrue(File.Exists(StaticMeshShaderAsset), StaticMeshShaderAsset + " missing");
        string source = File.ReadAllText(StaticMeshShaderAsset);
        StringAssert.Contains("L2Modulate2XLighting.hlsl", source);
        StringAssert.Contains("L2_LinearFog", source);
        Shader shader = Shader.Find(StaticMeshShaderName);
        Assert.IsNotNull(shader, StaticMeshShaderName + " not registered");
        Assert.IsFalse(shader.name.Contains("Error", StringComparison.OrdinalIgnoreCase));
    }

    [Test]
    public void Committed_static_mesh_role_mats_use_fog_capable_shader_with_required_properties()
    {
        L2StaticMeshMaterialRole.ReloadForEditor();
        string committedTsv = Path.Combine(
            Application.streamingAssetsPath,
            L2StaticMeshMaterialRole.CommittedMatIndexRelative);
        Assert.IsTrue(File.Exists(committedTsv), committedTsv);

        Shader staticMeshShader = Shader.Find(StaticMeshShaderName);
        Assert.IsNotNull(staticMeshShader, StaticMeshShaderName + " missing");

        var failures = new List<string>();
        var missingAlbedoStaticMesh = new List<string>();
        int checkedStaticMeshShader = 0;
        foreach (string line in File.ReadAllLines(committedTsv))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("package\t", StringComparison.Ordinal))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length != 3)
            {
                Assert.Fail("unparseable committed-mat row: " + line);
            }

            string package = cells[0];
            string materialName = cells[1];
            string matPath = cells[2].Replace('\\', '/');
            if (!L2StaticMeshMaterialRole.TryGetRole(package, materialName, out string role))
            {
                failures.Add(matPath + ": no role row for " + package + "." + materialName);
                continue;
            }

            if (role != L2StaticMeshMaterialRole.RoleStaticMesh)
                continue;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                failures.Add(matPath + ": Material asset missing");
                continue;
            }

            if (mat.shader == null)
            {
                failures.Add(matPath + ": shader reference is null (broken GUID)");
                continue;
            }

            string shaderName = mat.shader.name;
            if (shaderName.Contains("Error", StringComparison.OrdinalIgnoreCase)
                || shaderName.StartsWith("Hidden/", StringComparison.Ordinal))
            {
                failures.Add(matPath + ": broken shader '" + shaderName + "'");
                continue;
            }

            if (string.Equals(shaderName, UrpLitShaderName, StringComparison.Ordinal))
            {
                failures.Add(matPath + ": still on URP Lit (#2526)");
                continue;
            }

            if (KnownSpeedTreeStaticMeshMatPaths.Contains(matPath))
            {
                if (shaderName.IndexOf("SpeedTree", StringComparison.OrdinalIgnoreCase) < 0)
                    failures.Add(matPath + ": expected documented SpeedTree remainder shader, got '" + shaderName + "'");
                continue;
            }

            if (!AllowedStaticMeshRoleShaderNames.Contains(shaderName))
            {
                failures.Add(matPath + ": shader '" + shaderName + "' not allowed for static_mesh role");
                continue;
            }

            if (!string.Equals(shaderName, StaticMeshShaderName, StringComparison.Ordinal))
                continue;

            checkedStaticMeshShader++;
            if (!ReferenceEquals(mat.shader, staticMeshShader)
                && !string.Equals(shaderName, StaticMeshShaderName, StringComparison.Ordinal))
            {
                failures.Add(matPath + ": unexpected StaticMeshModulate2X instance");
                continue;
            }

            if (!mat.HasProperty("_L2FloorMode"))
                failures.Add(matPath + ": missing _L2FloorMode on StaticMeshModulate2X");
            if (!mat.HasProperty("_BaseMap"))
                failures.Add(matPath + ": missing _BaseMap on StaticMeshModulate2X");

            Texture albedo = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
            if (albedo == null && mat.HasProperty("_MainTex"))
                albedo = mat.GetTexture("_MainTex");
            if (albedo == null)
            {
                if (KnownMissingAlbedoMatPaths.Contains(matPath))
                    missingAlbedoStaticMesh.Add(matPath);
                else
                    failures.Add(matPath + ": no albedo on _BaseMap or _MainTex");
            }
        }

        if (!KnownMissingAlbedoMatPaths.SetEquals(missingAlbedoStaticMesh))
        {
            var extra = new List<string>();
            foreach (string p in missingAlbedoStaticMesh)
                if (!KnownMissingAlbedoMatPaths.Contains(p))
                    extra.Add("unexpected missing albedo: " + p);
            var gone = new List<string>();
            foreach (string p in KnownMissingAlbedoMatPaths)
                if (!missingAlbedoStaticMesh.Contains(p))
                    gone.Add("known list stale (now has albedo?): " + p);
            failures.AddRange(extra);
            failures.AddRange(gone);
        }

        Assert.Greater(
            checkedStaticMeshShader,
            3000,
            "expected 3000+ static_mesh committed mats on " + StaticMeshShaderName
            + "; migration index may be stale");
        if (failures.Count > 0)
        {
            failures.Sort(StringComparer.Ordinal);
            int cap = Math.Min(failures.Count, 25);
            Assert.Fail(
                failures.Count + " committed static_mesh material problem(s); first " + cap + ":\n"
                + string.Join("\n", failures.GetRange(0, cap)));
        }
    }
}