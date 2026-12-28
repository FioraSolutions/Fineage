using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static partial class SkillCastSound
{
    const string SfxRoot = "Data/Sounds/SkillSound/";
    const string VoiceRoot = "Data/Sounds/SkillVoice/";
    const string GrpResource = "Data/SkillSoundGrp";

    // Legacy default; skill SFX volume comes from skillsoundgrp (vol/255), not this constant.
    public static float Volume = 0.8f;
    public static float VoiceVolume = 1f;
    const float InterludeVolumeMax = 255f;
    /// <summary>Wall-clock guard between scheduled RELEASE and impact so explode never leads the shot.</summary>
    const float ReleaseGuardEpsilon = 0.02f;

    static readonly CharacterRaceAnimation[] RaceSlots =
    {
        CharacterRaceAnimation.MFighter,
        CharacterRaceAnimation.FFighter,
        CharacterRaceAnimation.MDarkElf,
        CharacterRaceAnimation.FDarkElf,
        CharacterRaceAnimation.MDwarf,
        CharacterRaceAnimation.FDwarf,
        CharacterRaceAnimation.MElf,
        CharacterRaceAnimation.FElf,
        CharacterRaceAnimation.MMagic,
        CharacterRaceAnimation.FMagic,
        CharacterRaceAnimation.MOrc,
        CharacterRaceAnimation.FOrc,
        CharacterRaceAnimation.MShaman,
        CharacterRaceAnimation.FShaman,
    };

    static readonly Dictionary<int, string> SkillIdSfx = new Dictionary<int, string>
    {
        { 1011, "heal" }, { 1015, "heal" }, { 1027, "heal" }, { 1216, "heal" },
        { 1217, "greater_heal" }, { 1218, "greater_heal" }, { 1256, "heal" },
        { 1311, "heal" }, { 6847, "heal" },
        { 1177, "wind_strike" }, { 1184, "ice_bolt" }, { 1148, "death_spike" },
        { 1069, "sleep" }, { 1160, "slow" }, { 1164, "curse_weakness" },
        { 1168, "curse_poison" }, { 1221, "curse_fear" }, { 1206, "wind_shackle" },
        { 1040, "shield" }, { 1068, "might" }, { 1013, "recharge" },
        { 1078, "concentration" }, { 1085, "acumen" }, { 1059, "empower" },
        { 1045, "blessed_body" }, { 1048, "blessed_soul" }, { 1240, "guidance" },
        { 1242, "death_whisper" }, { 1238, "freezing_shackle" }, { 1239, "hurricane" },
        { 1235, "hydro_blast" }, { 1230, "blaze" }, { 1267, "shadow_flare" },
        { 1144, "servitor_heal" }, { 1127, "servitor_heal" }, { 1147, "vampiric_touch" },
    };

    static Dictionary<int, SkillSoundRow> _bySkill;
    static Dictionary<long, SkillSoundRow> _bySkillLevel;
    static readonly Dictionary<int, int> _defaultLevel = new Dictionary<int, int>();
    static readonly Dictionary<int, PendingCast> _pending = new Dictionary<int, PendingCast>();
    /// <summary>Per-caster schedule generation: incremented on every new cast and on cancel so PlayAfter callbacks from a superseded cast no-op.</summary>
    static readonly Dictionary<int, int> _scheduleGeneration = new Dictionary<int, int>();
    static int _localReleaseCasterId;
    /// <summary>Which caster last started *_cast SFX / throw voice on the shared pools (per-caster channels in prod).</summary>
    static int _castSfxChannelCasterId;
    static int _castVoiceChannelCasterId;
    static bool _grpTried;

    static void ClaimCastSfxChannel(int casterId)
    {
        if (casterId > 0)
            _castSfxChannelCasterId = casterId;
    }

    static void ClaimCastVoiceChannel(int casterId)
    {
        if (casterId > 0)
            _castVoiceChannelCasterId = casterId;
    }

    static bool TryStopOwnedCastSfxChannel(int casterId)
    {
        if (casterId <= 0)
            return false;
        // Another caster still owns the shared cast slot — do not stop their *_cast.
        if (_castSfxChannelCasterId != 0 && _castSfxChannelCasterId != casterId)
            return false;
        _castSfxChannelCasterId = 0;
        return true;
    }

    static bool TryStopOwnedCastVoiceChannel(int casterId)
    {
        if (casterId <= 0)
            return false;
        if (_castVoiceChannelCasterId != 0 && _castVoiceChannelCasterId != casterId)
            return false;
        _castVoiceChannelCasterId = 0;
        return true;
    }

    /// <summary>Ledger started a cast audio session; claim *_cast only when no other caster holds the channel.</summary>
    internal static void OnLedgerAudioCastBegan(int casterId)
    {
        if (casterId <= 0)
            return;
        if (_castSfxChannelCasterId == 0 || _castSfxChannelCasterId == casterId)
            ClaimCastSfxChannel(casterId);
    }

    internal static void ClearCastAudioChannelClaims()
    {
        _castSfxChannelCasterId = 0;
        _castVoiceChannelCasterId = 0;
    }

    struct SkillSoundCue
    {
        public string Token;
        public string Package;
        public string Name;
        public string Clip;
        public float Vol;
        public float Rad;

        public bool HasClip => !string.IsNullOrEmpty(Clip);
    }

    struct SkillSoundRow
    {
        public string Cast;
        public string Shot;
        public string Explode;
        public SkillSoundCue CastCue;
        public SkillSoundCue ShotCue;
        public SkillSoundCue ExplodeCue;
        public SkillSoundCue[] ShotEffects;
        public SkillSoundCue[] ExpEffects;
        public string[] Kinds;       // cast-time voice (sub)
        public string[] ThrowKinds;  // release-time voice (throw)
    }

    struct PendingCast
    {
        public string ShotClip;
        public string ExplodeClip;
        public string ThrowVoiceKind;
        public SkillSoundCue ShotCue;
        public SkillSoundCue ExplodeCue;
        public SkillSoundCue[] ShotEffects;
        public SkillSoundCue[] ExpEffects;
        public bool ShotPlayed;
        public bool ExplodePlayed;
        public bool PendingExplode;
        public Vector3 PendingExplodePos;
        public float StartTime;
        public float HitTimeMs;
        public float ShotDelaySec;
        public int SkillId;
        public int ScheduleGeneration;
        public int ImpactTargetId;
        public Entity ImpactTargetEntity;
        public Vector3 ImpactFallbackPos;
    }

    [Serializable]
    class SkillSoundGrpDto
    {
        public SkillSoundEntryDto[] entries;
    }

    [Serializable]
    class SkillSoundCueDto
    {
        public string token;
        public string package;
        public string name;
        public string clip;
        public float vol;
        public float rad;
    }

    [Serializable]
    class SkillSoundEntryDto
    {
        public int skillId;
        public int level;
        public string cast;
        public string shot;
        public string explode;
        public SkillSoundCueDto castCue;
        public SkillSoundCueDto shotCue;
        public SkillSoundCueDto explodeCue;
        public SkillSoundCueDto[] shotEffects;
        public SkillSoundCueDto[] expEffects;
        public string[] kinds;
        public string[] throwKinds;
        public float vol;
        public float rad;
    }
}
