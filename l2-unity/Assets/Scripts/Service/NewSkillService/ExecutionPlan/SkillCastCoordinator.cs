using System;
using System.Collections.Generic;

/// <summary>
/// Creates <see cref="SkillCastSession"/> instances with generation-aware cleanup and wires the foundation drivers. Production
/// entry points adopt this in later PRs without changing the session rules.
/// </summary>
public sealed class SkillCastCoordinator
{
    readonly Dictionary<int, ulong> _nextGeneration = new Dictionary<int, ulong>();
    readonly Dictionary<ulong, SkillCastSession> _sessions = new Dictionary<ulong, SkillCastSession>();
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
        _sessions[id.Generation] = session;
        session.Start();
        return session;
    }

    public bool TryGet(in SkillCastId id, out SkillCastSession session) => _sessions.TryGetValue(id.Generation, out session);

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
        var remove = new List<ulong>();
        foreach (KeyValuePair<ulong, SkillCastSession> pair in _sessions)
        {
            if (pair.Value.CastId.CasterObjectId != casterObjectId)
                continue;
            if (pair.Key >= liveGeneration)
                continue;
            remove.Add(pair.Key);
        }
        foreach (ulong gen in remove)
            _sessions.Remove(gen);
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