using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// EditMode expectations for skill 1177 (Wind Strike) hero cast voice from Interlude skillsoundgrp
/// (<c>l2-unity/docs/interlude-ref/skills/skill-effect-sounds.tsv</c>: <c>fmagic_sub</c> voice_cast → <c>Element</c>).
/// </summary>
static class EditModeWindStrike1177Voice
{
    public const int SkillId = 1177;

    /// <summary>Retail cast voice for a human mage caster (<c>chrsound.f_hmagician_element</c> → <c>M_HMagician_Element</c>).</summary>
    public const string MageCastVoiceClip = "M_HMagician_Element";

    public static void ConfigureHumanMageCaster(PlayerEntity caster)
    {
        caster.RaceId = CharacterRaceAnimation.MMagic;
        caster.Appearance = new PlayerAppearance { Race = (int)CharacterRace.Human, Sex = 0 };
        if (caster.Identity != null)
            caster.Identity.PlayerClass = 10;
    }

    public static void ExpectCastVoiceFromGrp(int skillId)
    {
        // Retail cast stems that ship under Assets/Resources play without a missing-clip error (e.g. Wind Shackle / 1206).
        if (!RetailCastClipShippedInResources(skillId))
            LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] missing clip .* skill=" + skillId + " phase=cast"));
        if (skillId == SkillId)
            LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] VOICE play=" + MageCastVoiceClip));
        else if (skillId != 1206)
            LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] voice missing skillId=" + skillId + " "));
    }

    static bool RetailCastClipShippedInResources(int skillId)
    {
        if (skillId == 1206)
            return Resources.Load<AudioClip>("Data/Sounds/SkillSound/wind_shackle_cast") != null;
        return false;
    }
}