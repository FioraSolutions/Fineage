using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2904: Hurricane cast FlowIn/FlowOut arc sprites use PTDU_Forward (UseDirectionAs=3 in UC), not camera billboards.
/// </summary>
public sealed class HurricaneOrientation2904EditModeTests
{
    const string PrFlowIn = "Assets/Resources/Data/Effects/el_twister_v1239/el_hurricane_pr/SpriteEmitter24.mat";
    const string TaFlowOut = "Assets/Resources/Data/Effects/el_twister_v1239/el_hurricane_ta/SpriteEmitter8.mat";
    const float PtduForward = 3f;

    static Material Load(string path)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Assert.IsNotNull(m, "missing material " + path);
        return m;
    }

    [Test]
    public void Cast_FlowIn_uses_PTDU_Forward()
    {
        Material m = Load(PrFlowIn);
        Assert.AreEqual(PtduForward, m.GetFloat("_OrientationMode"), 1e-4f, PrFlowIn);
    }

    [Test]
    public void Target_FlowOut_uses_PTDU_Forward()
    {
        Material m = Load(TaFlowOut);
        Assert.AreEqual(PtduForward, m.GetFloat("_OrientationMode"), 1e-4f, TaFlowOut);
    }

    [Test]
    public void Uc_parser_reads_UseDirectionAs_forward_on_hurricane_pr_FlowIn()
    {
        const string uc = "Assets/Resources/Data/Effects/el_twister_v1239/el_hurricane_pr.uc";
        Assert.IsTrue(L2EffectUcEmitterParser.TryParseFile(uc, out var emitters, out string err), err);
        UcEmitterDefinition flowIn = null;
        foreach (UcEmitterDefinition e in emitters)
        {
            if (e.ParticleSlotName == "FlowIn")
                flowIn = e;
        }

        Assert.IsNotNull(flowIn, "FlowIn emitter");
        Assert.AreEqual(
            "PTDU_Forward",
            L2EffectUcEmitterParser.NormalizeUseDirectionAs(flowIn.UseDirectionAs));
    }
}