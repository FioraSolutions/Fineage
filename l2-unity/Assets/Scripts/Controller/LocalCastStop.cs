using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

/// <summary>
/// Mobius cast ↔ movement, client side. The client never stops itself on a skill press:
/// <c>Player.useMagic</c> → <c>checkUseMagicConditions</c> refuses with SystemMessage +
/// ActionFailed and the run simply continues; <c>CreatureAI.thinkCast</c> sends
/// <c>clientStopMoving(null)</c> only once the cast actually starts (target in range,
/// <c>doCast</c>). So the local hero halts here only on the server's <c>MagicSkillUse</c>
/// (<see cref="HaltForCast"/>) or a server <c>StopMove</c> — never optimistically on the press.
/// A press-side halt plus a resume-on-reject guess was tried and removed: it kept a second,
/// client-side truth about movement that desynced whenever the destination or the server leg
/// changed between press and reject. A refusal carries no movement packet at all (Mobius
/// ActionFailed only), so no client compensation is needed — the run simply goes on.
/// </summary>
public static class LocalCastStop
{
    /// <summary>
    /// Clears the local move order and the locomotion state so the pawn stands still at once.
    /// Safe to call repeatedly; a no-op when the hero is not moving.
    /// </summary>
    public static void Halt()
    {
        PlayerController found = ControllerPacketServices.Player;
        if (found == null)
            return;

        IPlayerPawn player = found;
        if (!player.RunningToDestination)
            return;

        player.StopMove();
    }

    /// <summary>
    /// Stops locomotion toward a queued click/keyboard destination and returns the state machine to idle.
    /// Used for cast halt, geodata blocks, and authority position snaps — not for attack wind-up.
    /// </summary>
    public static void HaltQueuedLocomotion()
    {
        LocalPathWaypointQueue.Clear();
        Halt();

        PlayerStateMachine machine = PlayerStatePacketServices.PlayerState;
        if (machine == null)
            return;

        if (machine.State == PlayerState.RUNNING || machine.State == PlayerState.WALKING)
        {
            machine.NotifyEvent(Event.ARRIVED);
            machine.ChangeIntention(Intention.INTENTION_IDLE);
        }

        machine.IsMoveToPawn = false;
    }

    /// <summary>
    /// The cast really started (server <c>MagicSkillUse</c>): stop the hero and drop the queued
    /// destination so the cast animation starts from a standing pose.
    /// </summary>
    public static void HaltForCast()
    {
        HaltQueuedLocomotion();
    }

    /// <summary>
    /// Mobius <c>stopMove</c> before <c>doAttack</c>: the pawn stands still as the swing starts,
    /// for every weapon. Does not flip the intention to idle — the attack intention is entering.
    /// </summary>
    public static void HaltForAttack()
    {
        PlayerController found = ControllerPacketServices.Player;
        if (found != null)
        {
            IPlayerPawn player = found;
            player.StopMove();
        }

        PlayerStateMachine machine = PlayerStatePacketServices.PlayerState;
        if (machine == null)
            return;

        string fromState = machine.State.ToString();
        if (machine.State == PlayerState.RUNNING || machine.State == PlayerState.WALKING)
            machine.NotifyEvent(Event.ARRIVED);

        machine.IsMoveToPawn = false;

        PlayerEntity local = DomainPacketServices.LocalPlayer;
        if (local != null)
            CombatDiagHooks.OnChaseHaltForAttack(local, "halt-for-attack", fromState);
    }
}

/// <summary>
/// Client copy of the server's skill reuse timers and per-skill MP costs, fed by the local
/// MagicSkillUse (reuse delay) and SkillList (remaining reuse / learned level). Used only to
/// decide whether the skillbar greys a press with "not ready yet" before the zone answers.
///
/// Mobius Player.useMagic: a skill on reuse (or unaffordable) is refused with SystemMessage +
/// ActionFailed and the hero is never stopped, so the run goes on. The client never halts on a
/// press (see <see cref="LocalCastStop"/>), so this copy only drives the grey-out, never movement.
/// </summary>
public static class LocalSkillReuse
{
    // Press-side slack: a press a little before the server timer runs out is still refused by the zone, so treat
    // the tail of the reuse window as "still on reuse" for the grey-out. A press that lands just after the real
    // end is fine either way: MagicSkillUse halts the hero through MagicSkillPresentation.
    const long EarlyPressSlackMs = 250;

    static readonly object Gate = new object();
    static readonly Dictionary<int, long> ReadyAtMs = new Dictionary<int, long>();

    static long NowMs => Stopwatch.GetTimestamp() * 1000L / Stopwatch.Frequency;

    /// <summary>Starts (or restarts) the reuse window for <paramref name="skillId"/>. Thread-safe.</summary>
    public static void Begin(int skillId, long reuseMs)
    {
        if (skillId <= 0)
            return;

        lock (Gate)
        {
            if (reuseMs <= 0)
            {
                ReadyAtMs.Remove(skillId);
                return;
            }

            ReadyAtMs[skillId] = NowMs + reuseMs;
        }
    }

    /// <summary>True while the server would refuse <paramref name="skillId"/> with skill_reuse.</summary>
    public static bool IsOnReuse(int skillId)
    {
        lock (Gate)
        {
            if (!ReadyAtMs.TryGetValue(skillId, out long readyAt))
                return false;

            if (NowMs + EarlyPressSlackMs < readyAt)
                return true;

            ReadyAtMs.Remove(skillId);
            return false;
        }
    }

    static readonly Dictionary<int, int> LearnedLevel = new Dictionary<int, int>();

    /// <summary>Learned level per skill, from SkillList. Used for the local MP check before a press.</summary>
    public static void NoteLevel(int skillId, int level)
    {
        if (skillId <= 0)
            return;
        lock (Gate)
            LearnedLevel[skillId] = level;
    }

    /// <summary>
    /// Mobius Skill.checkCondition / Creature.doCast: not enough MP is refused with SystemMessage NOT_ENOUGH_MP +
    /// ActionFailed and the hero keeps moving, same as a reuse refusal. False when MP or the cost is unknown.
    /// </summary>
    public static bool LacksMp(int skillId)
    {
        int level;
        lock (Gate)
        {
            if (!LearnedLevel.TryGetValue(skillId, out level))
                return false;
        }

        ISkillgrpLookup table = TablePacketServices.SkillGrps;
        PlayerEntity player = DomainPacketServices.LocalPlayer;
        if (table == null || player == null || player.Status == null)
            return false;

        Skillgrp skill = table.GetSkill(skillId, level > 0 ? level : 1);
        if (skill == null || skill.MpConsume <= 0)
            return false;

        return player.Status.GetMp() < skill.MpConsume;
    }

    /// <summary>True when the zone will refuse the press (reuse or not enough MP) — grey-out only, never movement.</summary>
    public static bool WillBeRefused(int skillId) => IsOnReuse(skillId) || LacksMp(skillId);

    public static void Clear()
    {
        lock (Gate)
        {
            ReadyAtMs.Clear();
            LearnedLevel.Clear();
        }
    }
}
