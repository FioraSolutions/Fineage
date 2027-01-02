using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Refs #3065: meta-derived StaticMesh props and bare-texture slot bind for Gl_CV_chim_deco.</summary>
public sealed class Issue3065StaticMeshPropsBareTextureEditModeTests
{
    const string GateFbx = "Assets/Resources/Data/StaticMeshes/GL_CV_S/GL_C_BS.fbx";
    const string GateMeshRef = "gl_cv_s.GL_C_BS";
    const string ChimDecoUe = "Gl_CV_T.Gl_CV_chim_deco";

    [Test]
    public void GL_C_BS_committed_props_exist_with_chim_deco_slot_21()
    {
        string props = L2StaticMeshActorMaterialSlots.ResolvePropsPath(GateFbx, GateMeshRef);
        Assert.IsTrue(props.Replace('\\', '/').Contains("/GL_CV_S/StaticMesh/GL_C_BS.props.txt"), props);
        var refs = L2StaticMeshActorMaterialSlots.ParseMaterialRefs(File.ReadAllText(props));
        Assert.Greater(refs.Count, 21);
        Assert.AreEqual(ChimDecoUe, refs[21]);
    }

    [Test]
    public void Bare_Gl_CV_chim_deco_passes_role_and_texture_index()
    {
        Assert.IsTrue(L2StaticMeshCommittedMatBinding.IsBareCommittedWorldTextureSlot("Gl_CV_chim_deco"));
        string texPath = TextureUtils.GetTexturePath(ChimDecoUe);
        Assert.IsFalse(string.IsNullOrEmpty(texPath));
        Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "..", texPath).Replace('\\', '/')),
            texPath);
    }

    [Test]
    public void Material_4_static_mesh_urp_fork_skips_matbinder_props_lookup()
    {
        const string matPath =
            "Assets/Resources/Data/StaticMeshes/SSQ_dungeon_S/Materials/material_4.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        Assert.IsNotNull(mat, matPath);
        Assert.IsTrue(L2StaticMeshCommittedMatBinding.IsStaticMeshesPackageUrpLitFork(mat));
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(
            L2StaticMeshCommittedMatBinding.ShouldSkipMatBinderUntexturedUrpFork(
                mat,
                "material_4",
                L2TwoSidedMaterials.Props));
    }
}