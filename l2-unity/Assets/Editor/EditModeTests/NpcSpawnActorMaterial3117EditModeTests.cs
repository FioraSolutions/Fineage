using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3117 — ActorModulate2X spawn skins honor retail TwoSided from props/plain-texture tables.</summary>
public sealed class NpcSpawnActorMaterial3117EditModeTests
{
    const string FoxMat =
        "Assets/Resources/Data/SysTextures/LineageMonstersTex/Materials/fox_t00.mat";
    const string KeltirMat =
        "Assets/Resources/Data/SysTextures/LineageMonstersTex/Materials/keltir_t00.mat";

    [Test]
    public void Spawn_two_sided_resolves_from_plain_texture_flags_table()
    {
        Assert.IsTrue(
            L2ActorMaterialSetup.TryResolveSpawnTwoSided(
                null, "LineageMonstersTex.fox_t00", out bool foxTwoSided));
        Assert.IsTrue(foxTwoSided);
        Assert.IsTrue(
            L2ActorMaterialSetup.TryResolveSpawnTwoSided(
                null, "LineageMonstersTex.keltir_t00", out bool keltirTwoSided));
        Assert.IsTrue(keltirTwoSided);
    }

    [Test]
    public void BindSpawnActorCull_fox_prefab_texture_applies_retail_cull_off()
    {
        Shader actor = Shader.Find("L2/World/ActorModulate2X");
        Assert.IsNotNull(actor);
        Material mat = new Material(actor);
        Assert.AreEqual(L2TwoSidedMaterials.CullBack, mat.GetFloat("_Cull"), 0.01f, "URP default cull");
        L2ActorMaterialSetup.BindSpawnActorCull(mat, "LineageMonstersTex.fox_t00");
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f);
    }

    [Test]
    public void BindSpawnActorCull_keltir_committed_asset_is_cull_off()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(KeltirMat);
        Assert.IsNotNull(mat);
        L2ActorMaterialSetup.BindSpawnActorCull(mat, "LineageMonstersTex.keltir_t00");
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f);
    }
}