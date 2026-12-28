using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class SkillAnimationDatabase
{
    public static void LoadRaceAnimations(CharacterRaceAnimation race)
    {
        LoadRaceAnimations(race.ToString());
    }

    public static void LoadRaceAnimations(string raceName)
    {
        Dictionary<string, SkillClips> cache = CacheFor(raceName);
        if (cache == null)
            return;

        foreach (var item in cache)
            item.Value.Load();
    }

    /// <summary>
    /// The take of cast slot <paramref name="overrideAnimName"/> for the race body: the committed per-race cache, else the race
    /// override catalog. A body with no take throws (skill, body, slot, expected path); no other slot or race's clip is played
    /// in its place.
    /// </summary>
    public static AnimationClip GetOverrideClip(string overrideAnimName, CharacterRaceAnimation race)
    {
        return GetOverrideClip(overrideAnimName, race.ToString());
    }

    public static AnimationClip GetOverrideClip(string overrideAnimName, string raceName)
    {
        if (string.IsNullOrEmpty(overrideAnimName))
            throw new ArgumentException("[SkillAnimation] no override slot name requested for body=" + raceName, nameof(overrideAnimName));

        Dictionary<string, SkillClips> cache = CacheFor(raceName);
        AnimationClip clip = cache != null ? LoadCachedClip(cache, overrideAnimName, raceName) : null;
        return clip != null ? clip : LoadRaceOverrideClip(overrideAnimName, raceName);
    }

    static AnimationClip LoadCachedClip(Dictionary<string, SkillClips> cache, string animName, string raceName)
    {
        string key = animName + "_" + raceName;
        if (!cache.TryGetValue(key, out SkillClips clips) || clips == null)
            return null;
        clips.Load();
        return clips.GetClip();
    }
}
