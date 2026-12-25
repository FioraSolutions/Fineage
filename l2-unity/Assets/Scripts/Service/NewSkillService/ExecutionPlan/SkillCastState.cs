/// <summary>Lifecycle states of <see cref="SkillCastSession"/>.</summary>
public enum SkillCastState
{
    Created = 0,
    Casting = 1,
    Released = 2,
    InFlight = 3,
    AwaitingImpact = 4,
    Completed = 5,
    Canceled = 6,
    Faulted = 7,
}
/// <summary>Why a cast ended. The first end reason recorded for a cast wins; later ends of the same cast are no-ops.</summary>
public enum SkillCastEndReason
{
    Completed = 0,
    Cancelled = 1,
    Interrupted = 2,
    CasterDied = 3,
    Superseded = 4,
    Despawned = 5,
}

/// <summary>
/// One end decision per cast, shared by the pipeline (visuals, projectiles) and SkillCastSound (audio).
/// Keyed by caster; a cast is identified by the caster's audio schedule generation, which is bumped when the cast's
/// sound starts (SkillCastSound.OnMagicSkillUse) — before the pipeline session of that cast exists.
/// <see cref="HasReleased"/> is set once, by whichever comes first: the local release (shot timer / cast bar) or
/// MagicSkillLaunched.
/// </summary>
public static class SkillCastEndLedger
{
    public sealed class CastEndRecord
    {
        public int CasterId;
        public int AudioGeneration;
        public ulong PipelineGeneration;
        public int SkillId;
        public bool HasReleased;
        public bool Ended;
        public SkillCastEndReason Reason;
        /// <summary>Non-completed end before release: pending hit / delayed / shoot parts of this cast never spawn.</summary>
        public bool SuppressPendingParts;
    }

    sealed class CasterCancelState
    {
        /// <summary>Local Escape aborted a cast; the server's MagicSkillCanceled for it has not arrived yet.</summary>
        public bool LocalAbortAwaitingServerCancel;
        /// <summary>A newer cast started after that local abort: the next MagicSkillCanceled is the stale ack.</summary>
        public bool IgnoreNextServerCancel;
    }

    static readonly System.Collections.Generic.Dictionary<int, CastEndRecord> Current =
        new System.Collections.Generic.Dictionary<int, CastEndRecord>();
    // Pipeline generations count per caster, so the key is (caster, generation).
    static readonly System.Collections.Generic.Dictionary<(int, ulong), CastEndRecord> ByPipelineGeneration =
        new System.Collections.Generic.Dictionary<(int, ulong), CastEndRecord>();
    static readonly System.Collections.Generic.Dictionary<int, CasterCancelState> CancelStates =
        new System.Collections.Generic.Dictionary<int, CasterCancelState>();

    /// <summary>Shared cast SFX channel owner (caster + audio generation); 0 = none.</summary>
    public static int CastChannelCaster { get; private set; }
    public static int CastChannelGeneration { get; private set; }
    /// <summary>Shared voice channel owner (caster + audio generation); 0 = none.</summary>
    public static int VoiceChannelCaster { get; private set; }
    public static int VoiceChannelGeneration { get; private set; }

    public static CastEndRecord CurrentOf(int casterId) =>
        casterId > 0 && Current.TryGetValue(casterId, out CastEndRecord r) ? r : null;

    public static CastEndRecord ForPipelineCast(int casterId, ulong pipelineGeneration) =>
        ByPipelineGeneration.TryGetValue((casterId, pipelineGeneration), out CastEndRecord r) ? r : null;

    /// <summary>The cast's sound starts. Returns the previous cast of this caster (may be null).</summary>
    public static CastEndRecord BeginAudioCast(int casterId, int audioGeneration, int skillId)
    {
        if (casterId <= 0)
            return null;
        Current.TryGetValue(casterId, out CastEndRecord previous);
        Current[casterId] = new CastEndRecord
        {
            CasterId = casterId,
            AudioGeneration = audioGeneration,
            SkillId = skillId,
        };
        return previous;
    }

    /// <summary>The pipeline session of the caster's current cast starts; binds the pipeline generation.</summary>
    public static CastEndRecord BindPipelineCast(int casterId, ulong pipelineGeneration, int skillId)
    {
        if (casterId <= 0)
            return null;
        CastEndRecord record = CurrentOf(casterId);
        if (record == null || record.PipelineGeneration != 0 || (record.SkillId != 0 && skillId != 0 && record.SkillId != skillId))
        {
            record = new CastEndRecord { CasterId = casterId, SkillId = skillId };
            Current[casterId] = record;
        }
        record.PipelineGeneration = pipelineGeneration;
        ByPipelineGeneration[(casterId, pipelineGeneration)] = record;
        return record;
    }

    public static void MarkReleased(int casterId)
    {
        CastEndRecord record = CurrentOf(casterId);
        if (record != null && !record.Ended)
            record.HasReleased = true;
        else if (record != null && record.Ended && record.Reason == SkillCastEndReason.Completed)
            record.HasReleased = true;
    }

    /// <summary>MagicSkillLaunched: marks release only for a live cast of the same skill (a late launch of a cancelled cast never revives it).</summary>
    public static bool MarkReleasedFromLaunched(int casterId, int skillId)
    {
        CastEndRecord record = CurrentOf(casterId);
        if (record == null || record.Ended)
            return false;
        if (record.SkillId != 0 && skillId != 0 && record.SkillId != skillId)
            return false;
        record.HasReleased = true;
        return true;
    }

    public static void TagCastChannel(int casterId)
    {
        CastEndRecord record = CurrentOf(casterId);
        CastChannelCaster = casterId;
        CastChannelGeneration = record != null ? record.AudioGeneration : 0;
    }

    public static void TagVoiceChannel(int casterId)
    {
        CastEndRecord record = CurrentOf(casterId);
        VoiceChannelCaster = casterId;
        VoiceChannelGeneration = record != null ? record.AudioGeneration : 0;
    }

    /// <summary>True when the shared cast channel plays this record's cast (or is untagged).</summary>
    public static bool CastChannelOwnedBy(CastEndRecord record) =>
        record != null && (CastChannelCaster == 0 ||
                           (CastChannelCaster == record.CasterId && CastChannelGeneration == record.AudioGeneration));

    public static bool VoiceChannelOwnedBy(CastEndRecord record) =>
        record != null && (VoiceChannelCaster == 0 ||
                           (VoiceChannelCaster == record.CasterId && VoiceChannelGeneration == record.AudioGeneration));

    public static void ClearCastChannelOwner()
    {
        CastChannelCaster = 0;
        CastChannelGeneration = 0;
    }

    public static void ClearVoiceChannelOwner()
    {
        VoiceChannelCaster = 0;
        VoiceChannelGeneration = 0;
    }

    /// <summary>Pending parts of this pipeline cast must not spawn (cancelled / interrupted / died / superseded / despawned before release).</summary>
    public static bool SuppressPendingPartsFor(int casterId, ulong pipelineGeneration)
    {
        CastEndRecord record = ForPipelineCast(casterId, pipelineGeneration);
        return record != null && record.SuppressPendingParts;
    }

    public static void NoteLocalAbort(int casterId)
    {
        if (casterId <= 0)
            return;
        CasterCancelState s = CancelStateOf(casterId);
        s.LocalAbortAwaitingServerCancel = true;
    }

    /// <summary>A new cast of the caster starts: a server cancel still owed to a locally aborted earlier cast is stale.</summary>
    public static void NoteNewCast(int casterId)
    {
        if (casterId <= 0 || !CancelStates.TryGetValue(casterId, out CasterCancelState s))
            return;
        if (s.LocalAbortAwaitingServerCancel)
        {
            s.LocalAbortAwaitingServerCancel = false;
            s.IgnoreNextServerCancel = true;
        }
    }

    /// <summary>Clears stale-ack state when a cast's audio lifecycle ends.</summary>
    public static void OnCastAudioEnded(int casterId)
    {
        if (casterId <= 0 || !CancelStates.TryGetValue(casterId, out CasterCancelState s))
            return;
        s.LocalAbortAwaitingServerCancel = false;
        s.IgnoreNextServerCancel = false;
    }

    /// <summary>True when this caster has a cast that has not been ended on the shared audio ledger.</summary>
    public static bool HasUnendedAudioCast(int casterId)
    {
        CastEndRecord record = CurrentOf(casterId);
        return record != null && !record.Ended;
    }

    public static void UnbindPipelineCast(int casterId, ulong pipelineGeneration)
    {
        if (casterId <= 0)
            return;
        ByPipelineGeneration.Remove((casterId, pipelineGeneration));
    }

    /// <summary>MagicSkillCanceled packet for the caster. True when it is the stale ack of a cast aborted locally before a newer cast started.</summary>
    public static bool ConsumeStaleServerCancel(int casterId)
    {
        if (casterId <= 0 || !CancelStates.TryGetValue(casterId, out CasterCancelState s))
            return false;
        s.LocalAbortAwaitingServerCancel = false;
        if (!s.IgnoreNextServerCancel)
            return false;
        s.IgnoreNextServerCancel = false;
        return true;
    }

    static CasterCancelState CancelStateOf(int casterId)
    {
        if (!CancelStates.TryGetValue(casterId, out CasterCancelState s))
        {
            s = new CasterCancelState();
            CancelStates[casterId] = s;
        }
        return s;
    }

    public static SkillCastEndReason ReasonFromText(string reason)
    {
        if (string.IsNullOrEmpty(reason))
            return SkillCastEndReason.Cancelled;
        string r = reason.ToLowerInvariant();
        if (r.Contains("complete"))
            return SkillCastEndReason.Completed;
        if (r.Contains("fake-death"))
            return SkillCastEndReason.Interrupted;
        if (r.Contains("die") || r.Contains("dead") || r.Contains("death"))
            return SkillCastEndReason.CasterDied;
        if (r.Contains("despawn") || r.Contains("pawn-"))
            return SkillCastEndReason.Despawned;
        if (r.Contains("supersed"))
            return SkillCastEndReason.Superseded;
        if (r.Contains("sit") || r.Contains("stun") || r.Contains("interrupt") || r.Contains("state-cancel"))
            return SkillCastEndReason.Interrupted;
        return SkillCastEndReason.Cancelled;
    }

    public static void ClearAll()
    {
        Current.Clear();
        ByPipelineGeneration.Clear();
        CancelStates.Clear();
        ClearCastChannelOwner();
        ClearVoiceChannelOwner();
    }
}
