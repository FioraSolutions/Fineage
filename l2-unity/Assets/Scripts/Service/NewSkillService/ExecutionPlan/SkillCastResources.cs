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

    readonly Dictionary<SkillCastId, Lease> _byCast = new Dictionary<SkillCastId, Lease>();

    public int ActiveCount
    {
        get
        {
            int count = 0;
            foreach (Lease lease in _byCast.Values)
            {
                if (lease.Active)
                    count++;
            }
            return count;
        }
    }

    public bool IsHeld(in SkillCastId castId) =>
        _byCast.TryGetValue(castId, out Lease lease) && lease.Active;

    public void Acquire(SkillCastId castId, EntityHandle pawn, int castTimeMs, AnimChannel.Kind channel, MagicSkillUseDto magic)
    {
        if (_byCast.TryGetValue(castId, out Lease existing) && existing.Active)
        {
            throw new InvalidOperationException(
                "[SkillCastResources] cast " + castId + " already holds a lease (generation reuse)");
        }

        AnimChannel.Handle handle;
        if (magic != null && magic.IsCastHoldBound)
        {
            handle = magic.CastHold;
            if (handle.ObjectId != pawn.ObjectId || handle.Kind != channel)
            {
                throw new InvalidOperationException(
                    "[SkillCastResources] cast " + castId + " MagicSkillUse holds objectId=" + handle.ObjectId +
                    " kind=" + handle.Kind + " but session expects pawn=" + pawn.ObjectId + " kind=" + channel);
            }

            if (!AnimChannel.IsCurrent(handle))
            {
                throw new InvalidOperationException(
                    "[SkillCastResources] cast " + castId + " MagicSkillUse hold is no longer the current " + channel +
                    " channel (opened at packet entry, superseded before plan)");
            }
        }
        else
        {
            if (magic != null)
                magic.RequireCastHoldUnbound();
            CastLease.Begin(castId.CasterObjectId, castTimeMs);
            handle = AnimChannel.Begin(channel, pawn);
            if (magic != null)
                magic.BindCastHold(handle);
            _byCast[castId] = new Lease
            {
                CastId = castId,
                Channel = channel,
                ChannelHandle = handle,
                Active = true,
            };
            return;
        }

        CastLease.Begin(castId.CasterObjectId, castTimeMs);
        _byCast[castId] = new Lease
        {
            CastId = castId,
            Channel = channel,
            ChannelHandle = handle,
            Active = true,
        };
    }

    public void Release(SkillCastId castId)
    {
        if (!_byCast.TryGetValue(castId, out Lease lease) || !lease.Active)
            return;

        lease.Active = false;
        AnimChannel.End(lease.ChannelHandle);
        CastLease.End(castId.CasterObjectId);
    }

    public void ReleaseAllForCaster(int casterObjectId, ulong maxGenerationInclusive)
    {
        var remove = new List<SkillCastId>();
        foreach (KeyValuePair<SkillCastId, Lease> pair in _byCast)
        {
            Lease lease = pair.Value;
            if (!lease.Active)
                continue;
            if (pair.Key.CasterObjectId != casterObjectId)
                continue;
            if (pair.Key.Generation > maxGenerationInclusive)
                continue;
            Release(pair.Key);
            remove.Add(pair.Key);
        }
        foreach (SkillCastId id in remove)
            _byCast.Remove(id);
    }

    public void Clear()
    {
        foreach (Lease lease in _byCast.Values)
        {
            if (!lease.Active)
                continue;
            AnimChannel.End(lease.ChannelHandle);
            CastLease.End(lease.CastId.CasterObjectId);
            lease.Active = false;
        }
        _byCast.Clear();
    }
}