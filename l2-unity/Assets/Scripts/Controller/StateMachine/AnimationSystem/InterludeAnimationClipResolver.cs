using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Single clip resolve path: AnimTween / skill data → exact Resources take name → load or log.
/// </summary>
public static class InterludeAnimationClipResolver
{
    static readonly HashSet<string> LoggedMissing = new HashSet<string>(StringComparer.Ordinal);
    static readonly HashSet<string> LoggedAlias = new HashSet<string>(StringComparer.Ordinal);

    static readonly string[] CreaturePackages =
    {
        "LineageMonsters",
        "LineageNPCs",
        "LineageNPCs4",
        "LineageNpcs",
    };

    /// <summary>
    /// MeshAnimation key from a mesh / clip stem. Strips only the LOD body suffix
    /// <c>_m00</c>, <c>_m000_b</c>, … — not an earlier <c>_m</c> inside a name like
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
    /// Official MeshAnimation for a creature mesh: AnimTween row that exists.
    /// When npcgrp invents <c>keltir_m00</c> / <c>keltir_anim</c> but the take stem is
    /// <c>young_fox_m00</c>, strip leading stem tokens until <c>Fox_anim</c> (or another
    /// AnimTween package) matches — same rule as notify owner resolution.
    /// </summary>
    public static string ResolveCreatureMeshAnimation(string meshStem, string clipNameHint)
    {
        AnimTweenTable table = TablePacketServices.AnimTweens;
        string derived = DeriveMeshAnimKey(meshStem);
        if (table != null && table.TryCanonicalMeshAnimation(derived, out string canonical))
            return canonical;

        string stem = ClipMeshStem(clipNameHint);
        if (string.IsNullOrEmpty(stem))
            stem = meshStem;
        while (!string.IsNullOrEmpty(stem))
        {
            string key = DeriveMeshAnimKey(stem);
            if (table != null && table.TryCanonicalMeshAnimation(key, out canonical))
                return canonical;

            int us = stem.IndexOf('_');
            if (us <= 0 || us >= stem.Length - 1)
                break;
            stem = stem.Substring(us + 1);
        }

        return derived;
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

    public static void LogMissing(string context, string resourcesPath)
    {
        if (!LoggedMissing.Add(resourcesPath ?? context))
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

    public static AnimationClip TryLoadPlayerSpAtkCombat(
        string raceName,
        int spAtkNumber,
        string weaponToken,
        string normalizedState,
        out bool definitiveMiss,
        bool logMissing = true)
    {
        // A null result is "definitive" only when the AnimTween catalog for this mesh is loaded, so a
        // lookup made before the tables are ready is never remembered as absent.
        definitiveMiss = false;
        SkillAnimationDatabase.RaceClipProfile profile = SkillAnimationDatabase.ResolveRaceProfile(raceName);
        if (profile == null)
            return null;

        string meshAnim = profile.Race + "_anim";
        // LineageWarrior.int is the one source of the SpAtk sequence: SpAtkNNAnimName[weapon index].
        // A slot the .int does not set is NAME_None in retail: nothing plays, no literal-name fallback.
        if (!LineageWarriorAnimAlias.TryWeaponIndex(weaponToken, out int weaponIndex))
            throw new InvalidOperationException(
                "[SkillAnimation] SpAtk state " + normalizedState + " body " + profile.Race +
                ": weapon token '" + weaponToken + "' is not a retail weapon index (hand/1HS/2HS/dual/pole/bow/dualfist)");
        if (!LineageWarriorAnimAlias.TryGetSpAtk(profile.Race, spAtkNumber, weaponIndex, out string query))
        {
            definitiveMiss = true;
            return null;
        }

        AnimTweenTable table = TablePacketServices.AnimTweens;
        if (table == null || !table.TryResolveExactSequence(meshAnim, query, out string animTweenSequence))
        {
            definitiveMiss = table != null && table.HasMeshAnimation(meshAnim);
            if (definitiveMiss && LineageWarriorAnimAlias.IsPlayerBody(profile.Race))
            {
                // LineageWarrior.int names a sequence the body's MeshAnimation does not have
                // (MElf SpAtk03AnimName[7]=shieldatk1HS_MElf): retail FindSeq fails and plays nothing.
                return null;
            }
            if (logMissing)
            {
                LogMissing(
                    "AnimTween sequence mesh=" + meshAnim + " query=" + query + " state=" + normalizedState,
                    null);
            }

            return null;
        }

        definitiveMiss = true;
        string take = InterludeAnimResourceTakeTable.ResourcesTakeName(meshAnim, animTweenSequence);
        string[] meshStems = SkillAnimationDatabase.MeshStemsForRaceProfile(profile);
        for (int i = 0; i < meshStems.Length; i++)
        {
            string path = BuildResourcesPath(profile.Folder, meshStems[i], take);
            AnimationClip clip = SkillAnimationDatabase.SpAtkClipLoader.Load(path);
            if (clip != null)
                return clip;
        }

        string expectedPath = BuildResourcesPath(profile.Folder, meshStems[0], take);
        if (LineageWarriorAnimAlias.IsPlayerBody(profile.Race))
            throw new InvalidOperationException(
                "[SkillAnimation] body " + profile.Race + " state " + normalizedState + ": LineageWarrior.int names sequence " +
                animTweenSequence + " but its clip is not imported (expected Resources/" + expectedPath + ")");
        if (logMissing)
        {
            LogMissing(
                "player SpAtk animTween=" + animTweenSequence + " state=" + normalizedState,
                expectedPath);
        }

        return null;
    }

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
                // The original table has no such stance for this mesh at all: one error per mesh and
                // weapon, not one per slot.
                LogMissing(
                    "AnimTween has no " + (string.IsNullOrEmpty(weaponSuffix) ? "unarmed" : "'" + weaponSuffix + "'")
                    + " locomotion rows for meshAnim=" + meshAnim
                    + " (rows exist for: " + string.Join(", ", table.LocomotionWeaponSuffixes(meshAnim)) + ")",
                    null);
                return null;
            }

            LogMissing(
                "AnimTween locomotion meshAnim=" + meshAnim + " slot=" + slotFamily + " weapon=" + weaponSuffix,
                null);
            return null;
        }

        string take = InterludeAnimResourceTakeTable.ResourcesTakeName(meshAnim, animTweenSequence);
        for (int p = 0; p < CreaturePackages.Length; p++)
        {
            string folder = "Data/Animations/" + CreaturePackages[p] + "/" + folderStem + "/";
            AnimationClip clip = LoadExact(BuildResourcesPath(folder, clipFileStem, take));
            if (clip != null)
                return clip;
            if (!string.Equals(clipFileStem, folderStem, StringComparison.OrdinalIgnoreCase))
            {
                clip = LoadExact(BuildResourcesPath(folder, folderStem, take));
                if (clip != null)
                    return clip;
            }

            folder = "Data/Animations/" + CreaturePackages[p] + "/" + folderStem + "/Model/";
            clip = LoadExact(BuildResourcesPath(folder, clipFileStem, take));
            if (clip != null)
                return clip;
            if (!string.Equals(clipFileStem, folderStem, StringComparison.OrdinalIgnoreCase))
            {
                clip = LoadExact(BuildResourcesPath(folder, folderStem, take));
                if (clip != null)
                    return clip;
            }
        }

        string expected = BuildResourcesPath(
            "Data/Animations/LineageMonsters/" + folderStem + "/",
            clipFileStem,
            take);
        LogMissing(
            "creature locomotion animTween=" + animTweenSequence
            + " folderStem=" + folderStem
            + " clipStem=" + clipFileStem,
            expected);
        return null;
    }

    /// <summary>
    /// MeshAnimation name for this pawn: race + "_anim" for players, npcgrp mesh stem for NPCs.
    /// Null when the pawn has no race and no npcgrp mesh. Callers must not substitute another package.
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
        return DeriveMeshAnimKey(mesh);
    }
}