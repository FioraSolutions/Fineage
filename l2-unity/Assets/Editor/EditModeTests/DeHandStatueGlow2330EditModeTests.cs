using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2330 Dark Elven Village (20_18): the central hand statue O_DE_Center_obj (StaticMeshActor402,
/// 11374,16847,-4832) glows in retail through four official Emitter actors placed on it:
/// Emitter1 (we_2dcd618531824d3f, MeshEmitter StaticMesh'Oren_DEV_S.DE_effect', PTDS_Brighten),
/// Emitter8 (we_45a2ccfc573b99a2), Emitter3 (we_24fbeabccd8d89fa, stars) and Emitter6 (we_e2680daa7c2684ca).
/// Their .uc were committed but no prefab existed, and DE_effect was never imported, so
/// OfficialWorldEmitterPlayback spawned nothing and the hand stayed plain dark stone.
/// </summary>
public sealed class DeHandStatueGlow2330EditModeTests
{
    const string World = "Assets/Resources/Data/Effects/world/";
    const string DeEffectMesh = "Assets/Resources/Data/StaticMeshes/LineageEffectsStaticmeshes/DE_effect.asset";

    static readonly Vector3 Statue = new Vector3(11374.0703f, 16846.7109f, -4832.1582f);

    static readonly Dictionary<string, string> StatueEmitters = new Dictionary<string, string>
    {
        { "Emitter1", "we_2dcd618531824d3f" },
        { "Emitter8", "we_45a2ccfc573b99a2" },
        { "Emitter3", "we_24fbeabccd8d89fa" },
        { "Emitter6", "we_e2680daa7c2684ca" },
    };

    [Test]
    public void Statue_emitters_are_placed_on_the_hand_and_have_generated_prefabs()
    {
        OfficialWorldEmitterTable.ClearForTests();
        OfficialWorldEmitterTable.Load();
        var rows = OfficialWorldEmitterTable.ForMap("20_18");
        Assert.IsNotNull(rows, "official-world-emitters table has no 20_18 rows");

        var seen = new HashSet<string>();
        foreach (OfficialWorldEmitterTable.Emitter row in rows)
        {
            string expected;
            if (!StatueEmitters.TryGetValue(row.name, out expected))
                continue;
            seen.Add(row.name);
            Assert.AreEqual(expected, row.prefabClass, "20_18 " + row.name + " prefab class");
            Vector3 l = new Vector3(row.location.x, row.location.y, row.location.z);
            Assert.Less(Vector2.Distance(new Vector2(l.x, l.y), new Vector2(Statue.x, Statue.y)), 60f,
                "20_18 " + row.name + " is not on the central hand statue");

            string prefabPath = World + expected + "/" + expected + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefab, "20_18 " + row.name + " (" + expected + ") world emitter prefab missing at " + prefabPath);
            Assert.IsNotNull(Resources.Load<GameObject>(row.ResourcesPath),
                "20_18 " + row.name + " prefab not loadable through Resources path " + row.ResourcesPath);
        }

        Assert.AreEqual(StatueEmitters.Count, seen.Count, "not all four statue emitters are in the official table");
    }

    [Test]
    public void Emitter1_renders_the_original_DE_effect_mesh_with_brighten_blend()
    {
        Mesh deEffect = AssetDatabase.LoadAssetAtPath<Mesh>(DeEffectMesh);
        Assert.IsNotNull(deEffect, "Oren_DEV_S.DE_effect mesh missing at " + DeEffectMesh);
        Assert.AreEqual(2, deEffect.subMeshCount, "DE_effect has 2 material slots in Oren_DEV_S (fx_m_t0050, fx_m_t0042)");

        string prefabPath = World + "we_2dcd618531824d3f/we_2dcd618531824d3f.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, "Emitter1 prefab missing at " + prefabPath);

        bool found = false;
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != deEffect)
                continue;
            found = true;
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            Assert.IsNotNull(mr, "DE_effect MeshFilter without MeshRenderer");
            Assert.AreEqual(2, mr.sharedMaterials.Length, "DE_effect renderer material slots");
            foreach (Material m in mr.sharedMaterials)
            {
                Assert.IsNotNull(m, "DE_effect renderer has an empty material slot");
                // PTDS_Brighten: Src=One (1), Dest=InvSrcColor (10).
                Assert.AreEqual(1f, m.GetFloat("_SrcBlend"), m.name + " _SrcBlend");
                Assert.AreEqual(10f, m.GetFloat("_DstBlend"), m.name + " _DstBlend");
                Assert.IsNotNull(m.mainTexture ?? (m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null),
                    m.name + " has no texture (original DE_effect skins fx_m_t0050 / fx_m_t0042)");
            }
        }
        Assert.IsTrue(found, "Emitter1 prefab does not use the DE_effect mesh");
    }
}
