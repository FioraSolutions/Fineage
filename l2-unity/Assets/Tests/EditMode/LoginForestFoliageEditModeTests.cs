using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Login forest uses <see cref="LoginForestActors.json"/> StaticMeshActors (not TerrainInfo DecoLayers).
/// Swaying field_deco grass (<c>bSwayObject=1</c>) uses <c>L2/World/TreeLeafModulate2X</c>; non-sway cards use
/// <see cref="L2StaticMeshMaterialRole.StaticMeshShaderName"/>.
/// </summary>
public sealed class LoginForestFoliageEditModeTests
{
    const string LoginForestGrassResource = "Data/StaticMeshes/field_deco_S/Materials/Aden_gardengrass006_1";
    const string TreeLeafModulate2X = "L2/World/TreeLeafModulate2X";
    const string StaticMeshModulate2X = "L2/World/StaticMeshModulate2X";

    [Test]
    public void Login_forest_Aden_gardengrass006_tree_leaf_gets_blend_from_apply()
    {
        Material committed = Resources.Load<Material>(LoginForestGrassResource);
        Assert.IsNotNull(committed, "missing committed material " + LoginForestGrassResource);
        string propsPath = Path.Combine(Application.dataPath,
            "Resources/Data/Textures/field_deco_T/Shader/Aden_gardengrass006_1.props.txt");
        Assert.IsTrue(File.Exists(propsPath), propsPath);
        const string shaderObjectName = "Aden_gardengrass006_1";
        var props = new Dictionary<string, string>(global::System.StringComparer.OrdinalIgnoreCase)
        {
            { shaderObjectName, File.ReadAllText(propsPath) },
        };
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(shaderObjectName, props);
        Shader leafShader = Shader.Find(TreeLeafModulate2X);
        Assert.IsNotNull(leafShader, TreeLeafModulate2X + " missing");
        var instance = new Material(leafShader);
        Texture grassTex = committed.GetTexture("_BaseMap");
        if (grassTex == null)
            grassTex = committed.mainTexture;
        Assert.IsNotNull(grassTex, LoginForestGrassResource + " must carry the garden grass diffuse");
        instance.name = "Aden_gardengrass006_1";
        instance.SetTexture("_BaseMap", grassTex);
        instance.SetTexture("_MainTex", grassTex);
        string id = "material Aden_gardengrass006_1 (field_deco_T/Shader/Aden_gardengrass006_1.props.txt)";
        Assert.AreEqual(0, eval.Errors.Count, id + ": " + string.Join("; ", eval.Errors));
        Assert.IsFalse(eval.AlphaTest, id + ": retail AlphaTest is false (opacity blend fern-style)");
        Assert.IsFalse(eval.ZWrite, id + ": retail ZWrite is false");

        try
        {
            L2Ue2MaterialApply.Apply(instance, eval, 0f, _ => null, "field_deco_T");
            Assert.AreEqual(TreeLeafModulate2X, instance.shader.name,
                id + ": sway login grass keeps TreeLeafModulate2X");
            Assert.AreEqual(L2Ue2MaterialApply.RenderQueueFor(eval), instance.renderQueue,
                id + ": queue from eval blend rule");
            Assert.AreEqual(L2Ue2MaterialApply.RenderTypeFor(eval), instance.GetTag("RenderType", false), id);
            Assert.AreEqual(eval.SrcBlend, Mathf.RoundToInt(instance.GetFloat("_SrcBlend")), id + ": SrcBlend");
            Assert.AreEqual(eval.DstBlend, Mathf.RoundToInt(instance.GetFloat("_DstBlend")), id + ": DstBlend");
            Assert.AreEqual(eval.ZWrite ? 1f : 0f, instance.GetFloat("_ZWrite"), 1e-5f, id + ": ZWrite");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Field_deco_non_sway_grass_keeps_static_mesh_modulate2x_after_apply()
    {
        string propsPath = Path.Combine(Application.dataPath,
            "Resources/Data/Textures/field_deco_T/Shader/Aden_gardengrass01_1.props.txt");
        Assert.IsTrue(File.Exists(propsPath), propsPath);
        const string shaderObjectName = "Aden_gardengrass01_1";
        var props = new Dictionary<string, string>(global::System.StringComparer.OrdinalIgnoreCase)
        {
            { shaderObjectName, File.ReadAllText(propsPath) },
        };
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(shaderObjectName, props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        Shader smShader = Shader.Find(StaticMeshModulate2X);
        Assert.IsNotNull(smShader, StaticMeshModulate2X + " missing");
        var material = new Material(smShader);
        try
        {
            L2Ue2MaterialApply.Apply(material, eval, 0f, _ => null, "field_deco_T");
            Assert.AreEqual(StaticMeshModulate2X, material.shader.name,
                "bSwayObject=0 field_deco keeps StaticMeshModulate2X");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(material);
        }
    }

    [Test]
    public void Login_vista_dump_actions_object_array_resolves_logon_warp_camera()
    {
        string json = File.ReadAllText(Path.Combine(
            Application.dataPath, "Resources/Data/Maps/l2_lobby/Meta/LoginVista.json"));
        L2LoginVistaFile file = L2LoginVistaPose.Parse(json);
        Assert.IsNotNull(file);
        Assert.IsTrue(file.actionsObjectArray,
            "Lobby.json SceneManager0 Logon_Warp Actions object_array must drive the camera");
        Assert.AreEqual("InterpolationPoint5", file.cameraActor);
        StringAssert.Contains("ActionWarp0", file.cameraReason);
    }

    [Test]
    public void Login_forest_actors_include_Aden_gardengrass006_static_mesh()
    {
        string actorsPath = Path.Combine(Application.dataPath,
            "Resources/Data/Maps/l2_lobby/Meta/LoginForestActors.json");
        Assert.IsTrue(File.Exists(actorsPath), actorsPath);
        string json = File.ReadAllText(actorsPath);
        StringAssert.Contains("Aden_gardengrass006", json,
            "login forest mesh field_deco_S.Aden_grass.Aden_gardengrass006");
        Assert.IsFalse(json.Contains("grass05", System.StringComparison.OrdinalIgnoreCase),
            "LoginForestActors.json has no grass05 mesh");
        string t3d = File.ReadAllText(Path.Combine(Application.dataPath,
            "Resources/Data/Maps/l2_lobby/Meta/l2_lobby.t3d"));
        StringAssert.Contains("Class=StaticMeshActor", t3d);
        StringAssert.Contains("DecoLayers(", File.ReadAllText(Path.Combine(Application.dataPath,
            "Resources/Data/Maps/l2_lobby/Meta/TerrainInfo0.txt")));
    }

    [Test]
    public void Aden_gardengrass006_1_props_match_committed_field_deco_dump()
    {
        string propsPath = Path.Combine(Application.dataPath,
            "Resources/Data/Textures/field_deco_T/Shader/Aden_gardengrass006_1.props.txt");
        Assert.IsTrue(File.Exists(propsPath), propsPath);
        string txt = File.ReadAllText(propsPath);
        StringAssert.Contains("Diffuse = Texture'field_deco_T.Aden_grass.Aden_gardengrass006'", txt);
        StringAssert.Contains("Opacity = Texture'field_deco_T.Aden_grass.Aden_gardengrass006'", txt);
        StringAssert.Contains("AlphaTest = false", txt);
        StringAssert.Contains("ZWrite = false", txt);
    }
}