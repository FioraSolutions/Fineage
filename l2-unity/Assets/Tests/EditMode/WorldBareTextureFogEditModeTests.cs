using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2526: bare UE2 UTexture static-mesh materials must use StaticMeshModulate2X (L2 distance fog), not URP Lit.
/// </summary>
public sealed class WorldBareTextureFogEditModeTests
{
    const string OrcStone5Mat =
        "Assets/Resources/Data/Textures/field_deco_T/Materials/orcstone5.mat";
    const string StaticMeshModulate2X = "L2/World/StaticMeshModulate2X";

    [Test]
    public void Orcstone5_committed_mat_uses_static_mesh_modulate2x_not_urp_lit()
    {
        Assert.IsTrue(File.Exists(OrcStone5Mat), OrcStone5Mat + " missing");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(OrcStone5Mat);
        Assert.IsNotNull(material, OrcStone5Mat);
        Assert.IsNotNull(material.shader);
        Assert.AreEqual(StaticMeshModulate2X, material.shader.name);
        Assert.IsTrue(material.HasProperty("_L2FloorMode"));
        Assert.IsTrue(material.GetTexture("_BaseMap") != null);
    }

    [Test]
    public void Bare_texture_apply_assigns_static_mesh_shader_for_role_row()
    {
        L2StaticMeshMaterialRole.ReloadForEditor();
        Assert.IsTrue(
            L2StaticMeshMaterialRole.TryGetRole("field_deco_T", "orcstone5", out string role));
        Assert.AreEqual(L2StaticMeshMaterialRole.RoleStaticMesh, role);

        Shader staticMesh = Shader.Find(StaticMeshModulate2X);
        Assert.IsNotNull(staticMesh, StaticMeshModulate2X + " missing");
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        Texture rock = AssetDatabase.LoadAssetAtPath<Material>(OrcStone5Mat).GetTexture("_BaseMap");
        Assert.IsNotNull(rock);
        material.SetTexture("_BaseMap", rock);
        material.SetTexture("_MainTex", rock);
        try
        {
            L2Ue2MaterialApply.Apply(
                material,
                L2Ue2MaterialChain.BareTexture("orcstone5"),
                0f,
                _ => null,
                "field_deco_T");
            Assert.AreEqual(StaticMeshModulate2X, material.shader.name);
        }
        finally
        {
            Object.DestroyImmediate(material);
        }
    }
}