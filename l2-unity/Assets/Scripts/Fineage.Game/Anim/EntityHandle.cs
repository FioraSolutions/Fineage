using System;

/// <summary>
/// One pawn as the animation track knows it: the network objectId plus the registration generation.
/// A despawn/respawn with the same objectId gets a new generation, so a handle (and any lease taken
/// through it) from the old pawn never matches the new one.
/// </summary>
public readonly struct EntityHandle : IEquatable<EntityHandle>
{
    public readonly int ObjectId;
    public readonly int Generation;

    public EntityHandle(int objectId, int generation)
    {
        ObjectId = objectId;
        Generation = generation;
    }

    /// <summary>
    /// THE one caster check of a cast (#2226 5b): a cast lease, an animation hold and the open of a MagicSkillUse all need
    /// the caster's objectId, and all refuse a missing one here, with the same exception naming what was being opened.
    /// <c>MagicSkillPresentation.OpenCast</c> runs it before it opens anything, so neither the lease nor the hold is left
    /// half-open.
    /// </summary>
    public static void RequireObjectId(int objectId, string opening)
    {
        if (objectId == 0)
            throw new ArgumentException("[EntityHandle] no caster objectId for " + opening);
    }

    public bool Equals(EntityHandle other) => ObjectId == other.ObjectId && Generation == other.Generation;
    public override bool Equals(object obj) => obj is EntityHandle other && Equals(other);
    public override int GetHashCode() => (ObjectId * 397) ^ Generation;
    public override string ToString() => "objectId=" + ObjectId + " gen=" + Generation;
}
