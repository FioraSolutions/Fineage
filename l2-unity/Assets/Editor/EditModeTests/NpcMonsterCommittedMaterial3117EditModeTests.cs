using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3117 PR2 — committed LineageMonstersTex skin materials store retail _Cull and cutout.</summary>
public sealed class NpcMonsterCommittedMaterial3117EditModeTests
{
    const string FoxMat =
        "Assets/Resources/Data/SysTextures/LineageMonstersTex/Materials/fox_t00.mat";
    const string KeltirMat =
        "Assets/Resources/Data/SysTextures/LineageMonstersTex/Materials/keltir_t00.mat";
    const string WerewolfCutoutMat =
        "Assets/Resources/Data/SysTextures/LineageMonstersTex/Materials/werewolf_t01.mat";

    [Test]
    public void Fox_and_keltir_committed_materials_are_two_sided_cull_off()
    {
        AssertMaterialCull(FoxMat, L2TwoSidedMaterials.CullOff);
        AssertMaterialCull(KeltirMat, L2TwoSidedMaterials.CullOff);
    }

    [Test]
    public void Werewolf_t01_committed_material_is_actor_cutout_with_cull_off()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(WerewolfCutoutMat);
        Assert.IsNotNull(mat, WerewolfCutoutMat);
        Assert.AreEqual(L2ActorMaterialSetup.ActorShaderName, mat.shader.name);
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f);
        Assert.IsTrue(mat.IsKeywordEnabled("_ALPHATEST_ON"));
        Assert.Greater(mat.GetFloat("_AlphaClip"), 0.5f);
        Assert.Greater(mat.GetFloat("_Cutoff"), 0f);
    }

    static void AssertMaterialCull(string path, float expectedCull)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Assert.IsNotNull(mat, path);
        Assert.AreEqual(expectedCull, mat.GetFloat("_Cull"), 0.01f, path);
    }
}