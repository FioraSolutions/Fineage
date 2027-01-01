using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3119 — Elven Village bridge BSP deck mats (oren_hev_t) stay opaque two-sided.</summary>
public sealed class ElvenBridgeDeckMaterials3119EditModeTests
{
    const string DeckShaderMat =
        "Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_0002.mat";
    const string BspDeckMat =
        "Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_027.mat";
    const string BrushesMesh =
        "Assets/Resources/Data/Maps/21_19/Brushes_Mesh.asset";

    [Test]
    public void Committed_elf_vi_0002_is_opaque_two_sided_after_normalize()
    {
        Material source = AssetDatabase.LoadAssetAtPath<Material>(DeckShaderMat);
        Assert.IsNotNull(source);
        Material mat = new Material(source);
        L2ElvenBridgeDeckMaterials.NormalizeDeckMaterial(mat);
        Assert.AreEqual("Opaque", mat.GetTag("RenderType", true, ""));
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f);
        Assert.Less(mat.renderQueue, (int)UnityEngine.Rendering.RenderQueue.AlphaTest);
        Assert.AreEqual(0f, mat.GetFloat("_AlphaClip"), 0.01f);
        Assert.AreEqual(1f, mat.GetFloat("_SrcBlend"), 0.01f);
        Assert.AreEqual(0f, mat.GetFloat("_DstBlend"), 0.01f);
    }

    [Test]
    public void Committed_21_19_BSP_elf_vi_027_is_cull_off()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(BspDeckMat);
        Assert.IsNotNull(mat);
        L2ElvenBridgeDeckMaterials.NormalizeDeckMaterial(mat);
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f);
    }

    [Test]
    public void Shipped_21_19_BSP_mesh_exists_for_bridge_deck()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(BrushesMesh);
        Assert.IsNotNull(mesh);
        Assert.AreEqual("21_19_BSP", mesh.name);
        Assert.Greater(mesh.subMeshCount, 0);
    }
}