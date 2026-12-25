using UnityEngine;
using System;

public static partial class MagicSkillPresentation
{
    public static void PresentLocal(Entity entity, MagicSkillUseDto dto)
    {
        if (entity == null || dto == null)
            return;

        switch (dto.Kind)
        {
            case MagicSkillUseKind.Charge:
                EntityActionSkill.TryApplyWeaponCharge(entity, dto);
                return;
            case MagicSkillUseKind.Potion:
                SetupDurationHelper.PlayPotionEffect(entity, dto);
                return;
            case MagicSkillUseKind.Presentation:
                InterludePacketPresentationApply.Apply(entity, dto);
                return;
            case MagicSkillUseKind.Toggle:
                // Interlude toggle: the client applies it and only redraws the toggle marker. Toggles carry no animation,
                // no cast bar, no cast/shot art and no hero voice (the skillsoundgrp table has no row for them).
                return;
        }

        // PresentLocal runs only for the local player (PlayerWorldApply.OnMagicSkillUse), whose prefab carries the
        // PlayerStateMachine that binds itself on Awake; a cast of the hero with none bound is a broken setup, not a state.
        if (PlayerStatePacketServices.PlayerState == null)
            throw new InvalidOperationException(
                "[MagicSkills] PresentLocal of the local player skillId=" + dto.SkillId + " level=" + dto.SkillLvl +
                " with no PlayerStateMachine bound (PlayerStatePacketServices.PlayerState)");

        // The cast lease and hold were opened for this caster at the one MagicSkillUse entry (WorldPacketApply.MagicSkillUse →
        // OpenCast), the same for every caster (#2226 5b S5); the hero adds only its own stop and bar here.
        LocalCastStop.HaltForCast();

        SkillCastSound.OnMagicSkillUse(entity, dto);

        if (entity == DomainPacketServices.LocalPlayer)
        {
            // The bar runs the whole cast: Mobius SetupGauge(BLUE, skillTime) (Creature.java:1994), not the hit moment.
            try { CastBarOverlay.Begin(dto.CastTime, dto.SkillId); }
            catch (System.Exception bar) { Debug.LogWarning("[CastBar] " + bar.Message); }
        }

        // A Cast always carries its skillgrp row: Classify refuses a non-catalog skill without one.
        Skillgrp grp = dto.SkillGrp;
        bool isMagic = SkillExecutionPlanResolver.PlayerCastKindOf(dto) == SkillPlanKind.Magic;
        Debug.Log(
            "[CastSync] CAST.begin skill=" + dto.SkillId +
            " lv=" + dto.SkillLvl +
            " hitMs=" + dto.HitTime +
            " target=" + dto.TargetId +
            " grp=" + (grp != null) +
            " anim=[" + (grp != null ? grp.Animation : "-") + "]" +
            " intention=" + (isMagic ? "MAGIC" : "PHYS") +
            " t0=" + Time.realtimeSinceStartup.ToString("F3"));
        PlayerStatePacketServices.PlayerState.ChangeIntention(
            isMagic ? Intention.INTENTION_MAGIC_ATTACK : Intention.INTENTION_PHYSICAL_SKILLS_ATTACK,
            dto);
    }

    /// <summary>
    /// Opens the local cast of <paramref name="dto"/>: the gameplay cast lease first, then the animation hold bound to the
    /// MagicSkillUse. Checked before anything opens: a duplicate presentation throws and opens nothing (no unbound hold is
    /// left current), and a missing caster id throws from <see cref="CastLease.Begin"/> naming it, with no dangling hold.
    /// </summary>
    /// <summary>
    /// True when <paramref name="dto"/> is a cast that holds a lease and an animation hold (#2226 5b S5): not a weapon
    /// charge, a potion, a packet-presentation skill or an Interlude toggle — the same kinds every caster's presentation
    /// skips. The one rule, read by the one MagicSkillUse entry for every caster.
    /// </summary>
    public static bool OpensCast(MagicSkillUseDto dto) => dto.Kind == MagicSkillUseKind.Cast;

    public static void OpenCast(MagicSkillUseDto dto)
    {
        dto.RequireCastHoldUnbound();
        EntityHandle caster = RequireCasterPawn(dto.AttackerObjId);

        // The gameplay cast lease (#2226): until the server's whole cast, MagicSkillUse.CastTime = Mobius skillTime = hit + cool
        // (Creature.java:1809-1815, sent :1943; casting ends in onMagicFinalizer :5872-5892), not until the animation run ends.
        // Everything that can throw has run by now (the unbound check, the one caster check and the caster's pawn above); the
        // lease and the hold re-run the same caster check on an id already accepted, and are otherwise plain field writes,
        // so a failed open can never leave a lease or hold behind.
        CastLease.Begin(dto.AttackerObjId, dto.CastTime);
        dto.BindCastHold(AnimChannel.Begin(AnimChannel.Kind.Cast, caster));
    }

    /// <summary>
    /// The pawn generation that casts <paramref name="objectId"/>'s MagicSkillUse (#2226 5b): the hold belongs to it, not to a
    /// bare objectId, so a respawn of the same id never owns the old cast's hold. The one caster check
    /// (<see cref="EntityHandle.RequireObjectId"/>) runs first; a caster with no registered pawn is missing data and throws
    /// naming the objectId.
    /// </summary>
    static EntityHandle RequireCasterPawn(int objectId)
    {
        EntityHandle.RequireObjectId(objectId, "MagicSkillUse");
        IAnimationManager animations = AnimationPacketServices.Animations;
        if (animations == null)
            throw new System.InvalidOperationException(
                "[CastSync] MagicSkillUse of objectId=" + objectId + " opened with no animation manager bound (AnimationPacketServices.Animations)");
        if (!animations.TryGetEntityHandle(objectId, out EntityHandle caster))
            throw new System.InvalidOperationException(
                "[CastSync] MagicSkillUse of objectId=" + objectId + " has no registered pawn (IAnimationManager.RegisterController)");
        return caster;
    }

    /// <summary>
    /// Releases only the animation hold (<see cref="AnimChannel"/>) this run took. It does NOT end the cast lease
    /// (<see cref="CastLease"/>, the move lock) and does not touch the cast bar: those belong to the server cast and end
    /// at its deadline or through <see cref="CancelCastChannel"/> / <see cref="ReleaseCaster"/>. The cast slot is
    /// global: only the holder whose stamp is still current releases; a stale handle means a newer
    /// cast owns the channel, so it is a no-op.
    /// </summary>
    /// <returns>true when this call released the animation hold.</returns>
    public static bool ReleaseCastChannel(in AnimChannel.Handle handle)
    {
        bool released = AnimChannel.End(handle);
        if (!released)
            return false;

        // Only the animation hold: the cast lease (move lock) waits for the server deadline or an authoritative
        // cancel, so a run that ends early, is preempted or is cut by a watchdog never frees or roots the hero (#2226).
        LogEnd(true);
        return true;
    }

    /// <summary>
    /// The one release of everything a caster holds for its cast: the cast lease (move lock), the animation hold and the cast
    /// bar. Every authoritative end goes through it — <see cref="CancelCastChannel"/> (MagicSkillCanceled, Escape, sit,
    /// fake death, state cancel) and the pawn teardown of <c>BaseAnimationManager</c> (despawn, and a new model/session
    /// registering the same objectId). Addressed by owner objectId: another caster's lease and hold are not ours.
    /// </summary>
    /// <returns>true when this call ended a live lease or hold of <paramref name="objectId"/>.</returns>
    public static bool ReleaseCaster(int objectId, string reason) =>
        ReleaseCaster(objectId, SkillCastEndLedger.ReasonFromText(reason), reason);

    public static bool ReleaseCaster(int objectId, SkillCastEndReason endReason, string reason)
    {
        // Ownership is read first: once the run's await is ended (by the caller, after this returns) the run exits and
        // releases its own hold, and the slot no longer says who owned it.
        bool ownsChannel = AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, objectId);
        // The cast lease is ended on its own owner check, not inside the channel check: the run may already have
        // released the animation hold (completed early / preempted) while the server cast is still live (#2226).
        bool endedLease = CastLease.End(objectId);
        // Every channel slot of the pawn goes, whatever kind it holds and whichever generation opened it: the one retire path
        // (BaseAnimationManager.RetirePawn: despawn and a new model of the same objectId) leaves a respawned pawn a free channel.
        AnimChannel.ClearPawn(objectId);
        if (ownsChannel || endedLease)
        {
            Debug.Log(
                "[CastSync] CAST.cancel channel objectId=" + objectId +
                " reason=" + reason +
                " channel=" + ownsChannel +
                " lease=" + endedLease +
                " t=" + Time.realtimeSinceStartup.ToString("F3"));
            CastBarOverlay.Cancel();
            // (audio end is below, outside the lease/hold condition)
            TearDownCastMotionGraph(objectId);
        }

        // Audio end never depends on the lease / hold: the pipeline session releases both before the cast's run exits,
        // so on cancel / interrupt / death / despawn they are often already gone here. The ledger decides by
        // (reason, hasReleased) and channel ownership; an already-ended cast is a no-op (first reason wins).
        SkillCastSound.EndCastWithReason(objectId, endReason, reason);

        return ownsChannel || endedLease;
    }

    static void TearDownCastMotionGraph(int objectId)
    {
        IAnimationManager animations = AnimationPacketServices.Animations;
        if (animations == null)
            return;
        IAnimationController controller = animations.GetRegisteredController(objectId);
        BaseAnimationController body = controller as BaseAnimationController;
        body?.TearDownCastMotionGraph();
    }

    /// <summary>
    /// Authoritative cancel of <paramref name="objectId"/>'s cast, not a run exit: the zone said
    /// <c>MagicSkillCanceled</c>, Escape asked to drop the cast, a pose/stun/death interrupted it, or
    /// the owner despawned. The cancel is addressed by the run's <b>owner objectId</b>, never "the
    /// local player": a watcher receives <c>MagicSkillCanceled</c> for any caster in view, and cutting
    /// the local cast because someone else's cast ended would break a live skill. It takes no entity
    /// lookup — the channel records its owner, so a cancel for another entity is simply not ours.
    ///
    /// The owner's awaited phase ends as <see cref="PhaseAwaitResult.Cancelled"/>; its run then exits
    /// once through its single exit, and the hold release there is a no-op on the already-dropped
    /// slot. Never use this from a run that may have been replaced — that is a hold release.
    /// </summary>
    /// <returns>true when this call dropped the channel (this entity owned it).</returns>
    public static bool CancelCastChannel(int objectId, string reason) => EndCaster(objectId, PhaseAwaitResult.Cancelled, reason);

    /// <summary>
    /// The caster died (Die packet; Mobius Creature.doDie, Creature.java:2451): the same end as
    /// <see cref="CancelCastChannel"/> — cast lease, hold and track — with the run's final transition Dead.
    /// </summary>
    public static bool CasterDied(int objectId)
    {
        // Death always ends this caster's throw voice, even when the cast lease/hold is already gone (the throw line
        // outlives the release by ~0.1-0.2 s), so it never overlaps the death voice.
        SkillCastSound.OnCasterDied(objectId);
        return EndCaster(objectId, PhaseAwaitResult.Dead, "die");
    }

    /// <summary>The one outside end of a caster's cast (cancel or death): lease and hold released, the run's track ended with <paramref name="cause"/>.</summary>
    static bool EndCaster(int objectId, PhaseAwaitResult cause, string reason)
    {
        // Ownership is read BEFORE the awaited phase is ended (inside ReleaseCaster): ending it resumes the run, which exits
        // and releases its own hold, so afterwards the slot no longer says who owned it.
        bool released = ReleaseCaster(objectId, reason);

        // The run awaiting this pawn's phase leaves its chain either way; leaving it awaiting would
        // hang it forever. The await returns Cancelled, the run exits once as a cancelled cast; its
        // own release is a no-op on the slot already dropped above.
        // The cancel is addressed to this pawn's current generation only (CancelAnimationTrack): a
        // late cancel for a despawned pawn cannot end the phase of a respawned one with the same id.
        IAnimationManager animations = AnimationPacketServices.Animations;
        if (animations != null && animations.TryGetEntityHandle(objectId, out EntityHandle entity))
            animations.CancelAnimationTrack(entity, cause, reason);
        return released;
    }

    /// <summary>
    /// The hero is rooted while a cast lease of the CURRENT local player is live. Owner-scoped: a lease of another caster
    /// (or of a previous session's character) never roots the player who is local now.
    /// </summary>
    public static bool IsLocalCastLocked
    {
        get
        {
            PlayerEntity local = DomainPacketServices.LocalPlayer;
            return local != null && local.Identity != null && CastMoveLock.IsLockedFor(local.Identity.Id);
        }
    }

    /// <summary>
    /// The local player is mid-cast for the UI (Escape, hotbar): rooted by the cast lease, or presenting the cast clip.
    /// Owner-scoped like <see cref="IsLocalCastLocked"/>: another caster's hold never reads as the hero casting.
    /// </summary>
    public static bool IsLocalCasting
    {
        get
        {
            PlayerEntity local = DomainPacketServices.LocalPlayer;
            if (local == null || local.Identity == null)
                return false;
            int id = local.Identity.Id;
            return CastMoveLock.IsLockedFor(id) || AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, id);
        }
    }

    /// <summary>
    /// The end of a net session (<c>NetSession.OnDestroy</c>: restart to char select, zone disconnect, quit): a session's
    /// cast state must not outlive it. The cast lease, the cast animation hold and the cast bar are static, so without this a
    /// stale lease would root a later session's character that gets the same objectId. The one session-level release; the
    /// per-pawn one is <see cref="ReleaseCaster"/>.
    /// </summary>
    public static void EndSession()
    {
        CastLease.Clear();
        AnimChannel.Clear();
        CastBarOverlay.Cancel();
    }

    static void LogEnd(bool released)
    {
        float barRem = CastBarOverlay.Remaining01;
        Debug.Log(
            "[CastSync] CAST.end channel t=" + Time.realtimeSinceStartup.ToString("F3") +
            " barRemainPct=" + (barRem < 0f ? -1f : barRem * 100f).ToString("F0") +
            " released=" + released);
    }

    /// <summary>
    /// Abort the cast the local player is presenting, exactly as the zone's <c>MagicSkillCanceled</c> does
    /// (<c>player.abortCast()</c>): cast bar, pending skill swing rows, cast clip and the state machine's CANCEL all
    /// end together. Input (Escape → <c>RequestTargetCanceld</c>) and the server's answer go through the same point so
    /// the two can never disagree about whether a cast is in flight.
    /// </summary>
    public static void AbortLocalCast() => AbortLocalCast(false);

    /// <param name="serverAck">true when called for the server's MagicSkillCanceled (not the local Escape).</param>
    public static void AbortLocalCast(bool serverAck)
    {
        Entity local = DomainPacketServices.LocalPlayer;
        CastBarOverlay.Cancel();
        if (local?.Identity != null)
        {
            int casterId = local.Identity.Id;
            bool hadUnendedCast = SkillCastEndLedger.HasUnendedAudioCast(casterId) ||
                                  AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, casterId) ||
                                  CastLease.IsHeldBy(casterId) ||
                                  (SkillCastPipelinePacketServices.Pipeline != null &&
                                   SkillCastPipelinePacketServices.Pipeline.HasLiveCast(casterId));
            SkillCastPipelinePacketServices.Pipeline.CancelCast(casterId, "abort-local");
            CancelCastChannel(casterId, "abort-local");
            if (!serverAck && hadUnendedCast)
                SkillCastEndLedger.NoteLocalAbort(casterId);
        }
        CombatPacketServices.Facing?.EndFollowLocal("cast-aborted");
        if (PlayerStatePacketServices.PlayerState != null)
            PlayerStatePacketServices.PlayerState.NotifyEvent(Event.CANCEL);
    }
}
