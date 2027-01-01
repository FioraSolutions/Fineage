using System;
using UnityEngine;

/// <summary>
/// One locomotion playback path for every player race/sex/weapon clip and every NPC.
/// Rate = (current speed / pawn GroundSpeed) * (Unity clip length / ukx cycle length).
/// </summary>
public static class PlayerLocomotionPlayback
{
    /// <summary>
    /// Who is walking: a world pawn (<see cref="Entity"/>) or the char-select pawn, which has no Entity. Both go
    /// through the same rate rule below; only the subject's race/sex/owner mesh differ.
    /// </summary>
    public readonly struct Subject
    {
        public readonly string Label;
        public readonly string OwnerMeshAnimation;
        public readonly bool IsPlayerBody;
        public readonly CharacterRaceAnimation Profile;

        Subject(string label, string owner, bool playerBody, CharacterRaceAnimation profile)
        {
            Label = label;
            OwnerMeshAnimation = owner;
            IsPlayerBody = playerBody;
            Profile = profile;
        }

        public static Subject FromEntity(Entity entity) => new Subject(
            Describe(entity),
            InterludeAnimationClipResolver.OwnerMeshAnimation(entity),
            entity is PlayerEntity || entity is UserEntity,
            entity != null ? entity.RaceId : default);

        public static Subject FromProfile(CharacterRaceAnimation profile) => new Subject(
            DescribeProfile(profile), profile + "_anim", true, profile);
    }

    public static void ResolvePlaybackRates(
        Entity entity,
        Animator animator,
        string runClipName,
        string walkClipName,
        float unityRunMetersPerSecond,
        float unityWalkMetersPerSecond,
        float authoredRunMetersPerSecond,
        float authoredWalkMetersPerSecond,
        out float runRate,
        out float walkRate)
    {
        Subject subject = Subject.FromEntity(entity);
        runRate = ResolveRunRate(subject, animator, runClipName, unityRunMetersPerSecond, authoredRunMetersPerSecond);
        walkRate = ResolveWalkRate(subject, animator, walkClipName, unityWalkMetersPerSecond, authoredWalkMetersPerSecond);
    }

    public static float ResolveRunRate(
        Subject subject, Animator animator, string runClipName, float currentMps, float authoredMps) =>
        ResolveOne(subject, animator, runClipName, walk: false, currentMps, authoredMps, LocomotionGait.MinRunRate);

    public static float ResolveWalkRate(
        Subject subject, Animator animator, string walkClipName, float currentMps, float authoredMps) =>
        ResolveOne(subject, animator, walkClipName, walk: true, currentMps, authoredMps, LocomotionGait.MinWalkRate);

    /// <summary>
    /// GroundSpeed (walk or run clip) of a pawn that has no server template (the char-select pawn): the speed at which the original
    /// sequence plants its feet = baked stride / official cycle (frames / rate). The world reads BaseWalkingSpeed
    /// from the packet instead; both then feed <see cref="ResolveWalkRate"/>. Missing clip, sequence clock or stride
    /// is logged with race, sex and clip and returns false.
    /// </summary>
    public static bool TryNativeGroundSpeed(
        Subject subject, Animator animator, bool walk, string clipName, out float groundMetersPerSecond)
    {
        groundMetersPerSecond = 0f;
        string gait = walk ? "walk" : "run";
        if (!TryResolveClip(subject, animator, clipName, walk, out AnimationClip clip))
            return false;
        if (!TryOfficialCycle(subject.OwnerMeshAnimation, clip.name, out float officialSeconds, out string clockError))
        {
            LogClock(subject.Label, gait, clip.name, clockError);
            return false;
        }

        if (!LocomotionStrideCatalog.TryGet(clip.name, out float strideMeters))
        {
            LocomotionStrideCatalog.LogMissing(subject.Label, gait, clip.name);
            return false;
        }

        groundMetersPerSecond = strideMeters / officialSeconds;
        return true;
    }

    public static string Describe(Entity entity)
    {
        if (entity is PlayerEntity || entity is UserEntity)
        {
            CharacterRaceAnimation profile = entity.RaceId;
            string name = profile.ToString();
            string sex = name.Length > 0 && name[0] == 'F' ? "F" : "M";
            string race = name.Length > 1 ? name.Substring(1) : name;
            return "race=" + race + " sex=" + sex + " profile=" + name;
        }

        string npc = "npc";
        int id = 0;
        if (entity != null && entity.Identity != null)
        {
            if (!string.IsNullOrEmpty(entity.Identity.Name))
                npc = entity.Identity.Name;
            id = entity.Identity.Id;
        }

        return "npc=\"" + npc + "\" id=" + id;
    }

    static bool TryResolveClip(Subject subject, Animator animator, string clipName, bool walk, out AnimationClip clip)
    {
        string gait = walk ? "walk" : "run";
        clip = LocomotionGait.FindClip(animator, clipName, creatureSlotFamily: !subject.IsPlayerBody);
        if (clip == null && subject.IsPlayerBody)
            clip = ResolvePlayerClip(subject.Profile, clipName, walk);
        if (clip != null)
            return true;

        LocomotionGait.LogMissingLocomotionClip(animator, clipName, subject.Label);
        LogClock(subject.Label, gait, clipName, "missing clip");
        return false;
    }

    static float ResolveOne(
        Subject subject,
        Animator animator,
        string clipName,
        bool walk,
        float unityMetersPerSecond,
        float authoredMetersPerSecond,
        float minRate)
    {
        string gait = walk ? "walk" : "run";
        if (!TryResolveClip(subject, animator, clipName, walk, out AnimationClip clip))
            return 0f;

        if (!TryOfficialCycle(subject.OwnerMeshAnimation, clip.name, out float officialSeconds, out string clockError))
        {
            LogClock(subject.Label, gait, clip.name, clockError);
            return 0f;
        }

        if (authoredMetersPerSecond <= 0.001f)
        {
            LogClock(subject.Label, gait, clip.name, "missing GroundSpeed (BaseRun/BaseWalk is 0)");
            return 0f;
        }

        return LocomotionGait.PlaybackRateForSequence(
            unityMetersPerSecond,
            authoredMetersPerSecond,
            clip.length,
            officialSeconds,
            minRate,
            LocomotionGait.MaxRate);
    }

    static bool TryOfficialCycle(string owner, string clipName, out float officialSeconds, out string error)
    {
        officialSeconds = 0f;
        error = null;
        if (!AnimNotifySequenceResolver.TryResolve(clipName, owner, out string animation, out string sequence, out error))
            return false;
        if (string.IsNullOrEmpty(animation))
        {
            error = "no sequence clock for animation=\"" + (animation ?? "") + "\" sequence=\"" + sequence + "\"";
            return false;
        }

        if (AnimNotifyTable.TryGetSequenceClock(animation, sequence, out int frames, out float rate)
            && rate > 0f
            && frames > 0)
        {
            officialSeconds = frames / rate;
            return true;
        }

        AnimTweenTable animTweens = TablePacketServices.AnimTweens;
        if (animTweens != null
            && animTweens.TryGetSequenceSeconds(animation, sequence, out officialSeconds)
            && officialSeconds > 0f)
        {
            return true;
        }

        error = "no sequence clock for animation=\"" + animation + "\" sequence=\"" + sequence + "\"";
        return false;
    }

    static void LogClock(string subject, string gait, string clipName, string detail)
    {
        string key = (subject ?? "") + "|" + (gait ?? "") + "|" + (clipName ?? "") + "|" + (detail ?? "");
        if (!_loggedClock.Add(key))
            return;
        Debug.LogError(
            "[LocomotionClock] " + (string.IsNullOrEmpty(subject) ? "subject=unknown" : subject)
            + " gait=" + gait
            + " clip=\"" + (clipName ?? "") + "\" "
            + (detail ?? "missing sequence clock"));
    }

    static readonly System.Collections.Generic.HashSet<string> _loggedClock =
        new System.Collections.Generic.HashSet<string>();

    /// <summary>
    /// Animator overrides name the state (run_1HS). When the animator is not
    /// bound yet, load that weapon clip from the body catalog path.
    /// </summary>
    static AnimationClip ResolvePlayerClip(CharacterRaceAnimation profile, string clipName, bool walk)
    {
        if (!PlayerLocomotionBodyCatalog.TryGet(profile, out PlayerLocomotionBodyCatalog.Row row))
        {
            LocomotionStrideCatalog.LogMissing(DescribeProfile(profile), walk ? "walk" : "run", clipName);
            return null;
        }

        string hand = walk ? row.WalkHandClipResources : row.RunHandClipResources;
        if (!LocomotionStrideCatalog.TryResolveResourcesPath(hand, WeaponToken(clipName), out string path))
            return null;
        return Resources.Load<AnimationClip>(path);
    }

    public static string DescribeProfile(CharacterRaceAnimation profile)
    {
        string name = profile.ToString();
        string sex = name.Length > 0 && name[0] == 'F' ? "F" : "M";
        string race = name.Length > 1 ? name.Substring(1) : name;
        return "race=" + race + " sex=" + sex + " profile=" + name;
    }

    static string WeaponToken(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return "hand";
        int split = clipName.IndexOf('_');
        if (split < 0 || split >= clipName.Length - 1)
            return "hand";
        return clipName.Substring(split + 1);
    }

}
