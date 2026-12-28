using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Maps the wire <c>SocialAction</c> id → PSA clip take stem per race (shared table, no per-race ifs in callers).
/// Keys are the Interlude wire ids the zone sends (L2J Mobius CT_0_Interlude <c>RequestActionUse</c> lines 529–598:
/// panel 12→2 Greeting … 66→15 Shyness), never the ActionWnd / <c>RequestActionUse</c> panel ids — the server
/// translates those. Clip files live under <c>Assets/Resources/Data/Animations/&lt;family&gt;/&lt;Race&gt;/Clips/</c>.
/// </summary>
public static class InterludeSocialAnimationCatalog
{
    /// <summary>Override slot / template motion name (runtime swaps per social id).</summary>
    public const string SocialAnimatorStateName = "social01";

    public const string PlaceholderClipNameFragment = "ao_social01";

    /// <summary>Override-slot key on Player_Basic template motion for wire SocialAction gestures.</summary>
    public const string PlayerSocialPlaceholderClipName = "Player_Basic.ao_social01_placeholder";

    /// <summary>Override-slot key on Monster_Basic template motion for random-idle social.</summary>
    public const string MonsterSocialPlaceholderClipName = "Monster_Basic.ao_social01_placeholder";

    /// <summary>
    /// Exact template motion keys swappable for animator state <paramref name="socialAnimatorStateName"/> (Player_Basic / Monster_Basic).
    /// </summary>
    public static bool IsSocialOverrideTemplateClip(AnimationClip originalKey, string socialAnimatorStateName)
    {
        if (originalKey == null || string.IsNullOrEmpty(socialAnimatorStateName))
            return false;
        if (!string.Equals(socialAnimatorStateName, SocialAnimatorStateName, StringComparison.Ordinal))
            return false;

        string name = originalKey.name;
        return string.Equals(name, PlayerSocialPlaceholderClipName, StringComparison.Ordinal)
            || string.Equals(name, MonsterSocialPlaceholderClipName, StringComparison.Ordinal);
    }

    /// <summary>Wire SocialAction id → clip stem, in wire-id order.</summary>
    static readonly (int WireId, string ClipStem)[] Rows =
    {
        (2, "Social_nod"),          // Greeting (panel 12)
        (3, "Social_victory"),      // Victory (panel 13; also noblesse / chest open)
        (4, "Social_Atk"),          // Advance (panel 14)
        (5, "Social_no"),           // No (panel 25)
        (6, "Social_yes"),          // Yes (panel 24)
        (7, "Social_bow"),          // Bow (panel 26; also duel loser kneel)
        (8, "Social_unaware"),      // Unaware (panel 29)
        (9, "Social_waiting_a"),    // Social Waiting (panel 30)
        (10, "Social_laugh"),       // Laugh (panel 31)
        (11, "Social_clap"),        // Applaud (panel 33)
        (12, "Social_dance"),       // Dance (panel 34)
        (13, "Social_sad"),         // Sorrow (panel 35; also failed chest open)
        (14, "Social_SpWait01"),    // Charm (panel 62)
        (15, "Social_SpWait02"),    // Shyness (panel 66) — same wire id as SocialAction.LEVEL_UP
    };

    public static IReadOnlyList<int> AllMappedSocialActionIds()
    {
        var ids = new int[Rows.Length];
        for (int i = 0; i < Rows.Length; i++)
            ids[i] = Rows[i].WireId;
        return ids;
    }

    public static IReadOnlyList<string> AllClipStems()
    {
        var stems = new string[Rows.Length];
        for (int i = 0; i < Rows.Length; i++)
            stems[i] = Rows[i].ClipStem;
        return stems;
    }

    /// <summary>Wire SocialAction id → clip stem. Unknown id logs an error naming it; no fallback clip.</summary>
    public static bool TryGetClipStem(int socialActionId, out string clipStem)
    {
        for (int i = 0; i < Rows.Length; i++)
        {
            if (Rows[i].WireId == socialActionId)
            {
                clipStem = Rows[i].ClipStem;
                return true;
            }
        }

        clipStem = null;
        Debug.LogError(
            "[SocialAnim] unknown wire SocialAction id=" + socialActionId +
            " (no clip mapping in InterludeSocialAnimationCatalog; keys are wire ids 2–15, not RequestActionUse panel ids).");
        return false;
    }

    static readonly (CharacterRaceAnimation Race, string FamilyFolder, string ClipRaceSuffix)[] RaceLayout =
    {
        (CharacterRaceAnimation.MFighter, "Fighter", "MFighter"),
        (CharacterRaceAnimation.FFighter, "Fighter", "FFighter"),
        (CharacterRaceAnimation.MElf, "Elf", "MElf"),
        (CharacterRaceAnimation.FElf, "Elf", "FElf"),
        (CharacterRaceAnimation.MDarkElf, "DarkElf", "MDarkElf"),
        (CharacterRaceAnimation.FDarkElf, "DarkElf", "FDarkElf"),
        (CharacterRaceAnimation.MDwarf, "Dwarf", "MDwarf"),
        (CharacterRaceAnimation.FDwarf, "Dwarf", "FDwarf"),
        (CharacterRaceAnimation.MOrc, "Orc", "MOrc"),
        (CharacterRaceAnimation.FOrc, "Orc", "FOrc"),
        (CharacterRaceAnimation.MShaman, "Orc", "MShaman"),
        (CharacterRaceAnimation.FShaman, "Orc", "FShaman"),
        (CharacterRaceAnimation.MMagic, "Magic", "MMagic"),
        (CharacterRaceAnimation.FMagic, "Magic", "FMagic"),
    };

    public static IEnumerable<(CharacterRaceAnimation Race, string FamilyFolder, string ClipRaceSuffix)> AllRaces()
    {
        for (int i = 0; i < RaceLayout.Length; i++)
            yield return RaceLayout[i];
    }

    /// <summary>Resources folder prefix without clip file name (Clips directory).</summary>
    public static string ClipResourcesFolder(CharacterRaceAnimation race)
    {
        for (int i = 0; i < RaceLayout.Length; i++)
        {
            if (RaceLayout[i].Race == race)
                return "Data/Animations/" + RaceLayout[i].FamilyFolder + "/" + RaceLayout[i].ClipRaceSuffix + "/Clips";
        }

        return null;
    }

    /// <summary>
    /// Expected clip asset file name fragment for logging/tests (matches imported .anim naming).
    /// </summary>
    public static string ExpectedClipFileSubstring(CharacterRaceAnimation race, string clipStem)
    {
        for (int i = 0; i < RaceLayout.Length; i++)
        {
            if (RaceLayout[i].Race != race)
                continue;
            return ".ao_" + clipStem + "_" + RaceLayout[i].ClipRaceSuffix;
        }

        return ".ao_" + clipStem;
    }

    public static bool TryLoadClip(CharacterRaceAnimation race, string clipStem, out AnimationClip clip)
    {
        clip = null;
        string folder = ClipResourcesFolder(race);
        if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(clipStem))
            return false;

        AnimationClip[] clips = Resources.LoadAll<AnimationClip>(folder);
        if (clips == null || clips.Length == 0)
            return false;

        string needle = ".ao_" + clipStem + "_";
        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip c = clips[i];
            if (c != null && c.name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                clip = c;
                return true;
            }
        }

        // FDwarf uses m001_b mesh prefix in some imports.
        needle = ".ao_" + clipStem;
        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip c = clips[i];
            if (c != null && c.name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                clip = c;
                return true;
            }
        }

        return false;
    }

    public static string GenderLabel(CharacterRaceAnimation race)
    {
        switch (race)
        {
            case CharacterRaceAnimation.FElf:
            case CharacterRaceAnimation.FDarkElf:
            case CharacterRaceAnimation.FDwarf:
            case CharacterRaceAnimation.FOrc:
            case CharacterRaceAnimation.FShaman:
            case CharacterRaceAnimation.FMagic:
            case CharacterRaceAnimation.FFighter:
                return "female";
            default:
                return "male";
        }
    }
}