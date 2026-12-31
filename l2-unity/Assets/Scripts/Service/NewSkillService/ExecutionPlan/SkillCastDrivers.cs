using System;

/// <summary>Turns the caster toward the snapshot target at cast start; subsequent PRs wire production facing.</summary>
public interface ISkillFacingDriver
{
    void BeginCast(in SkillCastSnapshot snapshot);
    void EndCast(in SkillCastId castId);
}

/// <summary>Owns skill animation / VFX playback for one cast; can detach without canceling combat completion.</summary>
public interface ISkillVisualDirector
{
    void BeginCast(SkillCastSession session);
    void DetachAnimation(in SkillCastId castId);
    void EndCast(in SkillCastId castId, SkillCastEndReason reason);
}

/// <summary>Exactly-once authoritative damage / hit-row delivery contract for one cast.</summary>
public interface ISkillDamageGate
{
    SkillCastId CastId { get; }
    bool IsDelivered { get; }
    bool IsCanceled { get; }
    bool IsAuthorizedPending { get; }

    void NotifyRowsReceived(int atMs);
    void NotifyReleaseOrImpact(int atMs);
    void Cancel();
    void Preempt();
    void TickTimeout(int nowMs);
}