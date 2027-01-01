using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class WorldPacketApply
{
    const int MaxPendingCastEventsPerMob = 32;
    const int MaxOrphanCastTracks = 128;
    const double OrphanCastBufferTtlSec = 5d;
    const double UnknownCasterWarnIntervalSec = 2d;

    readonly Dictionary<int, PendingCastTrack> _pendingCastTracks = new Dictionary<int, PendingCastTrack>();
    readonly Dictionary<int, OrphanCastTrack> _orphanCastTracks = new Dictionary<int, OrphanCastTrack>();

    static readonly Dictionary<long, int> _unknownCasterSuppressed = new Dictionary<long, int>();
    static readonly Dictionary<long, double> _unknownCasterLastWarn = new Dictionary<long, double>();

    enum PendingCastEventKind
    {
        Use,
        Launched,
        Canceled,
        Die
    }

    sealed class PendingCastTrack
    {
        public readonly List<PendingCastEvent> Events = new List<PendingCastEvent>(8);
    }

    sealed class OrphanCastTrack
    {
        public readonly List<PendingCastEvent> Events = new List<PendingCastEvent>(4);
        public double FirstEnqueuedRealtime;
        public bool ExpiryWarned;
    }

    sealed class PendingCastEvent
    {
        public PendingCastEventKind Kind;
        public double ArrivalRealtime;
        public MagicSkillUseDto Use;
        public MagicSkillLaunchedDto Launched;
    }

    bool CanDeferNpcCast(int objectId)
    {
        if (objectId <= 0 || GameWorld == null)
            return false;
        if (GameWorld.GetEntityNoLockSync(objectId) != null)
            return false;
        return IsExpectedSpawn(objectId) || GameWorld.IsNpcSpawnPending(objectId);
    }

    bool TryDeferCastUse(MagicSkillUseDto dto)
    {
        if (dto == null || !CanDeferNpcCast(dto.AttackerObjId))
            return false;

        PendingCastTrack track = GetOrCreateCastTrack(dto.AttackerObjId);
        EnqueueCastEvent(track.Events, new PendingCastEvent
        {
            Kind = PendingCastEventKind.Use,
            ArrivalRealtime = Time.realtimeSinceStartupAsDouble,
            Use = dto.CloneSnapshot()
        });
        return true;
    }

    bool TryBufferOrphanCastUse(MagicSkillUseDto dto)
    {
        if (dto == null)
            return false;

        ExpireOrphanCastBuffers();

        int objectId = dto.AttackerObjId;
        if (objectId <= 0 || IsExpectedSpawn(objectId))
            return false;
        if (GameWorld != null && GameWorld.GetEntityNoLockSync(objectId) != null)
            return false;
        if (StorageNpc.getInstance().KnowsObject(objectId))
            return false;

        if (_orphanCastTracks.Count >= MaxOrphanCastTracks && !_orphanCastTracks.ContainsKey(objectId))
            return false;

        OrphanCastTrack track = GetOrCreateOrphanTrack(objectId);
        double now = Time.realtimeSinceStartupAsDouble;
        if (track.Events.Count == 0)
            track.FirstEnqueuedRealtime = now;
        EnqueueCastEvent(track.Events, new PendingCastEvent
        {
            Kind = PendingCastEventKind.Use,
            ArrivalRealtime = now,
            Use = dto.CloneSnapshot()
        });
        return true;
    }

    void PromoteOrphanCastBuffer(int objectId)
    {
        if (objectId <= 0 || !_orphanCastTracks.Remove(objectId, out OrphanCastTrack orphan) || orphan.Events.Count == 0)
            return;

        PendingCastTrack track = GetOrCreateCastTrack(objectId);
        for (int i = 0; i < orphan.Events.Count; i++)
            EnqueueCastEvent(track.Events, orphan.Events[i]);

        World world = GameWorld;
        if (world == null)
            return;
        Entity entity = world.GetEntityNoLockSync(objectId);
        if (entity != null)
            FlushPendingCastPackets(objectId, entity);
    }

    void ExpireOrphanCastBuffers()
    {
        if (_orphanCastTracks.Count == 0)
            return;

        double now = Time.realtimeSinceStartupAsDouble;
        List<int> expired = null;
        foreach (KeyValuePair<int, OrphanCastTrack> row in _orphanCastTracks)
        {
            OrphanCastTrack track = row.Value;
            if (now - track.FirstEnqueuedRealtime < OrphanCastBufferTtlSec)
                continue;

            if (!track.ExpiryWarned)
            {
                track.ExpiryWarned = true;
                Debug.LogWarning(
                    "[MagicSkillUse] orphan cast buffer expired objectId="
                    + row.Key
                    + " pendingEvents="
                    + track.Events.Count
                    + " ttlSec="
                    + OrphanCastBufferTtlSec.ToString("0.###"));
            }

            (expired ??= new List<int>()).Add(row.Key);
        }

        if (expired == null)
            return;

        for (int i = 0; i < expired.Count; i++)
            _orphanCastTracks.Remove(expired[i]);
    }

    bool TryDeferCastLaunched(MagicSkillLaunchedDto dto)
    {
        if (dto == null || !CanDeferNpcCast(dto.ObjectId))
            return false;

        PendingCastTrack track = GetOrCreateCastTrack(dto.ObjectId);
        EnqueueCastEvent(track.Events, new PendingCastEvent
        {
            Kind = PendingCastEventKind.Launched,
            ArrivalRealtime = Time.realtimeSinceStartupAsDouble,
            Launched = dto.CloneSnapshot()
        });
        return true;
    }

    bool TryDeferCastCanceled(int objectId)
    {
        if (!CanDeferNpcCast(objectId))
            return false;

        PendingCastTrack track = GetOrCreateCastTrack(objectId);
        EnqueueCastEvent(track.Events, new PendingCastEvent
        {
            Kind = PendingCastEventKind.Canceled,
            ArrivalRealtime = Time.realtimeSinceStartupAsDouble
        });
        return true;
    }

    void RecordPendingCastDie(int objectId)
    {
        if (!CanDeferNpcCast(objectId))
            return;

        PendingCastTrack track = GetOrCreateCastTrack(objectId);
        EnqueueCastEvent(track.Events, new PendingCastEvent
        {
            Kind = PendingCastEventKind.Die,
            ArrivalRealtime = Time.realtimeSinceStartupAsDouble
        });
    }

    OrphanCastTrack GetOrCreateOrphanTrack(int objectId)
    {
        if (!_orphanCastTracks.TryGetValue(objectId, out OrphanCastTrack track))
            _orphanCastTracks[objectId] = track = new OrphanCastTrack();
        return track;
    }

    PendingCastTrack GetOrCreateCastTrack(int objectId)
    {
        if (!_pendingCastTracks.TryGetValue(objectId, out PendingCastTrack track))
            _pendingCastTracks[objectId] = track = new PendingCastTrack();
        return track;
    }

    void EnqueueCastEvent(List<PendingCastEvent> events, PendingCastEvent entry)
    {
        if (events == null || entry == null)
            return;

        while (events.Count >= MaxPendingCastEventsPerMob)
            events.RemoveAt(0);
        events.Add(entry);
    }

    void ClearPendingCastTrack(int objectId)
    {
        _pendingCastTracks.Remove(objectId);
        ClearOrphanCastTrack(objectId);
    }

    void ClearOrphanCastTrack(int objectId) => _orphanCastTracks.Remove(objectId);

    void ClearAllOrphanCastTracks() => _orphanCastTracks.Clear();

    void ClearAllPendingCastTracks()
    {
        _pendingCastTracks.Clear();
        ClearAllOrphanCastTracks();
    }

    int CountPendingAndOrphanCastEvents(int objectId)
    {
        int count = 0;
        if (_pendingCastTracks.TryGetValue(objectId, out PendingCastTrack pending))
            count += pending.Events.Count;
        if (_orphanCastTracks.TryGetValue(objectId, out OrphanCastTrack orphan))
            count += orphan.Events.Count;
        return count;
    }

    void FlushPendingCastPackets(int objectId, Entity entity)
    {
        if (entity == null || !_pendingCastTracks.Remove(objectId, out PendingCastTrack track) || track.Events.Count == 0)
            return;

        double now = Time.realtimeSinceStartupAsDouble;
        MagicSkillUseDto candidate = null;
        double candidateArrival = 0d;
        var launchedRows = new List<MagicSkillLaunchedDto>(4);

        for (int i = 0; i < track.Events.Count; i++)
        {
            PendingCastEvent entry = track.Events[i];
            switch (entry.Kind)
            {
                case PendingCastEventKind.Die:
                case PendingCastEventKind.Canceled:
                    candidate = null;
                    candidateArrival = 0d;
                    launchedRows.Clear();
                    break;
                case PendingCastEventKind.Use:
                    if (entry.Use != null && entry.Use.Kind == MagicSkillUseKind.Charge)
                    {
                        int chargeElapsedMs = (int)((now - entry.ArrivalRealtime) * 1000d);
                        WeaponChargeApply.TryApplyDeferred(entity, entry.Use, chargeElapsedMs);
                        continue;
                    }

                    candidate = entry.Use;
                    candidateArrival = entry.ArrivalRealtime;
                    launchedRows.Clear();
                    break;
                case PendingCastEventKind.Launched:
                    if (candidate != null && entry.Launched != null && entry.Launched.SkillId == candidate.SkillId)
                        launchedRows.Add(entry.Launched);
                    break;
            }
        }

        if (candidate == null)
            return;

        int elapsedMs = (int)((now - candidateArrival) * 1000d);
        if (!IsCastStillRunning(candidate, elapsedMs))
            return;

        MagicSkillUseDto adjusted = elapsedMs > 0 ? candidate.CloneWithShiftedTiming(elapsedMs) : candidate;
        ApplyMagicSkillUseNow(entity, adjusted);
        for (int i = 0; i < launchedRows.Count; i++)
            ApplyMagicSkillLaunchedNow(entity, launchedRows[i]);
    }

    static bool IsCastStillRunning(MagicSkillUseDto use, int elapsedMs)
    {
        if (use == null)
            return false;
        if (use.HitTime > 0)
            return elapsedMs < use.HitTime;
        if (use.CastTime > 0)
            return elapsedMs < use.CastTime;
        return elapsedMs < 50;
    }

    void WarnUnknownMagicSkillCaster(int objectId, int skillId)
    {
        string reason;
        if (IsExpectedSpawn(objectId) || (GameWorld != null && GameWorld.IsNpcSpawnPending(objectId)))
            reason = "expected spawn state was stale";
        else if (StorageNpc.getInstance().KnowsObject(objectId))
            reason = "knownlist entry exists but entity never registered (deleted or spawn failed)";
        else
            reason = "NpcInfo/CharInfo never arrived (possible AOI/server ordering bug)";

        long key = ((long)objectId << 32) | (uint)skillId;
        double now = Time.unscaledTimeAsDouble;
        if (_unknownCasterLastWarn.TryGetValue(key, out double last) && now - last < UnknownCasterWarnIntervalSec)
        {
            _unknownCasterSuppressed.TryGetValue(key, out int suppressed);
            _unknownCasterSuppressed[key] = suppressed + 1;
            return;
        }

        _unknownCasterSuppressed.TryGetValue(key, out int priorSuppressed);
        _unknownCasterSuppressed[key] = 0;
        _unknownCasterLastWarn[key] = now;
        string suffix = priorSuppressed > 0 ? " (" + priorSuppressed + " similar warning(s) suppressed)" : string.Empty;
        Debug.LogWarning(
            "[MagicSkillUse] caster not in world objectId=" + objectId + " skillId=" + skillId + " reason=" + reason + suffix);
    }

    void ApplyMagicSkillUseNow(Entity entity, MagicSkillUseDto dto)
    {
        if (dto == null || entity == null)
            return;

        EntityWorldApply apply;
        if (!TryResolve(entity, out apply))
        {
            Debug.LogError(
                "[MagicSkillUse] dropped: no world apply objectId=" + dto.AttackerObjId +
                " skillId=" + dto.SkillId + " type=" + entity.GetType().Name);
            return;
        }

        MagicSkillUseTrace.Begin(dto.SkillId);
        try
        {
            if (dto.Kind == MagicSkillUseKind.Potion)
            {
                try
                {
                    SkillCastSound.PlayPotionUse(entity, dto);
                }
                catch (Exception sfx)
                {
                    Debug.LogWarning("[SkillCastSound] " + sfx.Message);
                }
            }

            if (MagicSkillPresentation.OpensCast(dto))
                SkillCastPipelinePacketServices.Pipeline.PrepareIncomingCast(dto);

            bool remote = entity != DomainPacketServices.LocalPlayer;
            int casterId = entity.Identity != null ? entity.Identity.Id : 0;
            bool beganRemoteCastAudio = false;
            if (remote && ShouldScheduleRemoteCastAudio(entity, dto))
            {
                try
                {
                    SkillCastSound.OnMagicSkillUse(entity, dto);
                    beganRemoteCastAudio = SkillCastEndLedger.HasUnendedAudioCast(casterId);
                }
                catch (Exception sfx)
                {
                    Debug.LogWarning("[SkillCastSound] " + sfx.Message);
                }
            }

            try
            {
                apply.OnMagicSkillUse(entity, dto);
            }
            catch
            {
                if (beganRemoteCastAudio)
                    SkillCastSound.EndCast(casterId, "apply-failed");
                throw;
            }

            if (beganRemoteCastAudio)
                RollbackRemoteCastAudioIfPipelineUnbound(casterId, dto.SkillId);
        }
        finally
        {
            MagicSkillUseTrace.End();
        }
    }

    void ApplyMagicSkillLaunchedNow(Entity entity, MagicSkillLaunchedDto dto)
    {
        if (dto == null || entity == null)
            return;

        try { SkillCastSound.OnMagicSkillLaunched(entity, dto); }
        catch (Exception sfx) { Debug.LogWarning("[SkillCastSound] launched " + sfx.Message); }

        if (dto.Hits == null || dto.Hits.Length == 0)
            return;

        HitManager hits = CombatPacketServices.Hits;
        if (hits == null)
        {
            Debug.LogError("[Skill] MagicSkillLaunched rows dropped: no HitManager casterId=" + dto.ObjectId +
                           " skillId=" + dto.SkillId);
            return;
        }

        SkillCastPipelinePacketServices.Pipeline.OnSkillHitRows(entity, dto.SkillId, dto.SkillLvl, dto.Hits);
    }
}