using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Login lobby grass cards share the world deco-grass path: UE2 Shader props on
/// <c>field_deco_T</c> that match the deco grass card fingerprint route through
/// <see cref="L2Ue2MaterialApply.GrassShaderName"/>.
/// A StaticMeshModulate2X bake (grass05_1 was the login-forest outlier) draws opaque quads.
/// </summary>
public sealed class LoginGrassFoliageEditModeTests
{
    const string Grass05Resource = "Data/Textures/field_deco_T/Materials/grass05_1";

    [Test]
    public void Grass05_1_material_uses_L2Grass_cutout_after_apply()
    {
        Assert.IsTrue(
            L2TwoSidedMaterials.TryGetChainProps(
                Resources.Load<Material>(Grass05Resource),
                out string name,
                out string propsPackage,
                out IReadOnlyDictionary<string, string> props),
            "grass05_1 must have UE2 props in ue2-props-index.tsv");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
        Shader modulate2X = Shader.Find("L2/World/StaticMeshModulate2X");
        Assert.IsNotNull(modulate2X, "L2/World/StaticMeshModulate2X missing");
        var instance = new Material(modulate2X);
        Material committed = Resources.Load<Material>(Grass05Resource);
        Assert.IsNotNull(committed, "missing committed material " + Grass05Resource);
        Texture grassTex = committed.GetTexture("_BaseMap");
        if (grassTex == null)
            grassTex = committed.mainTexture;
        Assert.IsNotNull(grassTex, Grass05Resource + " must carry the grass05 diffuse");
        instance.name = "grass05_1";
        instance.SetTexture("_BaseMap", grassTex);
        instance.SetTexture("_MainTex", grassTex);
        string id = "material grass05_1 (field_deco_T/Shader/grass05_1.props.txt)";
        Assert.AreEqual(0, eval.Errors.Count, id + ": " + string.Join("; ", eval.Errors));
        Assert.IsTrue(eval.AlphaTest, id + ": retail AlphaTest");
        Assert.AreEqual(L2Ue2FoliageShaderRules.FieldDecoTexturePackage, propsPackage, id);
        Assert.IsTrue(L2Ue2MaterialApply.UsesGrassShader(eval, propsPackage), id + ": deco grass card props");
        Assert.IsTrue(L2Ue2FoliageShaderRules.IsDecoGrassCardProps(eval), id);

        try
        {
            L2Ue2MaterialApply.Apply(instance, eval, 0f, _ => null);
            Assert.AreEqual(L2Ue2MaterialApply.GrassShaderName, instance.shader.name,
                id + ": must not stay on L2/World/StaticMeshModulate2X");
            Assert.IsTrue(L2Ue2MaterialApply.TryGetAlphaClipThreshold(instance, out float cutoff),
                id + ": L2Grass exposes _AlphaThreshold");
            Assert.AreEqual(eval.AlphaRef / 255f, cutoff, 1e-5f,
                id + ": clip must be AlphaRef/255 (retail AlphaRef=10)");
            Assert.AreEqual(L2Ue2MaterialApply.RenderQueueFor(eval), instance.renderQueue,
                id + ": queue follows the same blend/alpha-test rule as the world path");
            Assert.AreEqual(L2Ue2MaterialApply.RenderTypeFor(eval), instance.GetTag("RenderType", false), id);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Login_vista_dump_actions_object_array_resolves_logon_warp_camera()
    {
        string json = System.IO.File.ReadAllText(System.IO.Path.Combine(
            Application.dataPath, "Resources/Data/Maps/l2_lobby/Meta/LoginVista.json"));
        L2LoginVistaFile file = L2LoginVistaPose.Parse(json);
        Assert.IsNotNull(file);
        Assert.IsTrue(file.actionsObjectArray,
            "Lobby.json SceneManager0 Logon_Warp Actions object_array must drive the camera");
        Assert.AreEqual("InterpolationPoint5", file.cameraActor);
        StringAssert.Contains("ActionWarp0", file.cameraReason);
    }

    [Test]
    public void Grass05_1_props_match_committed_field_deco_dump()
    {
        string propsPath = Path.Combine(Application.dataPath,
            "Resources/Data/Textures/field_deco_T/Shader/grass05_1.props.txt");
        Assert.IsTrue(File.Exists(propsPath), propsPath);
        string txt = File.ReadAllText(propsPath);
        StringAssert.Contains("Diffuse = Texture'Grass.grass05'", txt);
        StringAssert.Contains("AlphaTest = true", txt);
        StringAssert.Contains("AlphaRef = 10", txt);
    }
}