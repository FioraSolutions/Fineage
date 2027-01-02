using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// One skill-visual resolution for every cast.
/// skillgrp <c>desc</c> names the SkillVisualEffect (for example <c>skill.wh.1012</c>).
/// When that path is empty, the skill id's row in Animations/skill.usk is the visual.
/// When both are absent the original client plays ani_char and sound only.
/// </summary>
public sealed class SkillVisualCatalog
{
    public const string SourceDesc = "skillgrp.desc";
    public const string SourceUsk = "skill.usk";
    public const string SourceTable = "skill-visual-table";
    public const string TablePath = "StreamingAssets/Data/Meta/SkillVisual/skill-visual-table.txt";
    public const string TableSourcePath = "skill-effects-h5-map.csv (interlude-ref extract)";
    public const string SourceH5Placement = "LineageSkillEffect.u";
    public const string H5PlacementPath = "StreamingAssets/Data/Meta/SkillVisual/skill-effects-h5-placement.txt";
    public const string H5PlacementSourcePath = "skill-effects-h5-placement.tsv (interlude-ref extract)";

    // L2EffectEmitter class defaults of H5 LineageSkillEffect.u, read off the dump itself: a bool is serialized only
    // with the value opposite to its default. bSpawnOnTarget and bRelativeToCylinder are serialized only as 0, so their
    // default is true; bOnMultiTarget and bAbsolute only as 1, so their default is false. AttachOn, offset, ScaleSize and
    // SpawnDelay are value types whose UE2 default is 0.
    const int H5DefaultAttachOn = 0;
    const bool H5DefaultSpawnOnTarget = true;
    const bool H5DefaultRelativeToCylinder = true;
    /// <summary>NSkillProjectile preshot stem; versioned import folders use <c>s_u003_d_v&lt;visualId&gt;_composite</c> in effect-prefabs.txt (#3050 group B).</summary>
    public const string NSkillProjectileBareAssetKey = "s_u003_d";

    readonly HashSet<long> _referenceIdConflictLogged = new HashSet<long>();

    // Unreal object names are case-insensitive. The group token in skillgrp
    // (ph, wh, oa) is not the usk outer name (phenomenon, White, at); the
    // SkillVisualEffect object name is the last path segment and is unique.
    readonly Dictionary<int, Dictionary<int, string>> _descBySkillLevel =
        new Dictionary<int, Dictionary<int, string>>();
    readonly Dictionary<string, List<UskAction>> _byClass =
        new Dictionary<string, List<UskAction>>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, string> _classByObjectName =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<int, List<UskAction>> _bySkillId = new Dictionary<int, List<UskAction>>();
    readonly Dictionary<int, HashSet<string>> _classNamesBySkillId = new Dictionary<int, HashSet<string>>();
    readonly Dictionary<int, VisualTableRow> _table = new Dictionary<int, VisualTableRow>();
    readonly Dictionary<string, List<UskAction>> _h5ByClass =
        new Dictionary<string, List<UskAction>>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _h5Classes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, PlacementShotMotion> _placementShotByAsset =
        new Dictionary<string, PlacementShotMotion>(StringComparer.OrdinalIgnoreCase);

    struct PlacementShotMotion
    {
        public float FlyingTime;
        public float Speed;
        public float AccSpeed;
    }

    public int SkillCount => _descBySkillLevel.Count;

    public IEnumerable<int> SkillIds => _descBySkillLevel.Keys;

    /// <summary>
    /// True when Interlude data expects this skill to carry authored visuals (skillgrp desc path, or step-3 table
    /// binding visual/unresolved). Used to log when <see cref="SkillVisualResolution.Status"/> is None anyway.
    /// </summary>
    public bool ExpectsAuthoredVisual(int skillId)
    {
        VisualTableRow row;
        if (_table.TryGetValue(skillId, out row) && row.Binding != TableBindingNone)
            return true;

        Dictionary<int, string> levels;
        if (!_descBySkillLevel.TryGetValue(skillId, out levels))
            return false;

        foreach (KeyValuePair<int, string> kv in levels)
        {
            if (IsDescPath(kv.Value))
                return true;
        }

        return false;
    }

    public static bool TryParse(
        string skillgrpDescText,
        string uskText,
        string visualTableText,
        string h5PlacementText,
        out SkillVisualCatalog catalog,
        out string error)
    {
        catalog = null;
        error = null;
        if (string.IsNullOrEmpty(skillgrpDescText))
        {
            error = "skillgrp desc table is empty";
            return false;
        }

        if (string.IsNullOrEmpty(uskText))
        {
            error = "skill.usk table is empty";
            return false;
        }

        if (string.IsNullOrEmpty(visualTableText))
        {
            error = "skill visual table " + TablePath + " is empty";
            return false;
        }

        if (string.IsNullOrEmpty(h5PlacementText))
        {
            error = "H5 skill effect placement " + H5PlacementPath + " (from " + H5PlacementSourcePath + ") is empty";
            return false;
        }

        var parsed = new SkillVisualCatalog();
        if (!parsed.LoadDesc(skillgrpDescText, out error))
            return false;
        if (!parsed.LoadUsk(uskText, out error))
            return false;
        if (!parsed.LoadTable(visualTableText, out error))
            return false;
        if (!parsed.LoadH5Placement(h5PlacementText, out error))
            return false;
        parsed.OverlayH5ShotMotionFromPlacement();
        if (parsed._descBySkillLevel.Count == 0 || parsed._byClass.Count == 0)
        {
            error = "skill visual tables parsed no rows";
            return false;
        }

        catalog = parsed;
        return true;
    }

    public SkillVisualResolution Resolve(int skillId, int level, Func<string, bool> hasAsset)
    {
        return Resolve(skillId, level, hasAsset, null);
    }

    SkillVisualResolution Resolve(
        int skillId,
        int level,
        Func<string, bool> hasAsset,
        HashSet<int> visited)
    {
        var result = new SkillVisualResolution
        {
            SkillId = skillId,
            Level = level,
            Status = SkillVisualStatus.None
        };

        Dictionary<int, string> levels;
        if (!_descBySkillLevel.TryGetValue(skillId, out levels))
        {
            List<UskAction> orphan;
            HashSet<string> orphanNames;
            if (TrySingleUskSkill(skillId, out orphan, out orphanNames))
            {
                FillFromActions(result, SourceUsk, orphan[0].ClassName, orphan, hasAsset);
                return result;
            }

            if (orphanNames != null && orphanNames.Count > 1)
            {
                MarkAmbiguous(result, orphanNames);
                return result;
            }

            return ResolveFromTable(result, hasAsset);
        }

        string desc;
        if (!levels.TryGetValue(level, out desc))
        {
            result.Status = SkillVisualStatus.Missing;
            result.Source = SourceDesc;
            result.VisualKey = "skillgrp";
            result.MissingAssets.Add("skillgrp level=" + level.ToString(CultureInfo.InvariantCulture));
            return result;
        }

        if (IsDescPath(desc))
        {
            List<UskAction> rows;
            string className;
            if (!TryMatchDesc(desc, out className, out rows))
            {
                int followId;
                if (TryParseSkillIdRef(desc, out followId) && followId != skillId)
                    return FollowSkillDesc(skillId, level, desc, followId, hasAsset, visited);

                result.Status = SkillVisualStatus.Missing;
                result.Source = SourceDesc;
                result.VisualKey = desc;
                result.MissingAssets.Add(desc);
                return result;
            }

            FillFromActions(result, SourceDesc, className, rows, hasAsset);
            return result;
        }

        List<UskAction> own;
        HashSet<string> ownNames;
        if (TrySingleUskSkill(skillId, out own, out ownNames))
        {
            FillFromActions(result, SourceUsk, own[0].ClassName, own, hasAsset);
            return result;
        }

        if (ownNames != null && ownNames.Count > 1)
        {
            MarkAmbiguous(result, ownNames);
            return result;
        }

        return ResolveFromTable(result, hasAsset);
    }

    /// <summary>
    /// #2867: an unresolved table row whose H5 LineageSkillEffect.u effects are not all imported (Shadow Spark 1266 and
    /// Shadow Flare 1267 name l2_1159_skill with the H5-only s_u226_* classes) may reuse the Interlude skill.usk visual of
    /// the skill the H5 row references. The H5 row only says WHOSE visual the skill reuses; the effects and their
    /// placement come from that skill's Interlude skill.usk rows. The fallback applies only when the H5 result has a
    /// missing effect asset, the reference id is unambiguous (desc=&lt;id&gt; and l2_&lt;id&gt;_skill agree) and the referenced
    /// skill has exactly one Interlude skill.usk visual. Otherwise the H5 result is kept unchanged.
    /// </summary>
    SkillVisualResolution TryInterludeReferenceFallback(
        SkillVisualResolution h5Result,
        string source,
        List<UskAction> h5Rows,
        Func<string, bool> hasAsset)
    {
        bool h5MissingAsset = false;
        string visualClass = h5Rows.Count > 0 ? h5Rows[0].ClassName : null;
        for (int i = 0; i < h5Rows.Count; i++)
        {
            string key = ResolveCatalogAssetKey(h5Rows[i].AssetKey, source, visualClass, hasAsset);
            if (string.IsNullOrEmpty(key))
                continue;
            if (hasAsset == null || !hasAsset(key))
            {
                h5MissingAsset = true;
                break;
            }
        }

        if (!h5MissingAsset)
            return h5Result;

        int refId;
        bool conflict;
        if (!TryReferencedVisualSkillId(source, out refId, out conflict))
        {
            if (conflict)
                LogReferenceIdConflictOnce(h5Result.SkillId, h5Result.Level, source, "Interlude skill.usk fallback not used");

            return h5Result;
        }

        if (refId == h5Result.SkillId)
            return h5Result;

        SkillVisualResolution refVisual;
        if (TryResolveInterludeReferenceUsk(h5Result.SkillId, h5Result.Level, refId, hasAsset, out refVisual))
            return refVisual;

        return h5Result;
    }

    void LogReferenceIdConflictOnce(int skillId, int level, string source, string suffix)
    {
        long key = ((long)skillId << 32) | (uint)level;
        if (!_referenceIdConflictLogged.Add(key))
            return;

        Debug.LogError(
            "[SkillVisual] skill=" + skillId.ToString(CultureInfo.InvariantCulture) +
            " level=" + level.ToString(CultureInfo.InvariantCulture) +
            ": unresolved table row source '" + source +
            "' names different reference ids in desc=<id> and l2_<id>_skill; " + suffix);
    }

    /// <summary>
    /// When an unresolved table row points at <c>desc=&lt;refId&gt;</c> (retail
    /// <c>skill_visual_effect</c> / H5-map reference id), reuse the referenced skill's Interlude
    /// <c>skillgrp.desc</c> skill.usk visual when that path is <see cref="SkillVisualStatus.Ready"/>; otherwise try a
    /// single skill.usk visual on <paramref name="refId"/>.
    /// </summary>
    bool TryResolveInterludeReferenceUsk(
        int skillId,
        int level,
        int refId,
        Func<string, bool> hasAsset,
        out SkillVisualResolution result)
    {
        result = null;
        if (refId <= 0 || refId == skillId)
            return false;

        string refDesc = null;
        Dictionary<int, string> refLevels;
        if (_descBySkillLevel.TryGetValue(refId, out refLevels) && refLevels != null)
        {
            if (!refLevels.TryGetValue(level, out refDesc) || string.IsNullOrWhiteSpace(refDesc))
                refLevels.TryGetValue(1, out refDesc);
        }

        refDesc = (refDesc ?? string.Empty).Trim();
        if (refDesc.Length > 0)
        {
            List<UskAction> rows;
            string className;
            if (TryMatchDesc(refDesc, out className, out rows))
            {
                var descCandidate = new SkillVisualResolution
                {
                    SkillId = skillId,
                    Level = level,
                    Status = SkillVisualStatus.None
                };
                FillFromActions(descCandidate, SourceDesc, className, rows, hasAsset);
                descCandidate.ReferencedSkillId = refId;
                if (descCandidate.Status == SkillVisualStatus.Ready)
                {
                    result = descCandidate;
                    return true;
                }
            }
        }

        List<UskAction> refRows;
        HashSet<string> refNames;
        if (!TrySingleUskSkill(refId, out refRows, out refNames))
            return false;

        var uskCandidate = new SkillVisualResolution
        {
            SkillId = skillId,
            Level = level,
            Status = SkillVisualStatus.None
        };
        FillFromActions(uskCandidate, SourceUsk, refRows[0].ClassName, refRows, hasAsset);
        uskCandidate.ReferencedSkillId = refId;
        if (uskCandidate.Status == SkillVisualStatus.Ready)
        {
            result = uskCandidate;
            return true;
        }

        return false;
    }

    bool TryResolveInterludeReferenceUskFromTableSource(
        SkillVisualResolution request,
        string source,
        Func<string, bool> hasAsset,
        out SkillVisualResolution result)
    {
        result = null;
        int refId;
        bool conflict;
        if (!TryReferencedVisualSkillId(source, out refId, out conflict))
        {
            if (conflict)
                LogReferenceIdConflictOnce(
                    request.SkillId, request.Level, source, "Interlude skillgrp.desc fallback not used");

            return false;
        }

        return TryResolveInterludeReferenceUsk(request.SkillId, request.Level, refId, hasAsset, out result);
    }

    /// <summary>
    /// Reference id of an unresolved table row source, e.g. "Skillgrp.dat:desc=1159->LineageSkillEffect.u:l2_1159_skill".
    /// Both desc=&lt;id&gt; and the l2_&lt;id&gt;_skill class name are read; when both are present and disagree, conflict is true
    /// and no id is returned. When only one is present, that one is the reference.
    /// </summary>
    static bool TryReferencedVisualSkillId(string source, out int refId, out bool conflict)
    {
        refId = 0;
        conflict = false;
        if (string.IsNullOrEmpty(source))
            return false;

        int descId = 0;
        bool hasDesc = false;
        int d = source.IndexOf("desc=", StringComparison.OrdinalIgnoreCase);
        if (d >= 0)
        {
            int start = d + "desc=".Length;
            int end = start;
            while (end < source.Length && char.IsDigit(source[end]))
                end++;
            hasDesc = end > start &&
                int.TryParse(source.Substring(start, end - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out descId) &&
                descId > 0;
        }

        int classId = 0;
        bool hasClass = false;
        string cls = H5ClassOf(source);
        const string prefix = "l2_";
        const string suffix = "_skill";
        if (cls.Length > prefix.Length + suffix.Length &&
            cls.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
            cls.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
        {
            string mid = cls.Substring(prefix.Length, cls.Length - prefix.Length - suffix.Length);
            hasClass = int.TryParse(mid, NumberStyles.Integer, CultureInfo.InvariantCulture, out classId) && classId > 0;
        }

        if (hasDesc && hasClass && descId != classId)
        {
            conflict = true;
            return false;
        }

        if (hasDesc)
        {
            refId = descId;
            return true;
        }

        if (hasClass)
        {
            refId = classId;
            return true;
        }

        return false;
    }

    static bool TryVisualSkillIdFromClassName(string visualClassName, out int refId)
    {
        refId = 0;
        if (string.IsNullOrEmpty(visualClassName))
            return false;

        const string prefix = "l2_";
        const string suffix = "_skill";
        if (visualClassName.Length <= prefix.Length + suffix.Length ||
            !visualClassName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            !visualClassName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            return false;

        string mid = visualClassName.Substring(prefix.Length, visualClassName.Length - prefix.Length - suffix.Length);
        return int.TryParse(mid, NumberStyles.Integer, CultureInfo.InvariantCulture, out refId) && refId > 0;
    }

    /// <summary>
    /// effect-prefabs.txt indexes NSkillProjectile copies per H5 visual id (<c>s_u003_d_v56_composite</c>), not the bare
    /// effect-class stem <c>s_u003_d</c>. Map using the unresolved table source (desc=&lt;id&gt;/l2_&lt;id&gt;_skill) or the H5 class.
    /// </summary>
    internal static string ResolveCatalogAssetKey(
        string assetKey,
        string source,
        string visualClassName,
        Func<string, bool> hasAsset)
    {
        if (string.IsNullOrEmpty(assetKey) ||
            !string.Equals(assetKey, NSkillProjectileBareAssetKey, StringComparison.OrdinalIgnoreCase))
            return assetKey;

        if (hasAsset != null && hasAsset(assetKey))
            return assetKey;

        int refId;
        bool conflict;
        if (!TryReferencedVisualSkillId(source, out refId, out conflict))
        {
            if (conflict || !TryVisualSkillIdFromClassName(visualClassName, out refId))
                return assetKey;
        }

        string composite = NSkillProjectileBareAssetKey + "_v" +
            refId.ToString(CultureInfo.InvariantCulture) + "_composite";
        if (hasAsset != null && hasAsset(composite))
            return composite;

        return assetKey;
    }

    /// <summary>
    /// Step 3: empty skillgrp desc and no own skill.usk visual. The skill_id -> visual table (#2253, generated from
    /// docs/interlude-ref/skill-effects-h5-map.csv: H5 moved the IL native table into skillgrp desc) decides:
    /// none = H5 binds no visual either, the explicit None (ani_char and sound only); visual = the IL skill.usk visual
    /// with exactly that effect tree; unresolved = H5 binds effects that are not exactly one IL skill.usk visual, the
    /// explicit <see cref="SkillVisualStatus.Unresolved"/> (Source = skill-visual-table): the callers play ani_char and
    /// sound only, as before, but the result is distinct from None. A skill with no row throws naming the skill id and
    /// the table paths.
    /// </summary>
    SkillVisualResolution ResolveFromTable(SkillVisualResolution result, Func<string, bool> hasAsset)
    {
        VisualTableRow row;
        if (!_table.TryGetValue(result.SkillId, out row))
            throw new InvalidOperationException(
                "[SkillVisual] skill=" + result.SkillId.ToString(CultureInfo.InvariantCulture) +
                " level=" + result.Level.ToString(CultureInfo.InvariantCulture) +
                ": empty skillgrp desc, no skill.usk visual and no row in " + TablePath + " (from " + TableSourcePath + ")");

        if (row.Binding == TableBindingNone)
            return result;

        if (row.Binding == TableBindingVisual)
        {
            List<UskAction> rows;
            if (!_byClass.TryGetValue(row.VisualKey, out rows) || rows.Count == 0)
                throw new InvalidOperationException(
                    "[SkillVisual] skill=" + result.SkillId.ToString(CultureInfo.InvariantCulture) +
                    " visual=" + row.VisualKey + " from " + TablePath + " is not a skill.usk visual");
            FillFromActions(result, SourceTable, rows[0].ClassName, rows, hasAsset);
            return result;
        }

        if (row.Binding == TableBindingUnresolved)
        {
            // #2311: H5 binds effects that are not exactly one IL skill.usk visual (no IL visual with that tree, e.g.
            // 1/3/7/35/54, or several IL visuals placed differently). The placement (AttachOn, bSpawnOnTarget, offset,
            // ScaleSize, SpawnDelay) lives in the H5 LineageSkillEffect.u class the table row names, so the actions are
            // built from that class and go through the same FillFromActions as every IL visual.
            string h5Class = H5ClassOf(row.Source);
            List<UskAction> rows;
            if (h5Class.Length == 0 || !_h5Classes.Contains(h5Class) ||
                !_h5ByClass.TryGetValue(h5Class, out rows) || rows.Count == 0)
            {
                SkillVisualResolution refVisual;
                if (TryResolveInterludeReferenceUskFromTableSource(result, row.Source, hasAsset, out refVisual))
                    return refVisual;
                return MarkUnresolvedMissingH5Placement(result, row, h5Class);
            }
            FillFromActions(result, SourceH5Placement, h5Class, rows, hasAsset);
            return TryInterludeReferenceFallback(result, row.Source, rows, hasAsset);
        }

        throw new InvalidOperationException(
            "[SkillVisual] skill=" + result.SkillId.ToString(CultureInfo.InvariantCulture) +
            " binding '" + row.Binding + "' in " + TablePath + " is not none, visual or unresolved");
    }

    /// <summary>
    /// Skill-id rollup used by the catalog test. Missing wins over Ready.
    /// None only when every level has no desc path and no usk entry.
    /// </summary>
    public SkillVisualStatus Rollup(int skillId, Func<string, bool> hasAsset, List<string> missingRows)
    {
        Dictionary<int, string> levels;
        if (!_descBySkillLevel.TryGetValue(skillId, out levels) || levels.Count == 0)
        {
            SkillVisualResolution orphan = Resolve(skillId, 0, hasAsset);
            AppendMissingRows(orphan, missingRows);
            return orphan.Status;
        }

        var ordered = new List<int>(levels.Keys);
        ordered.Sort();
        bool anyReady = false;
        bool anyMissing = false;
        bool anyUnresolved = false;
        for (int i = 0; i < ordered.Count; i++)
        {
            SkillVisualResolution level = Resolve(skillId, ordered[i], hasAsset);
            if (level.Status == SkillVisualStatus.Ready)
                anyReady = true;
            else if (level.Status == SkillVisualStatus.Missing)
            {
                anyMissing = true;
                AppendMissingRows(level, missingRows);
            }
            else if (level.Status == SkillVisualStatus.Unresolved)
                anyUnresolved = true;
        }

        if (anyMissing)
            return SkillVisualStatus.Missing;
        if (anyReady)
            return SkillVisualStatus.Ready;
        if (anyUnresolved)
            return SkillVisualStatus.Unresolved;
        return SkillVisualStatus.None;
    }

    public static void AppendMissingRows(SkillVisualResolution resolution, List<string> rows)
    {
        if (resolution == null || rows == null || resolution.Status != SkillVisualStatus.Missing)
            return;

        for (int i = 0; i < resolution.MissingAssets.Count; i++)
        {
            rows.Add(
                resolution.SkillId.ToString(CultureInfo.InvariantCulture) + "\t" +
                resolution.Level.ToString(CultureInfo.InvariantCulture) + "\t" +
                (resolution.Source ?? string.Empty) + "\t" +
                (resolution.VisualKey ?? string.Empty) + "\t" +
                resolution.MissingAssets[i]);
        }
    }

    static SkillVisualResolution MarkUnresolvedMissingH5Placement(
        SkillVisualResolution result, VisualTableRow row, string h5Class)
    {
        result.Status = SkillVisualStatus.Unresolved;
        result.Source = SourceTable;
        result.VisualKey = h5Class.Length > 0 ? h5Class : row.Source;
        string classLabel = h5Class.Length == 0 ? "<no class>" : h5Class;
        result.MissingAssets.Add(
            "h5 class " + classLabel + " missing from " + H5PlacementPath +
            " (from " + H5PlacementSourcePath + ") unresolved row (" + row.Source + ")");
        return result;
    }

    static void MarkAmbiguous(SkillVisualResolution result, HashSet<string> names)
    {
        result.Status = SkillVisualStatus.Missing;
        result.Source = SourceUsk;
        result.VisualKey = "ambiguous";
        foreach (string name in names)
            result.MissingAssets.Add(name);
        result.MissingAssets.Sort(StringComparer.Ordinal);
    }

    void FillFromActions(
        SkillVisualResolution result,
        string source,
        string className,
        List<UskAction> rows,
        Func<string, bool> hasAsset)
    {
        result.Source = source;
        result.VisualKey = className;
        result.FlyingTime = rows[0].FlyingTime;
        for (int i = 0; i < rows.Count; i++)
        {
            UskAction flying = rows[i];
            if (!IsFlyingShotShape(flying) || flying.FlyingTime > 0f || flying.Speed > 0f)
                continue;
            result.MissingAssets.Add(
                "phase:shot missing field=FlyingTime effect=" + (flying.AssetKey ?? string.Empty));
        }

        bool projectile = false;
        for (int i = 0; i < rows.Count; i++)
        {
            if (IsProjectile(rows[i], result.FlyingTime))
            {
                projectile = true;
                break;
            }
        }

        for (int i = 0; i < rows.Count; i++)
        {
            UskAction row = rows[i];
            if (string.Equals(source, SourceH5Placement, StringComparison.Ordinal) && IsNonParticleH5Emitter(row))
                continue;

            string phaseError;
            if (!TryMapPhase(row, projectile, out CompositePartSpawnTiming timing, out SkillVisualPartKind kind, out phaseError))
            {
                result.MissingAssets.Add(phaseError + ":" + row.AssetKey);
                continue;
            }

            EffectAttachmentPoint attachment;
            bool follow;
            bool namedBone;
            string attachError;
            bool effectBoneAlias;
            if (!TryMapAttach(row, kind, projectile, out attachment, out follow, out namedBone, out effectBoneAlias, out attachError))
            {
                result.MissingAssets.Add(attachError + ":" + row.AssetKey);
                continue;
            }

            if (string.IsNullOrEmpty(row.EffectClass))
            {
                result.MissingAssets.Add(
                    "phase:" + (row.Phase ?? string.Empty) + " missing field=EffectClass");
                continue;
            }

            if (IsFlyingShotShape(row) && row.FlyingTime <= 0f && row.Speed <= 0f)
                continue;

            string catalogAssetKey = ResolveCatalogAssetKey(row.AssetKey, source, className, hasAsset);
            bool present = hasAsset != null && hasAsset(catalogAssetKey);
            if (!present)
                result.MissingAssets.Add(row.AssetKey);

            var action = new SkillVisualAction
            {
                Phase = row.Phase,
                EffectClass = row.EffectClass,
                AssetKey = catalogAssetKey,
                AttachOn = row.AttachOn,
                AttachName = row.AttachName,
                Bone = row.Bone,
                OnTarget = row.OnTarget,
                OnMultiTarget = row.OnMultiTarget,
                RelativeToCylinder = row.RelativeToCylinder,
                OffsetX = row.OffsetX,
                OffsetY = row.OffsetY,
                OffsetZ = row.OffsetZ,
                Delay = row.Delay,
                Absolute = row.Absolute,
                UseCharacterRotation = row.UseCharacterRotation,
                SizeScale = row.SizeScale,
                DrawScale = row.DrawScale,
                RotationPitch = row.RotationPitch,
                RotationYaw = row.RotationYaw,
                RotationRoll = row.RotationRoll,
                RotPerSecondPitch = row.RotPerSecondPitch,
                RotPerSecondYaw = row.RotPerSecondYaw,
                RotPerSecondRoll = row.RotPerSecondRoll,
                RotEmitter = row.RotEmitter,
                SelfRotation = row.SelfRotation,
                Directional = row.Directional,
                Speed = row.Speed,
                AccSpeed = row.AccSpeed,
                Kind = kind,
                Timing = timing,
                Attachment = attachment,
                Follow = follow,
                NamedBone = namedBone,
                EffectBoneAlias = effectBoneAlias,
                AssetPresent = present
            };
            if (action.Absolute && action.Delay > 0f)
                action.Timing = CompositePartSpawnTiming.Immediate;
            result.Actions.Add(action);
        }

        result.Status = result.MissingAssets.Count > 0
            ? SkillVisualStatus.Missing
            : SkillVisualStatus.Ready;
    }

    /// <summary>
    /// True when skill.usk has a shot that is a flying part (_fl / _pr / _fo, not on the target),
    /// whether or not FlyingTime was authored. NPC skill 4573 is not player skill 6.
    /// </summary>
    public bool HasOfficialFlyingPart(int skillId)
    {
        List<UskAction> rows;
        if (!_bySkillId.TryGetValue(skillId, out rows))
            return false;
        for (int i = 0; i < rows.Count; i++)
        {
            if (IsFlyingShotShape(rows[i]))
                return true;
        }

        return false;
    }

    static bool IsFlyingShotShape(UskAction row)
    {
        if (row == null || row.OnTarget)
            return false;
        if (!string.Equals(row.Phase, "shot", StringComparison.Ordinal))
            return false;
        return IsFlyingEffect(row);
    }

    /// <summary>
    /// A flying effect: H5 LineageSkillEffect.u rows carry effect_super from H5 LineageEffect.u, and a flying effect is an
    /// NSkillProjectile there (m_u000_c, m_u006_c fly without an _fl/_pr/_fo name). IL skill.usk rows have no super and
    /// keep the name rule, which matches NSkillProjectile on every IL shot.
    /// </summary>
    static bool IsFlyingEffect(UskAction row)
    {
        if (!string.IsNullOrEmpty(row.EffectSuper))
            return string.Equals(row.EffectSuper, "NSkillProjectile", StringComparison.OrdinalIgnoreCase);
        string key = row.AssetKey ?? string.Empty;
        return key.EndsWith("_fl", StringComparison.Ordinal) ||
               key.EndsWith("_pr", StringComparison.Ordinal) ||
               key.EndsWith("_fo", StringComparison.Ordinal);
    }

    static bool IsProjectile(UskAction row, float flyingTime)
    {
        if (row.OnTarget || !string.Equals(row.Phase, "shot", StringComparison.Ordinal))
            return false;

        if (!IsFlyingEffect(row))
            return false;

        return flyingTime > 0f || row.FlyingTime > 0f || row.Speed > 0f;
    }

    /// <summary>
    /// H5 L2EffectEmitter rows with no EffectClass are not always particle prefabs.
    /// <c>EtcEffect</c> (pawn light / etc.) and <c>bChangeHand</c> (weapon swap) are handled outside LineageEffect.
    /// Placeholder exports with no EffectClass, no <c>effect_super</c>, and no particle props (e.g. Frintezza's Melody
    /// <c>l2_5006_skill</c> casting row) are skipped the same way (#3050 group D).
    /// </summary>
    static bool IsNonParticleH5Emitter(UskAction row)
    {
        if (row == null || !string.IsNullOrEmpty(row.EffectClass))
            return false;
        if (row.EtcEffect != 0)
            return true;
        if (row.BChangeHand)
            return true;
        return string.IsNullOrEmpty(row.EffectSuper);
    }

    static bool TryMapPhase(
        UskAction row,
        bool hasProjectile,
        out CompositePartSpawnTiming timing,
        out SkillVisualPartKind kind,
        out string error)
    {
        timing = CompositePartSpawnTiming.Immediate;
        kind = SkillVisualPartKind.Stationary;
        error = null;
        string phase = row.Phase;
        if (phase == "casting" || phase == "cast" || phase == "channeling" || phase == "channel")
            return true;

        if (phase == "preshot")
        {
            timing = CompositePartSpawnTiming.OnAnimationShoot;
            return true;
        }

        if (phase == "shot")
        {
            timing = CompositePartSpawnTiming.OnAnimationShoot;
            if (IsProjectile(row, row.FlyingTime))
                kind = SkillVisualPartKind.Projectile;
            else if (row.OnTarget)
                return MapOnTargetImpactPhase(hasProjectile, out timing, out kind);

            return true;
        }

        if (phase == "union_target")
            return MapOnTargetImpactPhase(hasProjectile, out timing, out kind);

        if (phase == "explosion" || phase == "hit")
        {
            kind = SkillVisualPartKind.Impact;
            timing = hasProjectile
                ? CompositePartSpawnTiming.OnHitCollider
                : CompositePartSpawnTiming.OnHitTime;
            return true;
        }

        error = "phase:" + (phase ?? string.Empty);
        return false;
    }

    static bool MapOnTargetImpactPhase(
        bool hasProjectile,
        out CompositePartSpawnTiming timing,
        out SkillVisualPartKind kind)
    {
        kind = SkillVisualPartKind.Impact;
        timing = hasProjectile
            ? CompositePartSpawnTiming.OnHitCollider
            : CompositePartSpawnTiming.OnAnimationShoot;
        return true;
    }

    static bool TryMapAttach(
        UskAction row,
        SkillVisualPartKind kind,
        bool hasProjectile,
        out EffectAttachmentPoint attachment,
        out bool follow,
        out bool namedBone,
        out bool effectBoneAlias,
        out string error)
    {
        attachment = EffectAttachmentPoint.CasterRoot;
        follow = false;
        namedBone = false;
        effectBoneAlias = false;
        error = null;

        if (kind == SkillVisualPartKind.Impact && hasProjectile)
        {
            attachment = EffectAttachmentPoint.WorldHitPoint;
            follow = true;
            return true;
        }

        switch (row.AttachOn)
        {
            case 0:
                attachment = row.OnTarget ? EffectAttachmentPoint.TargetCenter : EffectAttachmentPoint.CasterRoot;
                follow = false;
                return true;
            case 1:
                attachment = EffectAttachmentPoint.CasterPosition;
                follow = false;
                return true;
            case 2:
                attachment = EffectAttachmentPoint.WeaponSocket;
                follow = true;
                return true;
            case 3:
                attachment = EffectAttachmentPoint.LeftWeaponSocket;
                follow = true;
                return true;
            case 7:
                namedBone = true;
                follow = true;
                attachment = row.OnTarget ? EffectAttachmentPoint.TargetCenter : EffectAttachmentPoint.CasterCenter;
                if (string.IsNullOrEmpty(row.Bone))
                {
                    error = "attach_on=" + row.AttachOn.ToString(CultureInfo.InvariantCulture) + " without bone";
                    return false;
                }

                return true;
            case 8:
                effectBoneAlias = true;
                follow = true;
                attachment = row.OnTarget ? EffectAttachmentPoint.TargetCenter : EffectAttachmentPoint.CasterCenter;
                if (string.IsNullOrEmpty(row.Bone))
                {
                    error = "attach_on=" + row.AttachOn.ToString(CultureInfo.InvariantCulture) + " without bone";
                    return false;
                }

                return true;
            case 9:
                attachment = SkillVisualAttachOnRules.ResolveAttachOnNineTrail(
                    row.Phase,
                    row.EffectClass,
                    row.OnTarget,
                    row.SkillId);
                follow = true;
                return true;
            case 101:
            case 102:
                namedBone = true;
                follow = true;
                attachment = row.OnTarget ? EffectAttachmentPoint.TargetCenter : EffectAttachmentPoint.CasterCenter;
                if (string.IsNullOrEmpty(row.Bone))
                {
                    error = "attach_on=" + row.AttachOn.ToString(CultureInfo.InvariantCulture) + " without bone";
                    return false;
                }

                return true;
            default:
                error = "attach_on=" + row.AttachOn.ToString(CultureInfo.InvariantCulture);
                return false;
        }
    }


    SkillVisualResolution FollowSkillDesc(
        int skillId,
        int level,
        string desc,
        int followId,
        Func<string, bool> hasAsset,
        HashSet<int> visited)
    {
        if (visited == null)
            visited = new HashSet<int>();
        if (!visited.Add(skillId) || visited.Contains(followId))
        {
            Debug.LogError(
                "[SkillVisual] skill=" + skillId.ToString(CultureInfo.InvariantCulture) +
                " desc=" + desc +
                " followed skill=" + followId.ToString(CultureInfo.InvariantCulture) +
                " cycle");
            var cycle = new SkillVisualResolution
            {
                SkillId = skillId,
                Level = level,
                Status = SkillVisualStatus.Missing,
                Source = SourceDesc,
                VisualKey = desc
            };
            cycle.MissingAssets.Add(
                desc + " followed skill=" + followId.ToString(CultureInfo.InvariantCulture) + " cycle");
            return cycle;
        }

        SkillVisualResolution followed = Resolve(
            followId,
            ChooseFollowLevel(followId, level),
            hasAsset,
            visited);
        followed.SkillId = skillId;
        followed.Level = level;
        if (followed.Status == SkillVisualStatus.Ready ||
            followed.Status == SkillVisualStatus.Missing)
        {
            if (followed.Status == SkillVisualStatus.Missing && followed.MissingAssets.Count == 0)
            {
                followed.Source = SourceDesc;
                followed.VisualKey = desc;
                followed.MissingAssets.Add(
                    desc + " followed skill=" + followId.ToString(CultureInfo.InvariantCulture));
            }

            return followed;
        }

        var missing = new SkillVisualResolution
        {
            SkillId = skillId,
            Level = level,
            Status = SkillVisualStatus.Missing,
            Source = SourceDesc,
            VisualKey = desc
        };
        missing.MissingAssets.Add(
            desc + " followed skill=" + followId.ToString(CultureInfo.InvariantCulture) +
            " empty desc");
        return missing;
    }

    int ChooseFollowLevel(int followId, int requested)
    {
        Dictionary<int, string> levels;
        if (!_descBySkillLevel.TryGetValue(followId, out levels) || levels.Count == 0)
            return requested;
        if (levels.ContainsKey(requested))
            return requested;
        var ordered = new List<int>(levels.Keys);
        ordered.Sort();
        return ordered[0];
    }

    static bool TryParseSkillIdRef(string desc, out int skillId)
    {
        skillId = 0;
        if (!IsDescPath(desc))
            return false;
        return int.TryParse(
            ObjectName(desc),
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out skillId) && skillId > 0;
    }

    bool TryMatchDesc(string desc, out string className, out List<UskAction> rows)
    {
        className = null;
        rows = null;
        List<UskAction> exact;
        if (_byClass.TryGetValue(desc, out exact) && exact.Count > 0)
        {
            className = exact[0].ClassName;
            rows = exact;
            return true;
        }

        string objectName = ObjectName(desc);
        string unique;
        if (string.IsNullOrEmpty(objectName) || !_classByObjectName.TryGetValue(objectName, out unique))
            return false;
        if (string.IsNullOrEmpty(unique))
            return false;
        if (!_byClass.TryGetValue(unique, out rows) || rows.Count == 0)
            return false;
        className = rows[0].ClassName;
        return true;
    }

    bool TrySingleUskSkill(int skillId, out List<UskAction> rows, out HashSet<string> names)
    {
        rows = null;
        names = null;
        if (!_classNamesBySkillId.TryGetValue(skillId, out names) || names.Count == 0)
            return false;
        if (names.Count != 1)
            return false;
        return _bySkillId.TryGetValue(skillId, out rows) && rows.Count > 0;
    }

    bool LoadDesc(string text, out string error)
    {
        error = null;
        string[] lines = text.Split('\n');
        bool header = false;
        int idCol = 0;
        int levelCol = 1;
        int descCol = 2;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#')
                continue;

            string[] cols = line.Split('\t');
            if (!header)
            {
                header = true;
                if (cols.Length > 0 &&
                    cols[0].IndexOf("skill_id", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    idCol = IndexOf(cols, "skill_id");
                    levelCol = IndexOf(cols, "level");
                    if (levelCol < 0)
                        levelCol = IndexOf(cols, "skill_level");
                    descCol = IndexOf(cols, "desc");
                    if (idCol < 0 || levelCol < 0 || descCol < 0)
                    {
                        error = "skillgrp desc header is missing skill_id, level, or desc";
                        return false;
                    }

                    continue;
                }
            }

            if (cols.Length <= descCol || cols.Length <= idCol || cols.Length <= levelCol)
                continue;

            int skillId;
            int level;
            if (!int.TryParse(cols[idCol].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out skillId) ||
                !int.TryParse(cols[levelCol].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out level))
            {
                continue;
            }

            Dictionary<int, string> levels;
            if (!_descBySkillLevel.TryGetValue(skillId, out levels))
            {
                levels = new Dictionary<int, string>();
                _descBySkillLevel[skillId] = levels;
            }

            levels[level] = cols[descCol].Trim();
        }

        return true;
    }

    bool LoadUsk(string text, out string error)
    {
        error = null;
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string probe = lines[i].TrimEnd('\r');
            if (probe.Length == 0 || probe[0] == '#')
                continue;
            string[] headerCols = probe.Split('\t');
            if (IndexOf(headerCols, "attach_on_raw") >= 0)
                return LoadPlacement(lines, out error);
            break;
        }

        bool header = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] cols = line.Split('\t');
            if (!header)
            {
                header = true;
                if (cols.Length > 0 && cols[0].IndexOf("skill_id", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
            }

            if (cols.Length < 5)
                continue;

            int skillId;
            if (!int.TryParse(cols[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out skillId))
                continue;

            string effect = cols[4].Trim();
            if (effect.Length == 0)
                continue;

            var row = new UskAction
            {
                SkillId = skillId,
                ClassName = cols[1].Trim(),
                FlyingTime = ParseFloat(cols, 2),
                Phase = cols[3].Trim().ToLowerInvariant(),
                EffectClass = effect,
                AssetKey = AssetKeyOf(effect),
                AttachOn = ParseInt(cols, 5),
                AttachName = Col(cols, 6),
                Bone = Col(cols, 7),
                OnTarget = ParseBool(cols, 8),
                OnMultiTarget = ParseBool(cols, 9),
                RelativeToCylinder = ParseBool(cols, 10),
                OffsetX = ParseFloat(cols, 11),
                OffsetY = ParseFloat(cols, 12),
                OffsetZ = ParseFloat(cols, 13),
                Delay = ParseFloat(cols, 14),
                Absolute = ParseBool(cols, 15)
            };

            List<UskAction> classRows;
            if (!_byClass.TryGetValue(row.ClassName, out classRows))
            {
                classRows = new List<UskAction>();
                _byClass[row.ClassName] = classRows;
            }

            classRows.Add(row);

            string objectName = ObjectName(row.ClassName);
            string previous;
            if (!_classByObjectName.TryGetValue(objectName, out previous))
                _classByObjectName[objectName] = row.ClassName;
            else if (!string.Equals(previous, row.ClassName, StringComparison.OrdinalIgnoreCase))
                _classByObjectName[objectName] = string.Empty;

            List<UskAction> skillRows;
            if (!_bySkillId.TryGetValue(skillId, out skillRows))
            {
                skillRows = new List<UskAction>();
                _bySkillId[skillId] = skillRows;
            }

            skillRows.Add(row);

            HashSet<string> names;
            if (!_classNamesBySkillId.TryGetValue(skillId, out names))
            {
                names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                _classNamesBySkillId[skillId] = names;
            }

            names.Add(row.ClassName);
        }

        return true;
    }

    bool LoadPlacement(string[] lines, out string error)
    {
        error = null;
        int skillIdCol = -1;
        int objectNameCol = -1;
        int visualKeyCol = -1;
        int flyingCol = -1;
        int phaseCol = -1;
        int effectCol = -1;
        int attachVisualCol = -1;
        int attachNameCol = -1;
        int boneCol = -1;
        int offsetXCol = -1;
        int offsetYCol = -1;
        int offsetZCol = -1;
        int delayCol = -1;
        int absoluteCol = -1;
        int multiCol = -1;
        int relCol = -1;
        int sizeScaleCol = -1;
        int onTargetCol = -1;
        int useRotCol = -1;
        int drawScaleCol = -1;
        int rotPCol = -1;
        int rotYCol = -1;
        int rotRCol = -1;
        int rpsPCol = -1;
        int rpsYCol = -1;
        int rpsRCol = -1;
        int rotEmitterCol = -1;
        int selfRotCol = -1;
        int directionalCol = -1;
        int speedCol = -1;
        int accSpeedCol = -1;
        bool header = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] cols = line.Split('\t');
            if (!header)
            {
                header = true;
                if (!RequireColumn(cols, "skill_id", out skillIdCol, ref error) ||
                    !RequireColumn(cols, "object_name", out objectNameCol, ref error) ||
                    !RequireColumn(cols, "visual_key", out visualKeyCol, ref error) ||
                    !RequireColumn(cols, "flying_time", out flyingCol, ref error) ||
                    !RequireColumn(cols, "phase", out phaseCol, ref error) ||
                    !RequireColumn(cols, "effect_class", out effectCol, ref error) ||
                    !RequireColumn(cols, "attach_on_visual", out attachVisualCol, ref error) ||
                    !RequireColumn(cols, "attach_on_visual_name", out attachNameCol, ref error) ||
                    !RequireColumn(cols, "attach_bone_name", out boneCol, ref error) ||
                    !RequireColumn(cols, "offset_x", out offsetXCol, ref error) ||
                    !RequireColumn(cols, "offset_y", out offsetYCol, ref error) ||
                    !RequireColumn(cols, "offset_z", out offsetZCol, ref error) ||
                    !RequireColumn(cols, "spawn_delay", out delayCol, ref error) ||
                    !RequireColumn(cols, "b_absolute", out absoluteCol, ref error) ||
                    !RequireColumn(cols, "b_on_multi_target", out multiCol, ref error) ||
                    !RequireColumn(cols, "b_relative_to_cylinder", out relCol, ref error) ||
                    !RequireColumn(cols, "b_size_scale", out sizeScaleCol, ref error) ||
                    !RequireColumn(cols, "b_spawn_on_target", out onTargetCol, ref error) ||
                    !RequireColumn(cols, "b_use_character_rotation", out useRotCol, ref error) ||
                    !RequireColumn(cols, "draw_scale", out drawScaleCol, ref error) ||
                    !RequireColumn(cols, "rotation_pitch", out rotPCol, ref error) ||
                    !RequireColumn(cols, "rotation_yaw", out rotYCol, ref error) ||
                    !RequireColumn(cols, "rotation_roll", out rotRCol, ref error) ||
                    !RequireColumn(cols, "rot_per_second_pitch", out rpsPCol, ref error) ||
                    !RequireColumn(cols, "rot_per_second_yaw", out rpsYCol, ref error) ||
                    !RequireColumn(cols, "rot_per_second_roll", out rpsRCol, ref error) ||
                    !RequireColumn(cols, "b_rot_emitter", out rotEmitterCol, ref error) ||
                    !RequireColumn(cols, "b_self_rotation", out selfRotCol, ref error) ||
                    !RequireColumn(cols, "b_directional", out directionalCol, ref error) ||
                    !RequireColumn(cols, "speed", out speedCol, ref error) ||
                    !RequireColumn(cols, "acc_speed", out accSpeedCol, ref error))
                {
                    return false;
                }

                continue;
            }

            int skillId;
            if (!int.TryParse(Col(cols, skillIdCol), NumberStyles.Integer, CultureInfo.InvariantCulture, out skillId))
                continue;

            string visualKey = Col(cols, visualKeyCol);
            if (visualKey.Length == 0)
                continue;

            string effect = Col(cols, effectCol);
            string objectName = Col(cols, objectNameCol);
            var row = new UskAction
            {
                SkillId = skillId,
                ClassName = visualKey,
                FlyingTime = ParseFloat(cols, flyingCol),
                Phase = Col(cols, phaseCol).ToLowerInvariant(),
                EffectClass = effect,
                AssetKey = AssetKeyOf(effect),
                AttachOn = ParseInt(cols, attachVisualCol),
                AttachName = Col(cols, attachNameCol),
                Bone = Col(cols, boneCol),
                OnTarget = ParseBool(cols, onTargetCol),
                OnMultiTarget = ParseBool(cols, multiCol),
                RelativeToCylinder = ParseBool(cols, relCol),
                OffsetX = ParseFloat(cols, offsetXCol),
                OffsetY = ParseFloat(cols, offsetYCol),
                OffsetZ = ParseFloat(cols, offsetZCol),
                Delay = ParseFloat(cols, delayCol),
                Absolute = ParseBool(cols, absoluteCol),
                UseCharacterRotation = ParseBool(cols, useRotCol),
                SizeScale = ParseBool(cols, sizeScaleCol),
                DrawScale = ParseFloat(cols, drawScaleCol),
                RotationPitch = ParseFloat(cols, rotPCol),
                RotationYaw = ParseFloat(cols, rotYCol),
                RotationRoll = ParseFloat(cols, rotRCol),
                RotPerSecondPitch = ParseFloat(cols, rpsPCol),
                RotPerSecondYaw = ParseFloat(cols, rpsYCol),
                RotPerSecondRoll = ParseFloat(cols, rpsRCol),
                RotEmitter = ParseBool(cols, rotEmitterCol),
                SelfRotation = ParseBool(cols, selfRotCol),
                Directional = ParseBool(cols, directionalCol),
                Speed = ParseFloat(cols, speedCol),
                AccSpeed = ParseFloat(cols, accSpeedCol),
            };

            List<UskAction> classRows;
            if (!_byClass.TryGetValue(row.ClassName, out classRows))
            {
                classRows = new List<UskAction>();
                _byClass[row.ClassName] = classRows;
            }

            classRows.Add(row);
            RecordPlacementShotMotion(row);

            string previous;
            if (!_classByObjectName.TryGetValue(objectName, out previous))
                _classByObjectName[objectName] = row.ClassName;
            else if (!string.Equals(previous, row.ClassName, StringComparison.OrdinalIgnoreCase))
                _classByObjectName[objectName] = string.Empty;

            // Variant object names (1012_sec) stay resolvable by visual_key / object
            // name but must not make the skill-id usk fallback ambiguous.
            if (objectName != skillId.ToString(CultureInfo.InvariantCulture))
                continue;

            List<UskAction> skillRows;
            if (!_bySkillId.TryGetValue(skillId, out skillRows))
            {
                skillRows = new List<UskAction>();
                _bySkillId[skillId] = skillRows;
            }

            skillRows.Add(row);

            HashSet<string> names;
            if (!_classNamesBySkillId.TryGetValue(skillId, out names))
            {
                names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                _classNamesBySkillId[skillId] = names;
            }

            names.Add(row.ClassName);
        }

        return true;
    }

    static bool RequireColumn(string[] header, string name, out int index, ref string error)
    {
        index = IndexOf(header, name);
        if (index >= 0)
            return true;
        error = "skill-effect-placement header is missing " + name;
        return false;
    }

    static bool IsDescPath(string desc)
    {
        return !string.IsNullOrEmpty(desc) &&
               desc.StartsWith("skill.", StringComparison.OrdinalIgnoreCase);
    }

    static string ObjectName(string path)
    {
        if (string.IsNullOrEmpty(path))
            return string.Empty;
        int slash = path.LastIndexOf('.');
        return slash >= 0 && slash + 1 < path.Length ? path.Substring(slash + 1) : path;
    }

    static string AssetKeyOf(string effectClass)
    {
        return ObjectName(effectClass).ToLowerInvariant();
    }

    static int IndexOf(string[] cols, string name)
    {
        for (int i = 0; i < cols.Length; i++)
        {
            if (string.Equals(cols[i].Trim(), name, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    static string Col(string[] cols, int index)
    {
        return index >= 0 && index < cols.Length ? cols[index].Trim() : string.Empty;
    }

    static int ParseInt(string[] cols, int index)
    {
        int value;
        if (index < cols.Length &&
            int.TryParse(cols[index].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
        {
            return value;
        }

        return 0;
    }

    static float ParseFloat(string[] cols, int index)
    {
        float value;
        if (index < cols.Length &&
            float.TryParse(cols[index].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return value;
        }

        return 0f;
    }

    static bool ParseBool(string[] cols, int index)
    {
        if (index >= cols.Length)
            return false;
        string text = cols[index].Trim();
        return text == "1" || string.Equals(text, "true", StringComparison.OrdinalIgnoreCase);
    }

    static string H5ClassOf(string source)
    {
        if (string.IsNullOrEmpty(source))
            return string.Empty;
        int arrow = source.LastIndexOf(':');
        return arrow >= 0 ? source.Substring(arrow + 1).Trim() : source.Trim();
    }

    /// <summary>
    /// H5 LineageSkillEffect.u placement dump (#2311). One row per L2EffectEmitter; a class without emitters has one row
    /// with an empty phase. An empty cell is a property the object does not serialize, so it holds the class default.
    /// </summary>
    void RecordPlacementShotMotion(UskAction row)
    {
        if (row == null || string.IsNullOrEmpty(row.AssetKey))
            return;
        if (!string.Equals(row.Phase, "shot", StringComparison.Ordinal))
            return;
        if (row.FlyingTime <= 0f && row.Speed <= 0f && row.AccSpeed <= 0f)
            return;

        _placementShotByAsset[row.AssetKey] = new PlacementShotMotion
        {
            FlyingTime = row.FlyingTime,
            Speed = row.Speed,
            AccSpeed = row.AccSpeed
        };
    }

    /// <summary>
    /// H5 emitter dumps omit Speed/AccSpeed; copy them from skill-effect-placement for the same shot asset.
    /// </summary>
    void OverlayH5ShotMotionFromPlacement()
    {
        foreach (KeyValuePair<string, List<UskAction>> entry in _h5ByClass)
        {
            List<UskAction> rows = entry.Value;
            for (int i = 0; i < rows.Count; i++)
            {
                UskAction row = rows[i];
                if (!string.Equals(row.Phase, "shot", StringComparison.Ordinal) || !IsFlyingEffect(row))
                    continue;

                PlacementShotMotion motion;
                if (!_placementShotByAsset.TryGetValue(row.AssetKey ?? string.Empty, out motion))
                    continue;

                if (row.Speed <= 0f && motion.Speed > 0f)
                    row.Speed = motion.Speed;
                if (row.AccSpeed <= 0f && motion.AccSpeed > 0f)
                    row.AccSpeed = motion.AccSpeed;
            }
        }
    }

    bool LoadH5Placement(string text, out string error)
    {
        error = null;
        string[] lines = text.Split((char)10);
        string[] names =
        {
            "class", "flying_time", "phase", "effect_class", "attach_on", "attach_bone_name", "b_spawn_on_target",
            "b_on_multi_target", "b_relative_to_cylinder", "offset_x", "offset_y", "offset_z", "scale_size",
            "spawn_delay", "b_absolute", "effect_super", "serialized_props"
        };
        string[] optionalNames = { "etc_effect", "etc_effect_info", "b_change_hand" };
        var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        bool header = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd((char)13);
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] cols = line.Split((char)9);
            if (!header)
            {
                header = true;
                for (int n = 0; n < names.Length; n++)
                {
                    int at = IndexOf(cols, names[n]);
                    if (at < 0)
                    {
                        error = H5PlacementPath + " header is missing " + names[n];
                        return false;
                    }

                    col[names[n]] = at;
                }

                for (int n = 0; n < optionalNames.Length; n++)
                {
                    int at = IndexOf(cols, optionalNames[n]);
                    if (at >= 0)
                        col[optionalNames[n]] = at;
                }

                continue;
            }

            string cls = Col(cols, col["class"]);
            if (cls.Length == 0)
            {
                error = H5PlacementPath + " line " + (i + 1).ToString(CultureInfo.InvariantCulture) + " has no class";
                return false;
            }

            _h5Classes.Add(cls);
            string phase = Col(cols, col["phase"]).ToLowerInvariant();
            if (phase.Length == 0)
                continue;

            string effect = Col(cols, col["effect_class"]);
            string attach = Col(cols, col["attach_on"]);
            string onTarget = Col(cols, col["b_spawn_on_target"]);
            string rel = Col(cols, col["b_relative_to_cylinder"]);
            var row = new UskAction
            {
                ClassName = cls,
                FlyingTime = ParseFloat(cols, col["flying_time"]),
                Phase = phase,
                EffectClass = effect,
                AssetKey = AssetKeyOf(effect),
                AttachOn = attach.Length == 0 ? H5DefaultAttachOn : ParseInt(cols, col["attach_on"]),
                Bone = Col(cols, col["attach_bone_name"]),
                OnTarget = onTarget.Length == 0 ? H5DefaultSpawnOnTarget : ParseBool(cols, col["b_spawn_on_target"]),
                OnMultiTarget = ParseBool(cols, col["b_on_multi_target"]),
                RelativeToCylinder = rel.Length == 0 ? H5DefaultRelativeToCylinder : ParseBool(cols, col["b_relative_to_cylinder"]),
                OffsetX = ParseFloat(cols, col["offset_x"]),
                OffsetY = ParseFloat(cols, col["offset_y"]),
                OffsetZ = ParseFloat(cols, col["offset_z"]),
                Delay = ParseFloat(cols, col["spawn_delay"]),
                Absolute = ParseBool(cols, col["b_absolute"]),
                DrawScale = ParseFloat(cols, col["scale_size"]),
                EffectSuper = Col(cols, col["effect_super"]),
                EtcEffect = col.TryGetValue("etc_effect", out int etcCol) ? ParseInt(cols, etcCol) : 0,
                EtcEffectInfo = col.TryGetValue("etc_effect_info", out int infoCol) ? ParseInt(cols, infoCol) : 0,
                BChangeHand = col.TryGetValue("b_change_hand", out int handCol) && ParseBool(cols, handCol)
            };
            if (effect.Length > 0 && row.EffectSuper.Length == 0)
            {
                error = H5PlacementPath + " line " + (i + 1).ToString(CultureInfo.InvariantCulture) +
                    " effect " + effect + " has no effect_super";
                return false;
            }

            if (col.TryGetValue("serialized_props", out int propsCol))
                ApplyH5SerializedProps(row, Col(cols, propsCol));

            List<UskAction> rows;
            if (!_h5ByClass.TryGetValue(cls, out rows))
            {
                rows = new List<UskAction>();
                _h5ByClass[cls] = rows;
            }

            rows.Add(row);
        }

        if (_h5Classes.Count == 0)
        {
            error = H5PlacementPath + " parsed no rows";
            return false;
        }

        return true;
    }

    static readonly Regex H5ScaleSizeRegex = new Regex(
        @"ScaleSize\s*=\s*(-?\d+(?:\.\d+)?)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly Regex H5EtcEffectRegex = new Regex(
        @"(?:^|;)EtcEffect\s*=\s*(\d+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly Regex H5EtcEffectInfoRegex = new Regex(
        @"(?:^|;)EtcEffectInfo\s*=\s*(\d+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly Regex H5ChangeHandRegex = new Regex(
        @"(?:^|;)bChangeHand\s*=\s*1(?:;|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// LineageSkillEffect.u emitter properties that appear only in the H5 serialized_props column
    /// (RelativeRotation, ScaleSize when not duplicated in structured columns).
    /// </summary>
    static void ApplyH5SerializedProps(UskAction row, string serializedProps)
    {
        if (row == null || string.IsNullOrEmpty(serializedProps))
        {
            return;
        }

        if (SkillVisualAttachOnRules.TryParseRelativeRotation(
                serializedProps, out float pitch, out float yaw, out float roll))
        {
            row.RotationPitch = pitch;
            row.RotationYaw = yaw;
            row.RotationRoll = roll;
        }

        if (row.DrawScale <= 0f)
        {
            Match scale = H5ScaleSizeRegex.Match(serializedProps);
            if (scale.Success)
            {
                row.DrawScale = ParseInvariantFloat(scale.Groups[1].Value);
            }
        }

        if (row.EtcEffect == 0)
        {
            Match etc = H5EtcEffectRegex.Match(serializedProps);
            if (etc.Success)
                row.EtcEffect = int.Parse(etc.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        if (row.EtcEffectInfo == 0)
        {
            Match info = H5EtcEffectInfoRegex.Match(serializedProps);
            if (info.Success)
                row.EtcEffectInfo = int.Parse(info.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        if (!row.BChangeHand)
            row.BChangeHand = H5ChangeHandRegex.IsMatch(serializedProps);
    }

    static float ParseInvariantFloat(string text)
    {
        return float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    const string TableBindingNone = "none";
    const string TableBindingVisual = "visual";
    const string TableBindingUnresolved = "unresolved";

    sealed class VisualTableRow
    {
        public string Binding;
        public string VisualKey;
        public string H5Effects;
        public string Source;
    }

    bool LoadTable(string text, out string error)
    {
        error = null;
        string[] lines = text.Split((char)10);
        int idCol = -1;
        int bindingCol = -1;
        int visualCol = -1;
        int effectsCol = -1;
        int sourceCol = -1;
        bool header = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd((char)13);
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] cols = line.Split((char)9);
            if (!header)
            {
                header = true;
                idCol = IndexOf(cols, "skill_id");
                bindingCol = IndexOf(cols, "binding");
                visualCol = IndexOf(cols, "visual_key");
                effectsCol = IndexOf(cols, "h5_effects");
                sourceCol = IndexOf(cols, "source");
                if (idCol < 0 || bindingCol < 0 || visualCol < 0 || effectsCol < 0 || sourceCol < 0)
                {
                    error = TablePath + " header is missing skill_id, binding, visual_key, h5_effects or source";
                    return false;
                }

                continue;
            }

            int width = Math.Max(Math.Max(idCol, bindingCol), Math.Max(Math.Max(visualCol, effectsCol), sourceCol));
            int skillId;
            if (cols.Length <= width ||
                !int.TryParse(cols[idCol].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out skillId))
            {
                error = TablePath + " line " + (i + 1).ToString(CultureInfo.InvariantCulture) + " is not a skill row";
                return false;
            }

            string binding = cols[bindingCol].Trim();
            string visual = cols[visualCol].Trim();
            bool known = binding == TableBindingNone || binding == TableBindingVisual || binding == TableBindingUnresolved;
            if (!known || (binding == TableBindingVisual) != (visual.Length > 0))
            {
                error = TablePath + " skill=" + skillId.ToString(CultureInfo.InvariantCulture) +
                    " has binding '" + binding + "' visual_key '" + visual + "'";
                return false;
            }

            if (_table.ContainsKey(skillId))
            {
                error = TablePath + " skill=" + skillId.ToString(CultureInfo.InvariantCulture) + " has two rows";
                return false;
            }

            _table[skillId] = new VisualTableRow
            {
                Binding = binding,
                VisualKey = visual,
                H5Effects = cols[effectsCol].Trim(),
                Source = cols[sourceCol].Trim()
            };
        }

        if (_table.Count == 0)
        {
            error = TablePath + " parsed no rows";
            return false;
        }

        return true;
    }

    sealed class UskAction
    {
        public int SkillId;
        public string ClassName;
        public float FlyingTime;
        public string Phase;
        public string EffectClass;
        public string AssetKey;
        public int AttachOn;
        public string AttachName;
        public string Bone;
        public bool OnTarget;
        public bool OnMultiTarget;
        public bool RelativeToCylinder;
        public float OffsetX;
        public float OffsetY;
        public float OffsetZ;
        public float Delay;
        public bool Absolute;
        public bool UseCharacterRotation;
        public bool SizeScale;
        public float DrawScale;
        public float RotationPitch;
        public float RotationYaw;
        public float RotationRoll;
        public float RotPerSecondPitch;
        public float RotPerSecondYaw;
        public float RotPerSecondRoll;
        public bool RotEmitter;
        public bool SelfRotation;
        public bool Directional;
        public float Speed;
        public float AccSpeed;
        /// <summary>Superclass of EffectClass (H5 placement rows only); empty for IL skill.usk rows.</summary>
        public string EffectSuper;
        /// <summary>H5 L2EffectEmitter.EtcEffect when set without EffectClass (non-particle).</summary>
        public int EtcEffect;
        /// <summary>H5 L2EffectEmitter.EtcEffectInfo companion to <see cref="EtcEffect"/>.</summary>
        public int EtcEffectInfo;
        /// <summary>H5 L2EffectEmitter.bChangeHand (weapon hand swap, not a particle prefab).</summary>
        public bool BChangeHand;
    }
}

public enum SkillVisualStatus
{
    None = 0,
    Ready = 1,
    Missing = 2,
    /// <summary>Step 3 table row binding=unresolved: H5 binds effects, but no single IL skill.usk visual carries them.</summary>
    Unresolved = 3
}

public enum SkillVisualPartKind
{
    Stationary = 0,
    Projectile = 1,
    Impact = 2
}

public sealed class SkillVisualResolution
{
    public int SkillId;
    public int Level;
    public SkillVisualStatus Status;
    public string Source;
    public string VisualKey;
    public float FlyingTime;
    /// <summary>
    /// #2867: skill id whose Interlude skill.usk visual this result reuses through the H5 reference of an unresolved
    /// table row (provenance "skill.usk (ref N)"); 0 when the visual is the skill's own.
    /// </summary>
    public int ReferencedSkillId;
    public readonly List<SkillVisualAction> Actions = new List<SkillVisualAction>();
    public readonly List<string> MissingAssets = new List<string>();

    /// <summary>Source with reference provenance, e.g. "skill.usk (ref 1159)".</summary>
    public string SourceWithProvenance
    {
        get
        {
            return ReferencedSkillId > 0
                ? (Source ?? string.Empty) + " (ref " + ReferencedSkillId.ToString(CultureInfo.InvariantCulture) + ")"
                : Source;
        }
    }
}

public sealed class SkillVisualAction
{
    public string Phase;
    public string EffectClass;
    public string AssetKey;
    public int AttachOn;
    public string AttachName;
    public string Bone;
    public bool OnTarget;
    public bool OnMultiTarget;
    public bool RelativeToCylinder;
    public float OffsetX;
    public float OffsetY;
    public float OffsetZ;
    public float Delay;
    public bool Absolute;
    public bool UseCharacterRotation;
    public bool SizeScale;
    public float DrawScale;
    public float RotationPitch;
    public float RotationYaw;
    public float RotationRoll;
    public float RotPerSecondPitch;
    public float RotPerSecondYaw;
    public float RotPerSecondRoll;
    public bool RotEmitter;
    public bool SelfRotation;
    public bool Directional;
    public float Speed;
    public float AccSpeed;
    public SkillVisualPartKind Kind;
    public CompositePartSpawnTiming Timing;
    public EffectAttachmentPoint Attachment;
    public bool Follow;
    public bool NamedBone;
    public bool EffectBoneAlias;
    public bool AssetPresent;
}
