using System;

/// <summary>
/// Generation-bound identity of one skill cast for a caster. A newer <see cref="MagicSkillUseDto"/> of the same objectId
/// bumps the caster generation so stale sessions, leases and damage gates never match a live cast.
/// </summary>
public readonly struct SkillCastId : IEquatable<SkillCastId>
{
    public readonly int CasterObjectId;
    public readonly ulong Generation;

    public SkillCastId(int casterObjectId, ulong generation)
    {
        EntityHandle.RequireObjectId(casterObjectId, "SkillCastId");
        if (generation == 0)
            throw new ArgumentOutOfRangeException(nameof(generation), generation, "SkillCastId generation must be > 0");
        CasterObjectId = casterObjectId;
        Generation = generation;
    }

    public bool Equals(SkillCastId other) =>
        CasterObjectId == other.CasterObjectId && Generation == other.Generation;

    public override bool Equals(object obj) => obj is SkillCastId other && Equals(other);

    public override int GetHashCode() => (CasterObjectId * 397) ^ Generation.GetHashCode();

    public override string ToString() => "cast caster=" + CasterObjectId + " gen=" + Generation;

    public static bool operator ==(SkillCastId left, SkillCastId right) => left.Equals(right);

    public static bool operator !=(SkillCastId left, SkillCastId right) => !left.Equals(right);
}