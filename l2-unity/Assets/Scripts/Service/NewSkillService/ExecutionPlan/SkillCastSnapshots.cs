using System;
using UnityEngine;

/// <summary>How a cast chose its target at capture time. Never inferred from live UI selection after capture.</summary>
public enum SkillTargetKind
{
  None = 0,
  Self = 1,
  Entity = 2,
  Ground = 3,
}

public readonly struct SkillTargetSnapshot : IEquatable<SkillTargetSnapshot>
{
    public readonly SkillTargetKind Kind;
    public readonly int TargetObjectId;
    public readonly Vector3 GroundPosition;

    public SkillTargetSnapshot(SkillTargetKind kind, int targetObjectId, Vector3 groundPosition)
    {
        Kind = kind;
        TargetObjectId = targetObjectId;
        GroundPosition = groundPosition;
    }

    public static SkillTargetSnapshot None => new SkillTargetSnapshot(SkillTargetKind.None, 0, default);

    public bool Equals(SkillTargetSnapshot other) =>
        Kind == other.Kind && TargetObjectId == other.TargetObjectId && GroundPosition == other.GroundPosition;

    public override bool Equals(object obj) => obj is SkillTargetSnapshot other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = (int)Kind;
            hash = (hash * 397) ^ TargetObjectId;
            hash = (hash * 397) ^ GroundPosition.GetHashCode();
            return hash;
        }
    }
}

/// <summary>The caster pawn the cast was captured for. Immutable body key for plan/timing resolution.</summary>
public readonly struct SkillActorProfile : IEquatable<SkillActorProfile>
{
    public readonly EntityHandle Pawn;
    public readonly string RaceToken;
    public readonly string WeaponToken;
    public readonly bool IsCreatureBody;

    public SkillActorProfile(EntityHandle pawn, string raceToken, string weaponToken, bool isCreatureBody)
    {
        Pawn = pawn;
        RaceToken = raceToken ?? string.Empty;
        WeaponToken = weaponToken ?? string.Empty;
        IsCreatureBody = isCreatureBody;
    }

    public bool Equals(SkillActorProfile other) =>
        Pawn.Equals(other.Pawn) && RaceToken == other.RaceToken && WeaponToken == other.WeaponToken &&
        IsCreatureBody == other.IsCreatureBody;

    public override bool Equals(object obj) => obj is SkillActorProfile other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = Pawn.GetHashCode();
            hash = (hash * 397) ^ (RaceToken != null ? RaceToken.GetHashCode() : 0);
            hash = (hash * 397) ^ (WeaponToken != null ? WeaponToken.GetHashCode() : 0);
            hash = (hash * 397) ^ IsCreatureBody.GetHashCode();
            return hash;
        }
    }
}

/// <summary>
/// Immutable cast inputs frozen at <c>MagicSkillUse</c> arrival. Does not mutate shared <see cref="MagicCastData"/> and never
/// re-reads the caster's current target selection after capture.
/// </summary>
public sealed class SkillCastSnapshot
{
    public readonly SkillCastId CastId;
    public readonly int SkillId;
    public readonly int SkillLevel;
    public readonly int ServerHitTimeMs;
    public readonly int ServerCastTimeMs;
    public readonly SkillActorProfile Actor;
    public readonly SkillTargetSnapshot Target;

    SkillCastSnapshot(
        SkillCastId castId, int skillId, int skillLevel, int serverHitTimeMs, int serverCastTimeMs,
        SkillActorProfile actor, SkillTargetSnapshot target)
    {
        CastId = castId;
        SkillId = skillId;
        SkillLevel = skillLevel;
        ServerHitTimeMs = serverHitTimeMs;
        ServerCastTimeMs = serverCastTimeMs;
        Actor = actor;
        Target = target;
    }

    /// <summary>
    /// Captures target and actor fields once. <paramref name="targetAtCapture"/> is invoked exactly once; callers must not
    /// consult live target registries again when reading this snapshot.
    /// </summary>
    public static SkillCastSnapshot Capture(
        SkillCastId castId,
        MagicSkillUseDto magic,
        SkillActorProfile actor,
        Func<SkillTargetSnapshot> targetAtCapture)
    {
        if (magic == null)
            throw new ArgumentNullException(nameof(magic));
        if (targetAtCapture == null)
            throw new ArgumentNullException(nameof(targetAtCapture));
        if (magic.SkillGrp == null)
            throw new InvalidOperationException(
                "[SkillCastSnapshot] skill=" + magic.SkillId + " level=" + magic.SkillLvl +
                " has no skillgrp row (Data/Meta/Skillgrp_Interlude.txt)");

        SkillTargetSnapshot target = targetAtCapture();
        return new SkillCastSnapshot(
            castId,
            magic.SkillId,
            magic.SkillLvl,
            magic.HitTime,
            magic.CastTime,
            actor,
            target);
    }

    /// <summary>True when the captured packet names the caster as the target.</summary>
    public bool IsSelfTarget =>
        Target.Kind == SkillTargetKind.Self ||
        (Actor.Pawn.ObjectId > 0 && Target.TargetObjectId == Actor.Pawn.ObjectId);
}