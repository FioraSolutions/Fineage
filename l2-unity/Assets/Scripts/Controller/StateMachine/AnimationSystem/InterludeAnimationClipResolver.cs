using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Single clip resolve path: SkeletalMesh -> MeshAnimation table -> AnimTween / skill data -> exact Resources take name -> load or log.
/// </summary>
public static class InterludeAnimationClipResolver
{
    static readonly HashSet<string> LoggedMissing = new HashSet<string>(StringComparer.Ordinal);
    static readonly HashSet<string> LoggedUnmappedMesh = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    static readonly string[] CreaturePackages =
    {
        "LineageMonsters",
        "LineageMonsters2",
        "LineageNPCs",
        "LineageNPCs4",
        "LineageNPCsEV",
    };

    /// <summary>
    /// MeshAnimation key from a mesh / clip stem. Strips only the LOD body suffix
    /// <c>_m00</c>, <c>_m000_b</c>, ... — not an earlier <c>_m</c> inside a name like
    /// <c>a_fighterguild_master_MHuman_m00</c>.
    /// </summary>
    public static string DeriveMeshAnimKey(string meshStem)
    {
        if (string.IsNullOrEmpty(meshStem))
            return null;

        string stem = meshStem;
        int m = IndexOfMeshLodSuffix(stem);
        if (m > 0)
            stem = stem.Substring(0, m);
        return stem + "_anim";
    }

    /// <summary>
    /// First <c>_m</c> / <c>_M</c> that is followed by a digit (LOD / body index).
    /// </summary>
    public static int IndexOfMeshLodSuffix(string stem)
    {
        if (string.IsNullOrEmpty(stem))
            return -1;
        for (int i = 0; i < stem.Length - 2; i++)
        {
            if (stem[i] != '_')
                continue;
            char c = stem[i + 1];
            if (c != 'm' && c != 'M')
                continue;
            if (char.IsDigit(stem[i + 2]))
                return i;
        }

        return -1;
    }

    /// <summary>
    /// Official MeshAnimation for a creature mesh:
    /// 1. Lookup in InterludeSkeletalMeshAnimation.tsv (extracted from Interlude .ukx SkeletalMesh.DefaultAnim).
    /// 2. Lookup clipNameHint mesh stem in InterludeSkeletalMeshAnimation.tsv.
    /// 3. Exact DeriveMeshAnimKey(meshStem) or DeriveMeshAnimKey(hintStem) in AnimTweenTable.
    /// No token-stripping fallback. Unmapped meshes log a clear Debug.LogError and return null.
    /// </summary>
    public static string ResolveCreatureMeshAnimation(string meshStem, string clipNameHint)
    {
        AnimTweenTable table = TablePacketServices.AnimTweens;

        if (!string.IsNullOrEmpty(meshStem)
            && InterludeSkeletalMeshAnimationTable.TryGetMeshAnimation(meshStem, out string mapped))
        {
            if (table != null && table.TryCanonicalMeshAnimation(mapped, out string canonical))
                return canonical;
            return mapped;
        }

        string hintStem = ClipMeshStem(clipNameHint);
        if (!string.IsNullOrEmpty(hintStem)
            && !string.Equals(hintStem, meshStem, StringComparison.OrdinalIgnoreCase)
            && InterludeSkeletalMeshAnimationTable.TryGetMeshAnimation(hintStem, out mapped))
        {
            if (table != null && table.TryCanonicalMeshAnimation(mapped, out string canonical))
                return canonical;
            return mapped;
        }

        string derived = DeriveMeshAnimKey(meshStem);
        if (!string.IsNullOrEmpty(derived)
            && table != null
            && table.TryCanonicalMeshAnimation(derived, out string derivedCanonical))
        {
            return derivedCanonical;
        }

        if (!string.IsNullOrEmpty(hintStem))
        {
            string hintDerived = DeriveMeshAnimKey(hintStem);
            if (!string.IsNullOrEmpty(hintDerived)
                && table != null
                && table.TryCanonicalMeshAnimation(hintDerived, out string hintCanonical))
            {
                return hintCanonical;
            }
        }

        LogUnmappedCreatureMesh(meshStem, clipNameHint, derived);
        return null;
    }

    static void LogUnmappedCreatureMesh(string meshStem, string clipNameHint, string derived)
    {
        string key = (meshStem ?? "") + "|" + (clipNameHint ?? "");
        if (!LoggedUnmappedMesh.Add(key))
            return;
        Debug.LogError(
            "[InterludeAnim] unmapped creature meshStem=\"" + (meshStem ?? "")
            + "\" clipHint=\"" + (clipNameHint ?? "")
            + "\" derived=\"" + (derived ?? "")
            + "\" (not found in InterludeSkeletalMeshAnimation.tsv or AnimTween.txt)");
    }

    static string ClipMeshStem(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return null;
        int ao = clipName.IndexOf(".ao_", StringComparison.OrdinalIgnoreCase);
        if (ao <= 0)
            return null;
        return clipName.Substring(0, ao);
    }

    public static string BuildResourcesPath(string folder, string meshStem, string resourcesTake)
    {
        return folder + meshStem + ".ao_" + resourcesTake;
    }

    public static AnimationClip LoadExact(string resourcesPathWithoutExtension)
    {
        if (string.IsNullOrEmpty(resourcesPathWithoutExtension))
            return null;
        return Resources.Load<AnimationClip>(resourcesPathWithoutExtension);
    }

    static string AddExpectedPath(List<string> expectedPaths, string folder, string meshStem, string resourcesTake)
    {
        string path = BuildResourcesPath(folder, meshStem, resourcesTake);
        expectedPaths.Add(path);
        return path;
    }

    public static void ResetMissingLogForTests()
    {
        LoggedMissing.Clear();
        LoggedUnmappedMesh.Clear();
    }

    public static void LogMissing(string context, string resourcesPath) =>
        LogMissing(resourcesPath ?? context, context, resourcesPath);

    public static void LogMissing(string dedupKey, string context, string resourcesPath)
    {
        string key = string.IsNullOrEmpty(dedupKey) ? (resourcesPath ?? context ?? "") : dedupKey;
        if (!LoggedMissing.Add(key))
            return;
        Debug.LogError(
            "[InterludeAnim] clip missing "
            + context
            + " expectedResources="
            + resourcesPath);
    }

    public static string BuildPlayerSpAtkQuery(int spAtkNumber, string weaponToken, string race)
    {
        string weapon = string.IsNullOrEmpty(weaponToken) ? "hand" : weaponToken.TrimStart('_').ToLowerInvariant();
        var sb = new StringBuilder();
        sb.Append("spatk");
        sb.Append(spAtkNumber.ToString("00", System.Globalization.CultureInfo.InvariantCulture));
        sb.Append('_');
        sb.Append(weapon);
        sb.Append('_');
        sb.Append(race);
        return sb.ToString();
    }

    /// <summary>Loads a player SpAtk clip and returns the catalog status (not only null/non-null).</summary>
    public static PlayerSpAtkLineageWarriorResolve.LoadResult LoadPlayerSpAtkCombat(
        string stateName,
        string raceName,
        bool logMissing,
        out bool definitiveMiss) =>
        PlayerSpAtkLineageWarriorResolve.LoadCombatClip(stateName, raceName, logMissing, out definitiveMiss);

    public static AnimationClip TryLoadCreatureLocomotion(
        string meshStem,
        string meshAnim,
        string slotFamily,
        string weaponSuffix) =>
        TryLoadCreatureLocomotion(meshStem, meshStem, meshAnim, slotFamily, weaponSuffix);

    /// <param name="folderStem">npcgrp / prefab folder (e.g. keltir_m00).</param>
    /// <param name="clipFileStem">
    /// Take file stem on disk (e.g. young_fox_m00). When the Classic mesh folder was renamed
    /// but the ukx export kept the original take prefix, this differs from <paramref name="folderStem"/>.
    /// </param>
    public static AnimationClip TryLoadCreatureLocomotion(
        string folderStem,
        string clipFileStem,
        string meshAnim,
        string slotFamily,
        string weaponSuffix)
    {
        if (string.IsNullOrEmpty(folderStem) || string.IsNullOrEmpty(meshAnim))
            return null;
        if (string.IsNullOrEmpty(clipFileStem))
            clipFileStem = folderStem;

        AnimTweenTable table = TablePacketServices.AnimTweens;
        if (table == null
            || !table.TryResolveLocomotionSequence(meshAnim, slotFamily, weaponSuffix, out string animTweenSequence))
        {
            if (table != null && table.HasMeshAnimation(meshAnim) && !table.HasLocomotionForWeapon(meshAnim, weaponSuffix))
            {
                string stanceLabel = string.IsNullOrEmpty(weaponSuffix) ? "unarmed" : weaponSuffix;
                LogMissing(
                    "animtween-stance|" + meshAnim + "|" + stanceLabel + "|no_weapon_rows",
                    "AnimTween has no " + (string.IsNullOrEmpty(weaponSuffix) ? "unarmed" : "'" + weaponSuffix + "'")
                    + " locomotion rows for meshAnim=" + meshAnim
                    + " (rows exist for: " + string.Join(", ", table.LocomotionWeaponSuffixes(meshAnim)) + ")",
                    null);
                return null;
            }

            LogMissing(
                "animtween|" + meshAnim + "|" + (slotFamily ?? "") + "|" + (weaponSuffix ?? "") + "|missing_sequence",
                "AnimTween locomotion meshAnim=" + meshAnim + " slot=" + slotFamily + " weapon=" + weaponSuffix,
                null);
            return null;
        }

        string take;
        bool hasTake = InterludeAnimResourceTakeTable.TryGetResourcesTakeNameForMesh(
            clipFileStem, meshAnim, animTweenSequence, out take);
        if (!hasTake && !string.Equals(folderStem, clipFileStem, StringComparison.OrdinalIgnoreCase))
        {
            hasTake = InterludeAnimResourceTakeTable.TryGetResourcesTakeNameForMesh(
                folderStem, meshAnim, animTweenSequence, out take);
        }

        if (!hasTake)
        {
            LogMissing(
                "catalog|" + clipFileStem + "|" + animTweenSequence + "|missing_take_row",
                "InterludeAnimResourceTake catalog row missing mesh=" + clipFileStem
                + " sequence=" + animTweenSequence
                + " reason=missing_take_row"
                + " meshAnim=" + meshAnim
                + " slotFamily=" + slotFamily
                + " weaponSuffix=" + (string.IsNullOrEmpty(weaponSuffix) ? "(unarmed)" : weaponSuffix)
                + " folderStem=" + folderStem,
                InterludeAnimResourceTakeTable.CatalogPath);
            return null;
        }

        var expectedPaths = new List<string>(CreaturePackages.Length * 4);
        for (int p = 0; p < CreaturePackages.Length; p++)
        {
            string folder = "Data/Animations/" + CreaturePackages[p] + "/" + folderStem + "/";
            AnimationClip clip = LoadExact(AddExpectedPath(expectedPaths, folder, clipFileStem, take));
            if (clip != null)
                return clip;
            if (!string.Equals(clipFileStem, folderStem, StringComparison.OrdinalIgnoreCase))
            {
                clip = LoadExact(AddExpectedPath(expectedPaths, folder, folderStem, take));
                if (clip != null)
                    return clip;
            }

            folder = "Data/Animations/" + CreaturePackages[p] + "/" + folderStem + "/Model/";
            clip = LoadExact(AddExpectedPath(expectedPaths, folder, clipFileStem, take));
            if (clip != null)
                return clip;
            if (!string.Equals(clipFileStem, folderStem, StringComparison.OrdinalIgnoreCase))
            {
                clip = LoadExact(AddExpectedPath(expectedPaths, folder, folderStem, take));
                if (clip != null)
                    return clip;
            }
        }

        LogMissing(
            "resources|" + clipFileStem + "|" + animTweenSequence + "|clip_not_found",
            "creature locomotion animTween=" + animTweenSequence
            + " folderStem=" + folderStem
            + " clipStem=" + clipFileStem
            + " meshAnim=" + meshAnim,
            string.Join("; ", expectedPaths));
        return null;
    }

    /// <summary>
    /// MeshAnimation name for this pawn: race + "_anim" for players, resolved via
    /// InterludeSkeletalMeshAnimation.tsv (or exact AnimTween key) for NPCs/monsters.
    /// Null when the pawn has no race and no mapped npcgrp mesh. Callers must not substitute another package.
    /// </summary>
    public static string OwnerMeshAnimation(Entity entity)
    {
        if (entity == null)
            return null;
        if (entity is PlayerEntity || entity is UserEntity)
        {
            string race = entity.RaceId.ToString();
            if (string.IsNullOrEmpty(race))
                return null;
            return race + "_anim";
        }

        if (entity.Identity == null || entity.Identity.NpcId <= 0)
            return null;
        Npcgrp grp = TablePacketServices.NpcGrps != null
            ? TablePacketServices.NpcGrps.GetNpcgrp(entity.Identity.NpcId)
            : null;
        if (grp == null || string.IsNullOrEmpty(grp.Mesh))
            return null;

        string mesh = grp.Mesh;
        int dot = mesh.LastIndexOf('.');
        if (dot >= 0 && dot < mesh.Length - 1)
            mesh = mesh.Substring(dot + 1);
        int slash = Math.Max(mesh.LastIndexOf('/'), mesh.LastIndexOf('\\'));
        if (slash >= 0 && slash < mesh.Length - 1)
            mesh = mesh.Substring(slash + 1);
        return ResolveCreatureMeshAnimation(mesh, null);
    }

    /// <summary>Loads a MobSkillAnimgrp <paramref name="mobSkillSeqName"/> clip for a creature mesh (AnimTween + resource take).</summary>
    public static AnimationClip TryLoadCreatureSkillSequence(
        string folderStem,
        string clipFileStem,
        string meshAnim,
        string mobSkillSeqName,
        string weaponSuffix)
    {
        if (string.IsNullOrEmpty(folderStem) || string.IsNullOrEmpty(meshAnim) || string.IsNullOrEmpty(mobSkillSeqName))
            return null;
        if (string.IsNullOrEmpty(clipFileStem))
            clipFileStem = folderStem;

        if (!MobSkillAnimgrpSequenceCatalog.TryAnimTweenQuery(mobSkillSeqName, out string query))
            return null;

        AnimTweenTable table = TablePacketServices.AnimTweens;
        string effectiveWeapon = NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(meshAnim, weaponSuffix, table);
        string animTweenSequence = null;
        if (table != null && table.TryResolveExactSequence(meshAnim, query, out animTweenSequence))
        {
            // plain row
        }
        else if (table != null && !string.IsNullOrEmpty(effectiveWeapon))
        {
            string weaponQuery = query + "_" + effectiveWeapon;
            if (!table.TryResolveExactSequence(meshAnim, weaponQuery, out animTweenSequence))
                table.TryResolveExactSequence(meshAnim, query, out animTweenSequence);
        }

        if (string.IsNullOrEmpty(animTweenSequence))
        {
            LogMissing(
                "animtween-skill|" + meshAnim + "|" + query,
                "AnimTween skill sequence meshAnim=" + meshAnim + " mobSkillSeq=[" + mobSkillSeqName + "] query=" + query,
                null);
            return null;
        }

        return LoadCreatureSequenceClip(folderStem, clipFileStem, meshAnim, animTweenSequence);
    }

    static AnimationClip LoadCreatureSequenceClip(
        string folderStem, string clipFileStem, string meshAnim, string animTweenSequence)
    {
        string take;
        bool hasTake = InterludeAnimResourceTakeTable.TryGetResourcesTakeNameForMesh(
            clipFileStem, meshAnim, animTweenSequence, out take);
        if (!hasTake && !string.Equals(folderStem, clipFileStem, StringComparison.OrdinalIgnoreCase))
        {
            hasTake = InterludeAnimResourceTakeTable.TryGetResourcesTakeNameForMesh(
                folderStem, meshAnim, animTweenSequence, out take);
        }

        if (!hasTake)
        {
            LogMissing(
                "catalog-skill|" + clipFileStem + "|" + animTweenSequence,
                "InterludeAnimResourceTake skill row missing mesh=" + clipFileStem
                + " sequence=" + animTweenSequence
                + " meshAnim=" + meshAnim,
                InterludeAnimResourceTakeTable.CatalogPath);
            return null;
        }

        var expectedPaths = new List<string>(CreaturePackages.Length * 4);
        for (int p = 0; p < CreaturePackages.Length; p++)
        {
            string folder = "Data/Animations/" + CreaturePackages[p] + "/" + folderStem + "/";
            AnimationClip clip = LoadExact(AddExpectedPath(expectedPaths, folder, clipFileStem, take));
            if (clip != null)
                return clip;
            if (!string.Equals(clipFileStem, folderStem, StringComparison.OrdinalIgnoreCase))
            {
                clip = LoadExact(AddExpectedPath(expectedPaths, folder, folderStem, take));
                if (clip != null)
                    return clip;
            }

            folder = "Data/Animations/" + CreaturePackages[p] + "/" + folderStem + "/Model/";
            clip = LoadExact(AddExpectedPath(expectedPaths, folder, clipFileStem, take));
            if (clip != null)
                return clip;
            if (!string.Equals(clipFileStem, folderStem, StringComparison.OrdinalIgnoreCase))
            {
                clip = LoadExact(AddExpectedPath(expectedPaths, folder, folderStem, take));
                if (clip != null)
                    return clip;
            }
        }

        LogMissing(
            "resources-skill|" + clipFileStem + "|" + animTweenSequence,
            "creature skill animTween=" + animTweenSequence
            + " folderStem=" + folderStem
            + " clipStem=" + clipFileStem
            + " meshAnim=" + meshAnim,
            string.Join("; ", expectedPaths));
        return null;
    }
}
