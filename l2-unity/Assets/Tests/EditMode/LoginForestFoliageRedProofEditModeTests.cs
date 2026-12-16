using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Red-proof on <c>dev</c>: fails until StaticMeshModulate2X honors Apply blend/ZWrite properties (#2355).
/// </summary>
public sealed class LoginForestFoliageRedProofEditModeTests
{
    const string LoginForestGrassResource = "Data/StaticMeshes/field_deco_S/Materials/Aden_gardengrass006_1";
    const string StaticMeshModulate2X = "L2/World/StaticMeshModulate2X";

    [Test]
    public void Login_forest_Aden_gardengrass006_on_static_mesh_modulate2x_gets_blend_from_apply()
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
        Shader modulate2X = Shader.Find(StaticMeshModulate2X);
        Assert.IsNotNull(modulate2X, StaticMeshModulate2X + " missing");
        var instance = new Material(modulate2X);
        Texture grassTex = committed.GetTexture("_BaseMap");
        if (grassTex == null)
            grassTex = committed.mainTexture;
        Assert.IsNotNull(grassTex, LoginForestGrassResource + " must carry the garden grass diffuse");
        instance.name = shaderObjectName;
        instance.SetTexture("_BaseMap", grassTex);
        instance.SetTexture("_MainTex", grassTex);
        string id = "material Aden_gardengrass006_1 (field_deco_T/Shader/Aden_gardengrass006_1.props.txt)";
        Assert.AreEqual(0, eval.Errors.Count, id + ": " + string.Join("; ", eval.Errors));

        try
        {
            L2Ue2MaterialApply.Apply(instance, eval, 0f, _ => null);
            Assert.AreEqual(StaticMeshModulate2X, instance.shader.name, id);
            Assert.AreEqual(eval.SrcBlend, Mathf.RoundToInt(instance.GetFloat("_SrcBlend")), id + ": SrcBlend");
            Assert.AreEqual(eval.DstBlend, Mathf.RoundToInt(instance.GetFloat("_DstBlend")), id + ": DstBlend");
            Assert.AreEqual(eval.ZWrite ? 1f : 0f, instance.GetFloat("_ZWrite"), 1e-5f, id + ": ZWrite");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }
}
