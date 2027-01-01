using System.Collections.Generic;
using System.Text.RegularExpressions;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3280 items 2, 3, 6, 7 (PR #3311 already covered items 1 and 5).</summary>
public sealed class Issue3280PlayModeConsoleRemainderEditModeTests
{
    const string SoulNBowComposite =
        "Assets/Resources/Data/Effects/soul_N_bow/soul_N_bow_composite.prefab";
    const string GiranStatueProps =
        "Assets/Resources/Data/Textures/Statues_t/Shader/Giran_CH_statue_deco01_a_spm.props.txt";
    const int TeleporterHumanNpcId = 30006;
    const int FighterGuildTeacherNpcId = 30009;
    const int YoungFoxKeltirNpcId = 20481;

    EditModeNpcMetaTablesBootstrap.SavedBindings _savedNpcMeta;

    [SetUp]
    public void SetUpNpcMeta()
    {
        _savedNpcMeta = EditModeNpcMetaTablesBootstrap.CaptureBindings();
        EditModeNpcMetaTablesBootstrap.BindFreshAndInitialize();
    }

    [TearDown]
    public void TearDownNpcMeta() =>
        EditModeNpcMetaTablesBootstrap.RestoreBindings(_savedNpcMeta);

    [Test]
    public void Npcgrp_inference_fills_spawn_textures_for_3280_teleporter_teacher_and_keltir()
    {
        AssertNpcMaterials(TeleporterHumanNpcId, "a_teleporter_FHuman_m00_t00_b00");
        AssertNpcMaterials(FighterGuildTeacherNpcId, "a_fighterguild_teacher_MHuman_m00_t00_b00");
        AssertNpcMaterials(YoungFoxKeltirNpcId, "keltir_t00");
    }

    static void AssertNpcMaterials(int npcId, string expectedTextureSubstring)
    {
        Assert.IsTrue(TablePacketServices.NpcGrps.Npcgrps.TryGetValue(npcId, out Npcgrp grp), "npcgrp " + npcId);
        Assert.IsNotNull(grp.Materials);
        Assert.Greater(grp.Materials.Length, 0);
        bool found = false;
        for (int i = 0; i < grp.Materials.Length; i++)
        {
            if (grp.Materials[i] != null && grp.Materials[i].IndexOf(expectedTextureSubstring, System.StringComparison.OrdinalIgnoreCase) >= 0)
                found = true;
        }
        Assert.IsTrue(found, "npc " + npcId + " materials missing " + expectedTextureSubstring);
    }

    [Test]
    public void QuestDirection_codec_uses_mobius_showRadar_zero_one_semantics()
    {
        var show = new QuestDirectionNetMsg { QuestId = 42, Show = true, X = 1, Y = 2, Z = 3 };
        var hide = new QuestDirectionNetMsg { QuestId = 0, Show = false, X = 0, Y = 0, Z = 0 };

        QuestDirectionNetMsg roundShow = NetCodec.DecodeQuestDirection(NetCodec.EncodeQuestDirection(show));
        Assert.IsTrue(roundShow.Show);
        Assert.AreEqual(42, roundShow.QuestId);
        Assert.AreEqual(1, roundShow.X);

        QuestDirectionNetMsg roundHide = NetCodec.DecodeQuestDirection(NetCodec.EncodeQuestDirection(hide));
        Assert.IsFalse(roundHide.Show);

        Assert.AreEqual(0, NetCodec.EncodeQuestDirection(show)[4]);
        Assert.AreEqual(1, NetCodec.EncodeQuestDirection(hide)[4]);
    }

    [Test]
    public void RadarControl_delete_wire_does_not_log_show_without_coordinates()
    {
        QuestTargetService.Reset();
        byte[] wire = NetCodec.EncodeQuestDirection(new QuestDirectionNetMsg
        {
            QuestId = 0,
            Show = false,
            X = 0,
            Y = 0,
            Z = 0,
        });
        QuestDirectionNetMsg msg = NetCodec.DecodeQuestDirection(wire);
        LogAssert.NoUnexpectedReceived();
        QuestTargetService.ApplyRadarControl(msg);
        LogAssert.NoUnexpectedReceived();
        Assert.AreEqual(0, QuestTargetService.ServerRadarTargets.Count);
    }

    [Test]
    public void Weapon_shot_composite_play_skips_skill_cast_visual_tag_requirement()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoulNBowComposite);
        Assert.IsNotNull(prefab, SoulNBowComposite);
        CompositeEffectV2 template = prefab.GetComponent<CompositeEffectV2>();
        Assert.IsNotNull(template);

        var attach = new GameObject("weapon-shot-attach-3280").transform;
        CompositeEffectV2 instance = Object.Instantiate(template, attach);
        try
        {
            instance.BindStandaloneWeaponShotPlayback();
            instance.Setup(ScriptableObject.CreateInstance<EffectParticle>(), new MagicCastData(), attach);
            LogAssert.NoUnexpectedReceived();
            instance.Play();
            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(attach.gameObject);
        }
    }

    [Test]
    public void Skill_cast_composite_without_tag_still_logs_missing_tag()
    {
        var go = new GameObject("cast-owned-3280");
        CompositeEffectV2 composite = go.AddComponent<CompositeEffectV2>();
        composite.AssignResolvedParts(new[]
        {
            new StationaryPart
            {
                name = "noop",
                prefab = null,
                spawnTiming = CompositePartSpawnTiming.Immediate,
            }
        });
        composite.Setup(ScriptableObject.CreateInstance<EffectParticle>(), new MagicCastData(), go.transform);
        var missingTagLog = new Regex("\\[SkillCastVisual\\] effect missing SkillCastVisualTag");
        LogAssert.Expect(LogType.Error, missingTagLog);
        composite.Play();
        Object.DestroyImmediate(go);
    }

    [Test]
    public void Giran_statue_static_mesh_role_honors_two_sided_after_chain_apply_not_speedtree_nocull_spam()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(System.IO.File.Exists(GiranStatueProps), GiranStatueProps);
        IReadOnlyDictionary<string, string> chainProps =
            L2TwoSidedMaterials.RequirePackageChainProps("Statues_t", "Giran_CH_statue_deco01_a_spm");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("Statues_t", "Giran_CH_statue_deco01_a_spm", chainProps);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        Assert.IsTrue(eval.TwoSided);

        Shader speedTree = Shader.Find("Universal Render Pipeline/Nature/SpeedTree8_PBRLit");
        Assert.IsNotNull(speedTree);
        Material mat = new Material(speedTree);
        try
        {
            L2Ue2MaterialApply.Apply(mat, eval, 0f, _ => null, "Statues_t");
            Assert.AreEqual(L2StaticMeshMaterialRole.StaticMeshShaderName, mat.shader.name);
            Assert.IsTrue(mat.HasProperty("_Cull"));
            LogAssert.NoUnexpectedReceived();
            Assert.IsTrue(L2TwoSidedMaterials.Apply(mat, eval.TwoSided, "Giran_CH_statue_deco01_a_spm"));
            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(mat);
        }
    }
}