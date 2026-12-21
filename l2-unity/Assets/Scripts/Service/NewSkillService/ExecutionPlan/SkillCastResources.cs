using System;
using System.Collections.Generic;

/// <summary>Gameplay cast lease and animation channel opens tied to a <see cref="SkillCastId"/> generation.</summary>
public interface ISkillCastResourceRegistry
{
    void Acquire(SkillCastId castId, EntityHandle pawn, int castTimeMs, AnimChannel.Kind channel, MagicSkillUseDto magic);
    void Release(SkillCastId castId);
}

/// <summary>In-memory registry used by the foundation coordinator; production will delegate to <see cref="CastLease"/> / <see cref="AnimChannel"/> in a later PR.</summary>
public sealed class SkillCastResourceRegistry : ISkillCastResourceRegistry
{
    sealed class Lease
    {
        public SkillCastId CastId;
        public AnimChannel.Kind Channel;
        public AnimChannel.Handle ChannelHandle;
        public bool Active;
    }

    readonly Dictionary<ulong, Lease> _byGeneration = new Dictionary<ulong, Lease>();

    public int ActiveCount
    {
        get
        {
            int count = 0;
            foreach (Lease lease in _byGeneration.Values)
            {
                if (lease.Active)
                    count++;
            }
            return count;
        }
    }

    public bool IsHeld(in SkillCastId castId) =>
        _byGeneration.TryGetValue(castId.Generation, out Lease lease) && lease.Active && lease.CastId.Equals(castId);

    public void Acquire(SkillCastId castId, EntityHandle pawn, int castTimeMs, AnimChannel.Kind channel, MagicSkillUseDto magic)
    {
        if (_byGeneration.TryGetValue(castId.Generation, out Lease existing) && existing.Active)
        {
            throw new InvalidOperationException(
                "[SkillCastResources] cast " + castId + " already holds a lease (generation reuse)");
        }

        CastLease.Begin(castId.CasterObjectId, castTimeMs);
        AnimChannel.Handle handle = AnimChannel.Begin(channel, pawn);
        if (magic != null)
            magic.BindCastHold(handle);
        _byGeneration[castId.Generation] = new Lease
        {
            CastId = castId,
            Channel = channel,
            ChannelHandle = handle,
            Active = true,
        };
    }

    public void Release(SkillCastId castId)
    {
        if (!_byGeneration.TryGetValue(castId.Generation, out Lease lease) || !lease.Active)
            return;
        if (!lease.CastId.Equals(castId))
            return;

        lease.Active = false;
        AnimChannel.End(lease.ChannelHandle);
        CastLease.End(castId.CasterObjectId);
    }

    public void ReleaseAllForCaster(int casterObjectId, ulong maxGenerationInclusive)
    {
        var remove = new List<ulong>();
        foreach (KeyValuePair<ulong, Lease> pair in _byGeneration)
        {
            Lease lease = pair.Value;
            if (!lease.Active)
                continue;
            if (lease.CastId.CasterObjectId != casterObjectId)
                continue;
            if (pair.Key > maxGenerationInclusive)
                continue;
            Release(lease.CastId);
            remove.Add(pair.Key);
        }
        foreach (ulong gen in remove)
            _byGeneration.Remove(gen);
    }

    public void Clear()
    {
        foreach (Lease lease in _byGeneration.Values)
        {
            if (!lease.Active)
                continue;
            AnimChannel.End(lease.ChannelHandle);
            CastLease.End(lease.CastId.CasterObjectId);
            lease.Active = false;
        }
        _byGeneration.Clear();
    }
}