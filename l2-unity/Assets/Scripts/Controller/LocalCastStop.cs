using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

/// <summary>
/// Mobius <c>CreatureAI.thinkCast</c> / <c>Player.useMagic</c> → <c>clientStopMoving(null)</c>:
/// the caster halts on the spot the instant a cast is requested or confirmed.
///
/// The server already halts its authoritative timed move in <c>StopForCast</c> and (by design)
/// sends nothing back to the caster, expecting the client to stop on <c>MagicSkillUse</c>.
/// Blocking new input through <see cref="CastMoveLock"/> alone is not enough: the local
/// <see cref="PlayerController"/> keeps stepping toward its old destination, so the client
/// drifts ahead of the server's cast halt. Halt on cast press / MagicSkillUse — not on every
/// PositionCorrection (that left run-in-place while the zone MoveState leg was still active).
/// </summary>
public static class LocalCastStop
{
    // A cast ordered out of range is answered with a MoveState: the zone itself walks the hero to cast range
    // (Mobius thinkCast -> moveToPawn) and only stops it when the cast starts. Every further press of the same
    // skill during that walk is silent on the zone side, so stopping the local pawn on it left the run animation
    // on the spot while the server kept moving the hero.
    static bool _castOrdered;
    static bool _castApproach;

    /// <summary>
    /// Press-side stop for a cast request. Halts the hero like Mobius useMagic unless the hero is already being
    /// walked to cast range by the zone for an earlier press. Returns true when the pawn was halted.
    /// </summary>
    public static bool OnCastOrdered()
    {
        PlayerController found = ControllerPacketServices.Player;
        IPlayerPawn player = found;
        bool moving = found != null && player.RunningToDestination;
        if (!ShouldHaltOnPress(moving))
            return false;

        Halt();
        return true;
    }

    /// <summary>Decision and bookkeeping of <see cref="OnCastOrdered"/>, independent of the scene.</summary>
    public static bool ShouldHaltOnPress(bool heroMoving)
    {
        if (_castApproach && heroMoving)
            return false;

        _castApproach = false;
        _castOrdered = true;
        return true;
    }

    /// <summary>The zone sent the local hero a MoveState: if a cast is pending it is the walk to cast range.</summary>
    public static void OnServerMove()
    {
        if (_castOrdered)
            _castApproach = true;
    }

    /// <summary>The cast started (MagicSkillUse) or the player took over with a click / key move.</summary>
    public static void OnCastResolved()
    {
        _castOrdered = false;
        _castApproach = false;
    }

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
    /// Stops the hero and drops the queued click/keyboard destination, then lets the state
    /// machine fall back to idle so the cast animation starts from a standing pose.
    /// </summary>
    public static void HaltForCast()
    {
        OnCastResolved();
        Halt();

        PlayerStateMachine machine = PlayerStatePacketServices.PlayerState;
        if (machine == null)
            return;

        if (machine.State == PlayerState.RUNNING || machine.State == PlayerState.WALKING)
        {
            machine.NotifyEvent(Event.ARRIVED);
            machine.ChangeIntention(Intention.INTENTION_IDLE);
        }

        // A queued MoveToPawn chase would otherwise resume the run after the cast.
        machine.IsMoveToPawn = false;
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

        if (machine.State == PlayerState.RUNNING || machine.State == PlayerState.WALKING)
            machine.NotifyEvent(Event.ARRIVED);

        machine.IsMoveToPawn = false;
    }
}

/// <summary>
/// Client copy of the server's skill reuse timers, fed by the local MagicSkillUse (reuse delay) and SkillList
/// (remaining reuse). Used only to decide whether a skill press may stop the hero before the zone answers.
///
/// Mobius Player.useMagic: a skill on reuse is refused with SystemMessage "%s is not available at this time" +
/// ActionFailed and the hero is never stopped, so the run goes on. Halting locally on such a press froze the
/// client pawn (run animation on the spot) while the server kept moving it, and the next correction teleported it
/// forward.
/// </summary>
public static class LocalSkillReuse
{
    // Press-side slack: a press a little before the server timer runs out is still refused by the zone, so treat
    // the tail of the reuse window as "still on reuse" and keep running. A press that lands just after the real end
    // is fine either way: MagicSkillUse halts the hero through MagicSkillPresentation.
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

    /// <summary>True when the zone will refuse the press without stopping the run (reuse or not enough MP).</summary>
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
