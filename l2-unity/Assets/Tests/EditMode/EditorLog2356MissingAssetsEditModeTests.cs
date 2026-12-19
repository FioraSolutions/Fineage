using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Meshes and textures called out in Editor.log for #2356 must exist under Resources after
/// extraction/import — no stubs, no log-and-continue.
/// </summary>
public sealed class EditorLog2356MissingAssetsEditModeTests
{
    static string ResPath(string resourcesPathWithoutExtension) =>
        Path.Combine(Application.dataPath, "Resources", resourcesPathWithoutExtension);

    static void AssertResourcesFile(string resourcesPath, string extension)
    {
        string path = ResPath(resourcesPath) + extension;
        Assert.IsTrue(File.Exists(path), "expected asset at " + path);
    }

    [Test]
    public void Orc_dungeon_light_texture_Orc_Dgn_light002_exists()
    {
        AssertResourcesFile("Data/Textures/rhion_orc_dungeon_t/Orc_Dgn_light002", ".png");
    }

    [Test]
    public void Field_deco_static_mesh_Orc_decostone01_exists()
    {
        AssertResourcesFile("Data/StaticMeshes/field_deco_S/Orc_decostone01", ".fbx");
        AssertResourcesFile("Data/Textures/field_deco_T/Materials/orc_decostone001", ".mat");
    }

    [Test]
    public void Heroes_obelisk_darkelf_prop_exists()
    {
        AssertResourcesFile("Data/Animations/LineageNPCs/heroes_obelisk_darkelf_m00/Model/heroes_obelisk_darkelf_m00", ".fbx");
        AssertResourcesFile("Data/SysTextures/LineageNpcsTex/heroes_obelisk_darkelf_t00", ".png");
        AssertResourcesFile("Data/SysTextures/LineageNpcsTex/Materials/heroes_obelisk_darkelf_t00", ".mat");
        AssertResourcesFile("Data/Animations/LineageNPCs/heroes_obelisk_darkelf_m00/heroes_obelisk_darkelf_m00", ".prefab");
    }

    [Test]
    public void Npcgrp_interlude_collision_20139_uses_giant_bee_not_angel()
    {
        string grp = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Npcgrp_Classic.txt");
        Assert.IsTrue(File.Exists(grp));
        foreach (string line in File.ReadAllLines(grp))
        {
            if (line.Contains("npc_id=20139"))
            {
                StringAssert.Contains("giant_bee_m00", line);
                Assert.IsFalse(line.Contains("angel_m00"));
                return;
            }
        }
        Assert.Fail("npc_id=20139 not found in Npcgrp_Classic.txt");
    }

    [Test]
    public void Field_deco_Orc_decostone01_binds_textured_L2Grass_material()
    {
        GameObject prefab = Resources.Load<GameObject>("Data/StaticMeshes/field_deco_S/Orc_decostone01");
        Assert.IsNotNull(prefab, "Orc_decostone01.fbx failed to load from Resources");

        Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
        Assert.IsNotEmpty(renderers, "Orc_decostone01.fbx has no Renderer");

        bool checkedMaterial = false;
        foreach (Renderer renderer in renderers)
        {
            foreach (Material mat in renderer.sharedMaterials)
            {
                Assert.IsNotNull(mat, "Orc_decostone01 has null sharedMaterial");
                Assert.AreEqual("orc_decostone001_1", mat.name);
                Assert.IsNotNull(mat.shader, "orc_decostone001_1 has null shader");
                Assert.AreEqual("Shader Graphs/L2Grass", mat.shader.name,
                    "Orc_decostone01 must bind canonical Textures/field_deco_T/Materials/orc_decostone001_1.mat (L2Grass), not an untextured URP Lit stub");
                Texture baseMap = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                Assert.IsNotNull(baseMap, "orc_decostone001_1 _BaseMap texture is missing (renders flat white)");
                Assert.AreEqual("orc_decostone001", baseMap.name);
                Assert.IsTrue(mat.enableInstancing, "orc_decostone001_1 must have GPU instancing enabled for L2DecoInstancedRenderer");
                checkedMaterial = true;
            }
        }
        Assert.IsTrue(checkedMaterial, "Orc_decostone01 had no materials to validate");
    }

    [Test]
    public void Field_deco_S_local_Materials_has_no_untextured_stubs_shadowing_field_deco_T()
    {
        string localDir = Path.Combine(Application.dataPath, "Resources/Data/StaticMeshes/field_deco_S/Materials");
        string canonicalDir = Path.Combine(Application.dataPath, "Resources/Data/Textures/field_deco_T/Materials");
        Assert.IsTrue(Directory.Exists(localDir), "expected directory: " + localDir);
        Assert.IsTrue(Directory.Exists(canonicalDir), "expected directory: " + canonicalDir);

        foreach (string matFile in Directory.GetFiles(localDir, "*.mat"))
        {
            string fileName = Path.GetFileName(matFile);
            string canonicalMat = Path.Combine(canonicalDir, fileName);
            if (!File.Exists(canonicalMat))
                continue;

            string text = File.ReadAllText(matFile);
            bool baseMapNull = text.Contains("_BaseMap:\n        m_Texture: {fileID: 0}")
                || text.Contains("_BaseMap:\r\n        m_Texture: {fileID: 0}");
            bool mainTexNull = text.Contains("_MainTex:\n        m_Texture: {fileID: 0}")
                || text.Contains("_MainTex:\r\n        m_Texture: {fileID: 0}");
            Assert.IsFalse(baseMapNull && mainTexNull,
                "Untextured stub " + matFile + " shadows canonical textured material " + canonicalMat);
        }
    }
}
