using System;
using System.Collections.Generic;

/// <summary>
/// Creates <see cref="SkillCastSession"/> instances with generation-aware cleanup and wires the foundation drivers. Production
/// entry points adopt this in later PRs without changing the session rules.
/// </summary>
public sealed class SkillCastCoordinator
{
    readonly Dictionary<int, ulong> _nextGeneration = new Dictionary<int, ulong>();
    readonly Dictionary<SkillCastId, SkillCastSession> _sessions = new Dictionary<SkillCastId, SkillCastSession>();
    readonly ISkillCastResourceRegistry _resources;
    readonly Func<SkillCastId, SkillTimelinePlan, ISkillDamageGate> _damageGateFactory;

    public ISkillCastResourceRegistry Resources => _resources;

    public SkillCastCoordinator(
        ISkillCastResourceRegistry resources,
        Func<SkillCastId, SkillTimelinePlan, ISkillDamageGate> damageGateFactory)
    {
        _resources = resources ?? throw new ArgumentNullException(nameof(resources));
        _damageGateFactory = damageGateFactory ?? throw new ArgumentNullException(nameof(damageGateFactory));
    }

    public SkillCastSession StartCast(
        SkillCastSnapshot snapshot,
        SkillTimelinePlan timeline,
        ISkillFacingDriver facing,
        ISkillVisualDirector visual,
        MagicSkillUseDto magic)
    {
        if (snapshot == null)
            throw new ArgumentNullException(nameof(snapshot));
        if (timeline == null)
            throw new ArgumentNullException(nameof(timeline));

        SkillCastId id = snapshot.CastId;
        PruneStale(id.CasterObjectId, id.Generation);
        ISkillDamageGate gate = _damageGateFactory(id, timeline);
        var session = new SkillCastSession(snapshot, timeline, facing, visual, gate, _resources, magic);
        _sessions[id] = session;
        try
        {
            session.Start();
        }
        catch
        {
            _sessions.Remove(id);
            session.Cancel();
            throw;
        }

        return session;
    }

    public bool TryGet(in SkillCastId id, out SkillCastSession session)
    {
        if (!_sessions.TryGetValue(id, out session))
            return false;
        if (session.CastId != id)
        {
            session = null;
            return false;
        }

        return true;
    }

    public ulong NextGenerationFor(int casterObjectId)
    {
        EntityHandle.RequireObjectId(casterObjectId, "SkillCastCoordinator.NextGenerationFor");
        if (!_nextGeneration.TryGetValue(casterObjectId, out ulong gen))
            gen = 0;
        gen++;
        _nextGeneration[casterObjectId] = gen;
        return gen;
    }

    public SkillCastId NewCastId(int casterObjectId) => new SkillCastId(casterObjectId, NextGenerationFor(casterObjectId));

    void PruneStale(int casterObjectId, ulong liveGeneration)
    {
        var remove = new List<SkillCastId>();
        foreach (KeyValuePair<SkillCastId, SkillCastSession> pair in _sessions)
        {
            if (pair.Key.CasterObjectId != casterObjectId)
                continue;
            if (pair.Key.Generation >= liveGeneration)
                continue;
            remove.Add(pair.Key);
        }
        foreach (SkillCastId castId in remove)
        {
            if (_sessions.TryGetValue(castId, out SkillCastSession stale))
                // Superseded, not cancelled (#2870): the old cast releases its lease/hold and ends its drivers, but keeps
                // its damage gate so hits still in flight are delivered. The pipeline closes it after delivery.
                stale.SupersedeKeepingDelivery();
            _sessions.Remove(castId);
        }
        if (_resources is SkillCastResourceRegistry concrete)
            concrete.ReleaseAllForCaster(casterObjectId, liveGeneration - 1);
    }

    public void Clear()
    {
        _sessions.Clear();
        _nextGeneration.Clear();
        if (_resources is SkillCastResourceRegistry concrete)
            concrete.Clear();
    }
}