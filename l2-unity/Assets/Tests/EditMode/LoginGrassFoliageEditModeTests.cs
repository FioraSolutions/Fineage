using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Login forest uses <see cref="LoginForestActors.json"/> StaticMeshActors (not TerrainInfo DecoLayers).
/// Materials on <c>L2/World/StaticMeshModulate2X</c> must keep that shader and take AlphaTest / Opacity
/// blend state from <see cref="L2Ue2MaterialApply.Apply"/> + <see cref="L2Ue2MaterialChain.Eval"/>.
/// </summary>
public sealed class LoginGrassFoliageEditModeTests
{
    const string Grass05Resource = "Data/Textures/field_deco_T/Materials/grass05_1";
    const string StaticMeshModulate2X = "L2/World/StaticMeshModulate2X";

    [Test]
    public void Grass05_1_on_static_mesh_modulate2x_gets_alpha_from_apply()
    {
        Assert.IsTrue(
            L2TwoSidedMaterials.TryGetChainProps(
                Resources.Load<Material>(Grass05Resource),
                out string name,
                out IReadOnlyDictionary<string, string> props),
            "grass05_1 must have UE2 props in ue2-props-index.tsv");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
        Shader modulate2X = Shader.Find(StaticMeshModulate2X);
        Assert.IsNotNull(modulate2X, StaticMeshModulate2X + " missing");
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

        try
        {
            L2Ue2MaterialApply.Apply(instance, eval, 0f, _ => null);
            Assert.AreEqual(StaticMeshModulate2X, instance.shader.name,
                id + ": static mesh path must not swap foliage shaders");
            Assert.AreEqual(1f, instance.GetFloat("_AlphaClip"), 1e-5f, id + ": D3D9 alpha test toggle");
            Assert.IsTrue(L2Ue2MaterialApply.TryGetAlphaClipThreshold(instance, out float cutoff),
                id + ": clip threshold on _Cutoff");
            Assert.AreEqual(eval.AlphaRef / 255f, cutoff, 1e-5f,
                id + ": AlphaRef/255 (retail AlphaRef=10)");
            Assert.AreEqual(L2Ue2MaterialApply.RenderQueueFor(eval), instance.renderQueue,
                id + ": queue from eval blend/alpha-test rule");
            Assert.AreEqual(L2Ue2MaterialApply.RenderTypeFor(eval), instance.GetTag("RenderType", false), id);
            Assert.AreEqual(eval.SrcBlend, Mathf.RoundToInt(instance.GetFloat("_SrcBlend")), id + ": SrcBlend");
            Assert.AreEqual(eval.DstBlend, Mathf.RoundToInt(instance.GetFloat("_DstBlend")), id + ": DstBlend");
            Assert.AreEqual(eval.ZWrite ? 1f : 0f, instance.GetFloat("_ZWrite"), 1e-5f, id + ": ZWrite");
        }
        finally
        {
            Object.DestroyImmediate(instance);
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
    public void Login_forest_actors_are_static_mesh_not_grass05_deco_layer()
    {
        string actorsPath = Path.Combine(Application.dataPath,
            "Resources/Data/Maps/l2_lobby/Meta/LoginForestActors.json");
        Assert.IsTrue(File.Exists(actorsPath), actorsPath);
        string json = File.ReadAllText(actorsPath);
        StringAssert.Contains("\"mesh\":", json);
        Assert.IsFalse(json.Contains("grass05", System.StringComparison.OrdinalIgnoreCase),
            "LoginForestActors.json has no grass05 mesh; login grass cards use other field_deco_S meshes");
        string t3d = File.ReadAllText(Path.Combine(Application.dataPath,
            "Resources/Data/Maps/l2_lobby/Meta/l2_lobby.t3d"));
        StringAssert.Contains("Class=StaticMeshActor", t3d);
        StringAssert.Contains("DecoLayers(", File.ReadAllText(Path.Combine(Application.dataPath,
            "Resources/Data/Maps/l2_lobby/Meta/TerrainInfo0.txt")));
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