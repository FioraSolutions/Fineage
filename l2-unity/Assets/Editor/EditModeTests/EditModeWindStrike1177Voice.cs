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

    public static void ExpectCastVoiceFromGrp(int skillId, bool expectMissingCastSfx = true)
    {
        if (skillId == SkillId)
        {
            LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] VOICE play=" + MageCastVoiceClip));
            return;
        }

        if (expectMissingCastSfx && SkillCastSound.EditModeCastSfxWouldLogMissingClip(skillId))
            LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] missing clip .* skill=" + skillId + " phase=cast"));
        if (skillId != 1206)
            LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] voice missing skillId=" + skillId + " "));
    }

    /// <summary>
    /// Runs <see cref="SkillCastSound.OnMagicSkillUse"/> with retail grp voice expectations while stubbing
    /// Interlude cast SFX clips (SkillSound + SkillVoice) that EditMode does not load from Resources.
    /// </summary>
    public static void OnMagicSkillUseWithStubbedCastClips(Entity caster, MagicSkillUseDto dto)
    {
        System.Func<string, AudioClip> previousLoad = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = StubCastLoadClip(previousLoad);
        try
        {
            ExpectCastVoiceFromGrp(dto.SkillId, expectMissingCastSfx: false);
            SkillCastSound.OnMagicSkillUse(caster, dto);
        }
        finally
        {
            InterludeSfxBridge.LoadClip = previousLoad;
        }
    }

    static System.Func<string, AudioClip> StubCastLoadClip(System.Func<string, AudioClip> previousLoad) =>
        path =>
        {
            if (path != null && ShouldStubEditModeCastClipPath(path))
                return AudioClip.Create("editmode-cast-sfx-stub", 100, 1, 1000, false);

            return previousLoad(path);
        };

    /// <summary>
    /// Cast-start stub only: SkillVoice and SkillSound cast cues load in EditMode; shot/explode stay missing so
    /// release-timer tests can still assert <c>phase=shot</c> fail-loud logs.
    /// </summary>
    static bool ShouldStubEditModeCastClipPath(string path)
    {
        if (path.IndexOf("SkillVoice", System.StringComparison.Ordinal) >= 0)
            return true;
        if (path.IndexOf("SkillSound", System.StringComparison.Ordinal) < 0)
            return false;
        if (path.IndexOf("_shot", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (path.IndexOf("_explotion", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (path.IndexOf("_explode", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        return true;
    }
}