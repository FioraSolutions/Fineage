using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static partial class SkillCastSound
{
    static bool PlayVoiceClip(Entity caster, string clipName)
    {
        if (caster == null || caster.Identity == null || caster.Identity.Id <= 0)
            return false;
        AudioClip clip = Load(VoiceRoot, clipName);
        if (clip == null)
            return false;
        bool isHero = caster == DomainPacketServices.LocalPlayer;
        int casterId = caster.Identity.Id;
        ClaimCastVoiceChannel(casterId);
        InterludeSfx.PlayCastVoice(
            casterId,
            caster.transform.position,
            isHero,
            clip,
            VoiceVolume);
        return true;
    }

    static AudioClip Load(string root, string clipName)
    {
        return InterludeSfx.Load(root + clipName);
    }

    static void EnsureGrpLoaded()
    {
        if (_grpTried)
            return;

        TextAsset asset = Resources.Load<TextAsset>(GrpResource);
        if (asset == null || string.IsNullOrEmpty(asset.text))
            throw new InvalidOperationException("[SkillCastSound] missing Resources/" + GrpResource + ".json");

        SkillSoundGrpDto root;
        try
        {
            root = JsonUtility.FromJson<SkillSoundGrpDto>(asset.text);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidOperationException("[SkillCastSound] Resources/" + GrpResource + ".json does not parse: " + ex.Message, ex);
        }

        if (root == null || root.entries == null || root.entries.Length == 0)
            throw new InvalidOperationException("[SkillCastSound] Resources/" + GrpResource + ".json has no entries");

        // The loader is marked done only once the whole document is read: a throw above leaves it to throw again on the next
        // call, never half-loaded and silent.
        var bySkill = new Dictionary<int, SkillSoundRow>();
        var bySkillLevel = new Dictionary<long, SkillSoundRow>();
        _defaultLevel.Clear();
        for (int i = 0; i < root.entries.Length; i++)
        {
            SkillSoundEntryDto e = root.entries[i];
            if (e == null || e.skillId <= 0)
                throw new InvalidOperationException(
                    "[SkillCastSound] Resources/" + GrpResource + ".json entry " + i + " is malformed (null entry or skillId <= 0)");
            var row = new SkillSoundRow
            {
                Cast = e.cast ?? "",
                Shot = e.shot ?? "",
                Explode = e.explode ?? "",
                CastCue = CueFromDto(e.castCue, e.cast),
                ShotCue = CueFromDto(e.shotCue, e.shot),
                ExplodeCue = CueFromDto(e.explodeCue, e.explode),
                ShotEffects = CuesFromDto(e.shotEffects),
                ExpEffects = CuesFromDto(e.expEffects),
                Kinds = e.kinds ?? Array.Empty<string>(),
                ThrowKinds = e.throwKinds ?? Array.Empty<string>(),
            };
            long packed = Pack(e.skillId, e.level);
            bySkillLevel[packed] = row;
            if (!bySkill.ContainsKey(e.skillId) || e.level <= LevelOfDefault(e.skillId))
            {
                bySkill[e.skillId] = row;
                _defaultLevel[e.skillId] = e.level;
            }
        }

        _bySkill = bySkill;
        _bySkillLevel = bySkillLevel;
        _grpTried = true;
    }

    static int LevelOfDefault(int skillId)
    {
        int lvl;
        return _defaultLevel.TryGetValue(skillId, out lvl) ? lvl : int.MaxValue;
    }
}
