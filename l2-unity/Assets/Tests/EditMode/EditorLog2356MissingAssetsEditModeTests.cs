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
}