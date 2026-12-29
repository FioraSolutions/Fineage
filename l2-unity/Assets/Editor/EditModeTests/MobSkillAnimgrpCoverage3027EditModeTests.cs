using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3027 PR2: every MobSkillAnimgrp row with seq_name maps to a retail clip or is listed in the gap report.</summary>
public sealed class MobSkillAnimgrpCoverage3027EditModeTests
{
    const string GapReportPath = "/tmp/mobskillanimgrp-coverage-gap-report-3027.tsv";

    EditModeNpcMetaTablesBootstrap.SavedBindings _npcMeta;

    [OneTimeSetUp]
    public void LoadTables()
    {
        _npcMeta = EditModeNpcMetaTablesBootstrap.CaptureBindings();
        EditModeNpcMetaTablesBootstrap.BindFreshAndInitialize();
        MobSkillAnimgrpTable.Instance.Initialize();
        AnimTweenTable.Instance.Initialize();
        InterludeSkeletalMeshAnimationTable.EnsureLoaded();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        InterludeAnimationClipResolver.ResetMissingLogForTests();
    }

    [OneTimeTearDown]
    public void TearDownTables() => EditModeNpcMetaTablesBootstrap.RestoreBindings(_npcMeta);

    [Test]
    public void Every_mobskillanimgrp_body_row_resolves_or_is_listed_as_missing_retail_clip()
    {
        LogAssert.ignoreFailingMessages = true;
        InterludeAnimationClipResolver.ResetMissingLogForTests();
        var gaps = new List<string>();
        var unmappedDespiteClip = new List<string>();
        int withSeq = 0;
        int mapped = 0;

        foreach (KeyValuePair<long, string> row in AllMobSkillSequences())
        {
            int npcId = (int)(row.Key >> 32);
            int skillId = (int)(row.Key & 0xffffffff);
            string seq = row.Value;
            if (string.IsNullOrWhiteSpace(seq))
                continue;
            withSeq++;

            if (!MobSkillAnimgrpSequenceCatalog.TryAnimatorStateName(seq, out string stateName))
            {
                unmappedDespiteClip.Add(npcId + "\t" + skillId + "\t" + seq + "\tno_animator_state_mapping");
                continue;
            }

            Npcgrp grp = TablePacketServices.NpcGrps.GetNpcgrp(npcId);
            if (grp == null || string.IsNullOrEmpty(grp.Mesh))
            {
                gaps.Add(npcId + "\t" + skillId + "\t" + seq + "\tmissing_npcgrp_mesh");
                continue;
            }

            string meshStem = MeshStem(grp.Mesh);
            string meshAnim = InterludeAnimationClipResolver.ResolveCreatureMeshAnimation(meshStem, null);
            if (string.IsNullOrEmpty(meshAnim))
            {
                gaps.Add(npcId + "\t" + skillId + "\t" + seq + "\tmissing_mesh_animation");
                continue;
            }

            AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureSkillSequence(
                meshStem, meshStem, meshAnim, seq, null);
            if (clip != null)
            {
                mapped++;
                continue;
            }

            gaps.Add(npcId + "\t" + skillId + "\t" + seq + "\t" + meshStem + "\t" + meshAnim + "\tclip_missing_in_shipped_retail");
        }

        WriteGapReport(gaps, withSeq, mapped, unmappedDespiteClip);

        if (unmappedDespiteClip.Count > 0)
        {
            Assert.Fail(
                "MobSkillAnimgrp rows with shipped clips that cannot be mapped (must fix shared resolver, not per-mob):\n"
                + string.Join("\n", unmappedDespiteClip));
        }

        float pct = withSeq == 0 ? 100f : 100f * mapped / withSeq;
        TestContext.WriteLine("MobSkillAnimgrp coverage: mapped=" + mapped + "/" + withSeq + " (" + pct.ToString("F1") + "%)");
        TestContext.WriteLine("Gap report: " + GapReportPath + " (" + gaps.Count + " rows)");
        LogAssert.ignoreFailingMessages = false;
    }

    static Dictionary<long, string> AllMobSkillSequences()
    {
        var field = typeof(MobSkillAnimgrpTable).GetField(
            "_sequences", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(field, "MobSkillAnimgrpTable._sequences");
        return (Dictionary<long, string>)field.GetValue(MobSkillAnimgrpTable.Instance);
    }

    static string MeshStem(string mesh)
    {
        int dot = mesh.LastIndexOf('.');
        if (dot > 0)
            mesh = mesh.Substring(dot + 1);
        int slash = Math.Max(mesh.LastIndexOf('/'), mesh.LastIndexOf('\\'));
        if (slash >= 0 && slash < mesh.Length - 1)
            mesh = mesh.Substring(slash + 1);
        return mesh.ToLowerInvariant();
    }

    static void WriteGapReport(
        List<string> gaps, int withSeq, int mapped, List<string> unmappedDespiteClip)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# MobSkillAnimgrp coverage gap report (#3027 PR2)");
        sb.AppendLine("# mapped\t" + mapped + "\twith_seq\t" + withSeq);
        sb.AppendLine("npc_id\tskill_id\tseq_name\tdetail");
        for (int i = 0; i < gaps.Count; i++)
            sb.AppendLine(gaps[i]);
        if (unmappedDespiteClip.Count > 0)
        {
            sb.AppendLine("# --- unmapped despite clip ---");
            for (int i = 0; i < unmappedDespiteClip.Count; i++)
                sb.AppendLine(unmappedDespiteClip[i]);
        }

        File.WriteAllText(GapReportPath, sb.ToString());
    }
}