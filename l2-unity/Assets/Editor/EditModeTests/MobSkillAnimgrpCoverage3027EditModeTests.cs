using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3027 PR2: MobSkillAnimgrp rows map to clips or match retail-proven expected gaps only.</summary>
public sealed class MobSkillAnimgrpCoverage3027EditModeTests
{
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
        MobSkillAnimgrpCoverage3027RetailEvidence.ResetCachesForTests();
        MobSkillAnimgrpCoverage3027RetailEvidence.EnsureRetailLoaded();
        InterludeAnimationClipResolver.ResetMissingLogForTests();
    }

    [OneTimeTearDown]
    public void TearDownTables()
    {
        EditModeNpcMetaTablesBootstrap.RestoreBindings(_npcMeta);
        MobSkillAnimgrpCoverage3027RetailEvidence.ResetCachesForTests();
    }

    [Test]
    public void Every_mobskillanimgrp_body_row_resolves_or_is_listed_as_missing_retail_clip()
    {
        bool previousIgnore = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
        InterludeAnimationClipResolver.ResetMissingLogForTests();

        var gapLines = new List<string>();
        var unmappedDespiteClip = new List<string>();
        var blocking = new List<string>();
        var provenAbsentActual = new HashSet<string>(StringComparer.Ordinal);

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

            if (!MobSkillAnimgrpSequenceCatalog.TryAnimatorStateName(seq, out _))
            {
                unmappedDespiteClip.Add(npcId + "\t" + skillId + "\t" + seq + "\tno_animator_state_mapping");
                continue;
            }

            Npcgrp grp = TablePacketServices.NpcGrps.GetNpcgrp(npcId);
            bool fineageNpcgrpMissing = grp == null || string.IsNullOrEmpty(grp.Mesh);
            string meshStem = null;
            string meshAnim = null;

            if (!fineageNpcgrpMissing)
            {
                meshStem = MeshStem(grp.Mesh);
                meshAnim = InterludeAnimationClipResolver.ResolveCreatureMeshAnimation(meshStem, null);
            }

            bool fineageMeshAnimMissing = !fineageNpcgrpMissing && string.IsNullOrEmpty(meshAnim);

            if (!fineageNpcgrpMissing && !fineageMeshAnimMissing)
            {
                AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureSkillSequence(
                    meshStem, meshStem, meshAnim, seq, null);
                if (clip != null)
                {
                    mapped++;
                    continue;
                }
            }

            MobSkillAnimgrpCoverage3027RetailEvidence.TryResolveAnimTweenSequence(
                meshAnim, seq, out string animTweenSeq);

            string gapKind = MobSkillAnimgrpCoverage3027RetailEvidence.ClassifyGap(
                npcId,
                skillId,
                seq,
                meshStem,
                meshAnim,
                animTweenSeq,
                fineageNpcgrpMissing,
                fineageMeshAnimMissing);

            string detail = BuildDetail(meshStem, meshAnim, animTweenSeq, fineageNpcgrpMissing);
            string line = npcId + "\t" + skillId + "\t" + seq + "\t" + gapKind + "\t" + detail;
            gapLines.Add(line);

            if (MobSkillAnimgrpCoverage3027RetailEvidence.IsProvenRetailAbsentKind(gapKind))
            {
                provenAbsentActual.Add(
                    MobSkillAnimgrpCoverage3027RetailEvidence.GapKey(npcId, skillId, seq, gapKind));
                continue;
            }

            if (gapKind == "fineage_resolver_failed" || gapKind == "retail_clip_imported_catalog_missing")
            {
                unmappedDespiteClip.Add(line);
                continue;
            }

            blocking.Add(line);
        }

        MobSkillAnimgrpCoverage3027RetailEvidence.WriteOptionalGapReport(
            gapLines, withSeq, mapped, unmappedDespiteClip);

        HashSet<string> expected = MobSkillAnimgrpCoverage3027RetailEvidence.LoadExpectedGapKeys();
        var staleExpected = expected.Where(k => !provenAbsentActual.Contains(k)).Take(20).ToList();
        var surpriseAbsent = provenAbsentActual.Where(k => !expected.Contains(k)).Take(20).ToList();

        if (unmappedDespiteClip.Count > 0)
        {
            Assert.Fail(
                "MobSkillAnimgrp: shipped clip/catalog mismatch (fix shared resolver or InterludeAnimResourceTake):\n"
                + string.Join("\n", unmappedDespiteClip.Take(40))
                + (unmappedDespiteClip.Count > 40 ? "\n... (" + unmappedDespiteClip.Count + " total)" : ""));
        }

        if (blocking.Count > 0)
        {
            var summary = new StringBuilder();
            summary.AppendLine(
                "MobSkillAnimgrp gaps not proven absent from retail Interlude UKX "
                + "(see docs/interlude-ref/animations/mobskillanimgrp-coverage-import-plan-3027.tsv):");
            var byKind = blocking.GroupBy(l => l.Split('\t')[3]).OrderByDescending(g => g.Count());
            foreach (var g in byKind)
                summary.AppendLine("  " + g.Key + "\t" + g.Count());
            summary.AppendLine("Examples:");
            for (int i = 0; i < Math.Min(25, blocking.Count); i++)
                summary.AppendLine(blocking[i]);
            Assert.Fail(summary.ToString());
        }

        if (staleExpected.Count > 0 || provenAbsentActual.Count != expected.Count)
        {
            Assert.Fail(
                "Expected-gap list stale: actual_proven="
                + provenAbsentActual.Count
                + " expected_file="
                + expected.Count
                + " missing_in_run="
                + staleExpected.Count
                + " surprise="
                + surpriseAbsent.Count
                + "\nRegenerate: python3 scripts/mobskillanimgrp-coverage-gap-audit.py --write-expected\n"
                + string.Join("\n", staleExpected.Concat(surpriseAbsent).Take(30)));
        }

        float pct = withSeq == 0 ? 100f : 100f * mapped / withSeq;
        TestContext.WriteLine(
            "MobSkillAnimgrp coverage: mapped=" + mapped + "/" + withSeq + " (" + pct.ToString("F1") + "%)"
            + " proven_retail_absent=" + provenAbsentActual.Count);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = previousIgnore;
        }
    }

    static Dictionary<long, string> AllMobSkillSequences()
    {
        var field = typeof(MobSkillAnimgrpTable).GetField(
            "_sequences", BindingFlags.Instance | BindingFlags.NonPublic);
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

    static string BuildDetail(string meshStem, string meshAnim, string animTweenSeq, bool fineageNpcgrpMissing)
    {
        if (fineageNpcgrpMissing)
            return "";
        var parts = new List<string>(3);
        if (!string.IsNullOrEmpty(meshStem))
            parts.Add(meshStem);
        if (!string.IsNullOrEmpty(meshAnim))
            parts.Add(meshAnim);
        if (!string.IsNullOrEmpty(animTweenSeq))
            parts.Add(animTweenSeq);
        return string.Join("\t", parts);
    }
}