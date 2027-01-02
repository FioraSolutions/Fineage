using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>Retail Interlude UKX / npcgrp evidence for #3027 MobSkillAnimgrp coverage gaps.</summary>
static class MobSkillAnimgrpCoverage3027RetailEvidence
{
    public const string ExpectedGapsRelativePath =
        "docs/interlude-ref/animations/mobskillanimgrp-coverage-expected-gaps-3027.tsv";

    public const string RetailNpcgrpRelativePath = "docs/interlude-ref/dats/npcgrp.tsv";

    static readonly HashSet<string> ProvenRetailAbsentKinds = new HashSet<string>(StringComparer.Ordinal)
    {
        "retail_mesh_animation_sequence_absent",
        "retail_animtween_and_ukx_absent",
        "retail_npcgrp_absent",
    };

    static readonly string[] CreaturePackages =
    {
        "LineageMonsters", "LineageMonsters2", "LineageMonsters3", "LineageNPCs", "LineageNPCs4",
    };

    static Dictionary<int, string> _retailNpcMesh;
    static HashSet<string> _retailMeshSeq;
    static HashSet<string> _expectedGapKeys;
    static bool _retailLoaded;
    static bool _expectedLoaded;

    public static bool IsProvenRetailAbsentKind(string gapKind) =>
        !string.IsNullOrEmpty(gapKind) && ProvenRetailAbsentKinds.Contains(gapKind);

    public static void ResetCachesForTests()
    {
        _retailLoaded = false;
        _expectedLoaded = false;
        _retailNpcMesh = null;
        _retailMeshSeq = null;
        _expectedGapKeys = null;
    }

    public static string GapKey(int npcId, int skillId, string seqName, string gapKind) =>
        npcId + "\0" + skillId + "\0" + seqName + "\0" + gapKind;

    /// <summary>Unity project folder (<c>l2-unity</c>), where <c>docs/interlude-ref</c> lives.</summary>
    public static string UnityProjectRootFromAssets() =>
        Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

    public static void EnsureRetailLoaded()
    {
        if (_retailLoaded)
            return;
        _retailLoaded = true;
        _retailNpcMesh = new Dictionary<int, string>();
        _retailMeshSeq = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string npcgrpPath = Path.Combine(UnityProjectRootFromAssets(), RetailNpcgrpRelativePath);
        if (File.Exists(npcgrpPath))
        {
            foreach (string line in File.ReadAllLines(npcgrpPath))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                    continue;
                string[] cols = line.Split('\t');
                if (cols.Length < 3)
                    continue;
                if (!int.TryParse(cols[0], out int npcId))
                    continue;
                _retailNpcMesh[npcId] = cols[2];
            }
        }

        string animSeqPath = Path.Combine(
            Application.streamingAssetsPath, "Data/Meta/AnimNotifies/anim-sequences.tsv");
        if (File.Exists(animSeqPath))
        {
            foreach (string line in File.ReadAllLines(animSeqPath))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("package", StringComparison.Ordinal))
                    continue;
                string[] cols = line.Split('\t');
                if (cols.Length < 3)
                    continue;
                string meshAnim = cols[1].Trim();
                string seq = cols[2].Trim();
                if (meshAnim.Length > 0 && seq.Length > 0)
                    _retailMeshSeq.Add(meshAnim + "\0" + seq);
            }
        }
    }

    public static bool RetailNpcExists(int npcId)
    {
        EnsureRetailLoaded();
        return _retailNpcMesh.ContainsKey(npcId);
    }

    public static bool RetailHasMeshAnimationSequence(string meshAnim, string animTweenSequence)
    {
        if (string.IsNullOrEmpty(meshAnim) || string.IsNullOrEmpty(animTweenSequence))
            return false;
        EnsureRetailLoaded();
        return _retailMeshSeq.Contains(meshAnim + "\0" + animTweenSequence);
    }

    public static HashSet<string> LoadExpectedGapKeys()
    {
        if (_expectedLoaded)
            return _expectedGapKeys;
        _expectedLoaded = true;
        _expectedGapKeys = new HashSet<string>(StringComparer.Ordinal);

        string path = Path.Combine(UnityProjectRootFromAssets(), ExpectedGapsRelativePath);
        if (!File.Exists(path))
            return _expectedGapKeys;

        foreach (string line in File.ReadAllLines(path))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length < 4)
                continue;
            if (!int.TryParse(cols[0], out int npcId) || !int.TryParse(cols[1], out int skillId))
                continue;
            string seq = cols[2].Trim();
            string kind = cols[3].Trim();
            if (seq.Length == 0 || kind.Length == 0)
                continue;
            _expectedGapKeys.Add(GapKey(npcId, skillId, seq, kind));
        }

        return _expectedGapKeys;
    }

    public static bool TryResolveAnimTweenSequence(string meshAnim, string mobSkillSeq, out string animTweenSequence)
    {
        animTweenSequence = null;
        if (!MobSkillAnimgrpSequenceCatalog.TryAnimTweenQuery(mobSkillSeq, out string query))
            return false;

        AnimTweenTable table = AnimTweenTable.Instance;
        if (table == null)
            return false;
        return table.TryResolveExactSequence(meshAnim, query, out animTweenSequence);
    }

    public static bool ShippedClipExists(string meshStem, string resourcesTake)
    {
        if (string.IsNullOrEmpty(meshStem) || string.IsNullOrEmpty(resourcesTake))
            return false;

        string animRoot = Path.Combine(Application.dataPath, "Resources/Data/Animations");
        string stemLower = meshStem.ToLowerInvariant();
        string takeLower = resourcesTake.ToLowerInvariant();

        for (int i = 0; i < CreaturePackages.Length; i++)
        {
            string folder = Path.Combine(animRoot, CreaturePackages[i], stemLower);
            if (!Directory.Exists(folder))
                continue;
            foreach (string animPath in Directory.EnumerateFiles(folder, "*.anim", SearchOption.AllDirectories))
            {
                string fileStem = Path.GetFileNameWithoutExtension(animPath);
                int ao = fileStem.IndexOf(".ao_", StringComparison.OrdinalIgnoreCase);
                if (ao < 0)
                    continue;
                string take = fileStem.Substring(ao + 4);
                if (string.Equals(take, resourcesTake, StringComparison.OrdinalIgnoreCase)
                    || takeLower.Length > 0 && take.ToLowerInvariant().Contains(takeLower))
                    return true;
            }
        }

        return false;
    }

    public static string ClassifyGap(
        int npcId,
        int skillId,
        string seqName,
        string meshStem,
        string meshAnim,
        string animTweenSequence,
        bool fineageNpcgrpMissing,
        bool fineageMeshAnimMissing)
    {
        if (fineageNpcgrpMissing)
            return RetailNpcExists(npcId) ? "fineage_missing_npcgrp" : "retail_npcgrp_absent";

        if (fineageMeshAnimMissing)
            return "fineage_missing_mesh_animation";

        bool retailSeq = RetailHasMeshAnimationSequence(meshAnim, animTweenSequence);
        bool hasAnimTween = !string.IsNullOrEmpty(animTweenSequence);

        if (!hasAnimTween)
        {
            string query = seqName;
            if (MobSkillAnimgrpSequenceCatalog.TryAnimTweenQuery(seqName, out string q))
                query = q;
            bool retailRaw = RetailHasMeshAnimationSequence(meshAnim, query);
            return retailRaw ? "retail_ukx_without_animtween_row" : "retail_animtween_and_ukx_absent";
        }

        bool hasCatalog = InterludeAnimResourceTakeTable.TryGetResourcesTakeNameForMesh(
            meshStem, meshAnim, animTweenSequence, out string take);
        bool hasClip = hasCatalog && ShippedClipExists(meshStem, take);

        if (retailSeq && hasClip && hasCatalog)
            return "fineage_resolver_failed";
        if (retailSeq && hasClip && !hasCatalog)
            return "retail_clip_imported_catalog_missing";
        if (retailSeq && !hasClip)
            return "retail_sequence_present_clip_not_imported";
        if (!retailSeq)
            return "retail_mesh_animation_sequence_absent";

        return "fineage_unknown_gap";
    }

    public static void WriteOptionalGapReport(
        IReadOnlyList<string> gapLines, int withSeq, int mapped, IReadOnlyList<string> extraFailures)
    {
        string flag = Environment.GetEnvironmentVariable("FINEAGE_WRITE_MOBSKILL_GAP_REPORT");
        if (!string.Equals(flag, "1", StringComparison.Ordinal) && !string.Equals(flag, "true", StringComparison.OrdinalIgnoreCase))
            return;

        string path = Path.Combine(
            Path.GetTempPath(),
            "mobskillanimgrp-coverage-gap-report-3027.tsv");
        var sb = new StringBuilder();
        sb.AppendLine("# MobSkillAnimgrp coverage gap report (#3027 PR2)");
        sb.AppendLine("# mapped\t" + mapped + "\twith_seq\t" + withSeq);
        sb.AppendLine("npc_id\tskill_id\tseq_name\tgap_kind\tdetail");
        for (int i = 0; i < gapLines.Count; i++)
            sb.AppendLine(gapLines[i]);
        if (extraFailures != null && extraFailures.Count > 0)
        {
            sb.AppendLine("# --- extra failures ---");
            for (int i = 0; i < extraFailures.Count; i++)
                sb.AppendLine(extraFailures[i]);
        }

        File.WriteAllText(path, sb.ToString());
    }
}