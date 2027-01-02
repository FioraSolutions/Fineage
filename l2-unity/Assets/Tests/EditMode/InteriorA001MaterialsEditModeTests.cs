using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2613: StaticMesh materials in <c>Resources/Data/StaticMeshes/*/Materials/</c> must not remain
/// blank default URP Lit placeholders when their UE2 <c>*.props.txt</c> and diffuse textures exist
/// (including hyphenated UE2 names such as <c>interior_A_display04-1</c>).
/// </summary>
public sealed class InteriorA001MaterialsEditModeTests
{
    const string Map1722StaticMeshesPrefab = "Assets/Resources/Data/Maps/17_22/StaticMeshes.prefab";

    static readonly (string MatPath, string ExpectedTexName, bool ExpectedTwoSided)[] BoundStaticMeshMaterials =
    {
        ("Assets/Resources/Data/StaticMeshes/interior_A_s/Materials/z_A_display04-1.mat", "interior_A_display04-1", true),
        ("Assets/Resources/Data/StaticMeshes/interior_A_s/Materials/z_A_deco07-1.mat", "interior_A_deco07-1", true),
        ("Assets/Resources/Data/StaticMeshes/interior_A_s/Materials/z_A_deco09-1.mat", "interior_A_deco09-1", true),
        ("Assets/Resources/Data/StaticMeshes/interior_A_s/Materials/z_A_flag04-1.mat", "interior_A_flag04-1", true),
        ("Assets/Resources/Data/StaticMeshes/interior_A_s/Materials/z_A_paper04-1.mat", "interior_A_paper04-1", true),
        ("Assets/Resources/Data/StaticMeshes/interior_A_s/Materials/z_A_paper04-2.mat", "interior_A_paper04-2", true),
        ("Assets/Resources/Data/StaticMeshes/interior_A_s/Materials/z_deco20-1.mat", "interior_A_deco20-1", true),
        ("Assets/Resources/Data/StaticMeshes/Castle_Kent_s/Materials/GL_CA_king101_sh.mat", "GL_CA_king10-1", true),
        ("Assets/Resources/Data/StaticMeshes/Castle_Kent_s/Materials/GL_CA_king10_sh.mat", "GL_CA_king10-3", true),
        ("Assets/Resources/Data/StaticMeshes/Dion_NorthVillage_S/Materials/di_deco01_2sm.mat", "di_deco01", false),
        ("Assets/Resources/Data/StaticMeshes/Dion_NorthVillage_S/Materials/di_deco02_2sm.mat", "di_deco02", false),
        ("Assets/Resources/Data/StaticMeshes/Dion_NorthVillage_S/Materials/di_wood_deco_2sm.mat", "di_wood_deco", true),
        ("Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_roof_t.mat", "di_s_roof", true),
        ("Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_roofn_a.mat", "di_s_roofn", true),
        ("Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_sign1.mat", "di_s_sign1", false),
        ("Assets/Resources/Data/StaticMeshes/Gludio_Port_S/Materials/GL_P_tent_2s.mat", "gl_p_tent02", true),
        ("Assets/Resources/Data/StaticMeshes/Oren_Delf_altar/Materials/ded_altar_021_shader.mat", "ded_altar_t021", true),
        ("Assets/Resources/Data/StaticMeshes/Oren_Delf_altar/Materials/ded_altar_022_shader.mat", "ded_altar_t022", true),
        ("Assets/Resources/Data/StaticMeshes/speaking_magic_s/Materials/sp_m_seco04_shader.mat", "sp_m_deco04", true),
        ("Assets/Resources/Data/StaticMeshes/speaking_magic_s/Materials/sp_magicfframe01_shader.mat", "sp_magicframe01", true),
    };

    [Test]
    public void InteriorA001_InMap1722_All25MaterialSlotsHaveValidTextures()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Map1722StaticMeshesPrefab);
        Assert.IsNotNull(prefab, "Expected prefab at " + Map1722StaticMeshesPrefab);

        int foundCount = 0;
        foreach (var mr in prefab.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!string.Equals(mr.gameObject.name, "interior_A_s.interior_A_001", StringComparison.OrdinalIgnoreCase))
                continue;

            foundCount++;
            var mats = mr.sharedMaterials;
            Assert.AreEqual(25, mats.Length, "interior_A_001 must have 25 material slots.");
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                Assert.IsNotNull(m, $"interior_A_001 slot [{i}] material is null.");
                Texture baseMap = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                Texture mainTex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Assert.IsNotNull(baseMap, $"interior_A_001 slot [{i}] ({m.name}) has null _BaseMap.");
                Assert.IsNotNull(mainTex, $"interior_A_001 slot [{i}] ({m.name}) has null _MainTex.");
            }

            Assert.AreEqual("z_A_display04-1", mats[0].name);
            Assert.AreEqual("interior_A_display04-1", mats[0].GetTexture("_BaseMap").name);
        }

        Assert.Greater(foundCount, 0, "Expected at least one interior_A_s.interior_A_001 renderer in 17_22 StaticMeshes.prefab.");
    }

    [Test]
    public void FixedStaticMeshMaterials_HaveExpectedDiffuseTextureAndWhiteTint()
    {
        foreach (var (matPath, expectedTexName, expectedTwoSided) in BoundStaticMeshMaterials)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Assert.IsNotNull(m, "Missing material asset: " + matPath);

            Texture baseMap = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            Texture mainTex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            Assert.IsNotNull(baseMap, matPath + " has null _BaseMap.");
            Assert.IsNotNull(mainTex, matPath + " has null _MainTex.");
            Assert.AreEqual(expectedTexName, baseMap.name, matPath + " bound to unexpected _BaseMap.");
            Assert.AreEqual(expectedTexName, mainTex.name, matPath + " bound to unexpected _MainTex.");
            Assert.AreEqual(Color.white, m.GetColor("_BaseColor"), matPath + " _BaseColor should be white.");
            if (expectedTwoSided)
                Assert.AreEqual(0f, m.GetFloat("_Cull"), matPath + " should be two-sided (_Cull == 0).");
        }
    }

    [Test]
    public void Ue2ShaderProps_Analyze_ResolvesHyphenatedDiffuseTextureNames()
    {
        string texRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "Resources", "Data", "Textures"));
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.GetFiles(texRoot, "*.props.txt", SearchOption.AllDirectories))
            props[Path.GetFileName(f).Replace(".props.txt", "")] = f;

        var cases = new[]
        {
            ("z_A_display04-1", "interior_A_display04-1"),
            ("z_A_deco07-1", "interior_A_deco07-1"),
            ("z_A_deco09-1", "interior_A_deco09-1"),
            ("z_A_flag04-1", "interior_A_flag04-1"),
            ("z_A_paper04-1", "interior_A_paper04-1"),
            ("z_A_paper04-2", "interior_A_paper04-2"),
            ("z_deco20-1", "interior_A_deco20-1"),
            ("GL_CA_king101_sh", "GL_CA_king10-1"),
            ("GL_CA_king10_sh", "GL_CA_king10-3"),
        };

        foreach (var (matName, expectedDiffuse) in cases)
        {
            var info = L2Ue2ShaderProps.Analyze(matName, props);
            Assert.AreEqual(expectedDiffuse, info.resolvedDiffuseTexture,
                $"L2Ue2ShaderProps.Analyze failed to resolve hyphenated diffuse for {matName}.");
        }
    }
}
