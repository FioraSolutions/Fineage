using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3117 — ActorModulate2X spawn skins honor retail TwoSided (Cull Off when unknown props).</summary>
public sealed class NpcSpawnActorMaterial3117EditModeTests
{
    const string FoxMat =
        "Assets/Resources/Data/SysTextures/LineageMonstersTex/Materials/fox_t00.mat";
    const string KeltirMat =
        "Assets/Resources/Data/SysTextures/LineageMonstersTex/Materials/keltir_t00.mat";

    [Test]
    public void BindSpawnActorCull_fox_prefab_texture_defaults_to_cull_off()
    {
        Material source = AssetDatabase.LoadAssetAtPath<Material>(FoxMat);
        Assert.IsNotNull(source);
        Material mat = new Material(source);
        mat.SetFloat("_Cull", L2TwoSidedMaterials.CullBack);
        L2ActorMaterialSetup.BindSpawnActorCull(mat);
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f,
            "Young fox/keltir shared mesh mats must draw both sides at spawn");
    }

    [Test]
    public void BindSpawnActorCull_keltir_committed_asset_is_cull_off()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(KeltirMat);
        Assert.IsNotNull(mat);
        L2ActorMaterialSetup.BindSpawnActorCull(mat);
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f);
    }
}