using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer.Unity;

public sealed partial class EntityActionMachine
{
    public void Revive(Entity entity)
    {
        EntityActionPendingDeath.Cancel(entity);
        if (!IsAllowed(entity))
            return;

        entity.SetDead(false);
        if (entity.Status != null && entity.Status.GetHp() <= 0)
        {
            float maxHp = entity.Stats != null && entity.Stats.MaxHp > 0 ? entity.Stats.MaxHp : 100f;
            entity.Status.SetHp(maxHp);
        }
        EntityActionVisual.CancelMove(entity);
        Set(entity, EntityActionKind.Attack, new ReviveDto());
    }

    public void Social(Entity entity, SocialActionDto dto)
    {
        if (entity == null || dto == null)
            return;
        EntityActionVisual.PlaySocial(entity, dto.ActionId);
    }

    /// <summary>
    /// The one <c>ChangeWaitType</c> apply for every pawn (local hero and remote players): settle to the packet
    /// position, stop, play the posture visual. Sit/stand go through <see cref="PostureTracker"/>; the stand never
    /// jumps to Idle here — <see cref="CompletePostureTransition"/> does that when the stand clip ends.
    /// Server-confirmed only: the client never predicts a posture.
    /// </summary>
    public void ChangeWaitType(Entity entity, ChangeWaitTypeDto dto)
    {
        if (entity == null || dto == null)
            return;
        if (entity.IsDead() && dto.WaitType != WaitType.WT_STOP_FAKEDEATH)
            return;

        InterludeChangeWaitTypeApply.SettlePosition(entity, dto);
        EntityActionVisual.CancelMove(entity);
        EntityActionVisual.PlayWaitType(entity, dto.WaitType);

        // Action-slot bookkeeping exists only for machine-driven pawns (IsAllowed); the hero has its own state machine.
        if (!IsAllowed(entity))
            return;
        if (dto.WaitType == WaitType.WT_STOP_FAKEDEATH)
            Set(entity, EntityActionKind.Idle, null);
        else if (dto.WaitType != WaitType.WT_STANDING)
        {
            entity.ActionSlot.Write(EntityActionKind.Stop, dto, entity.ActionSlot.Target, entity.ActionSlot.Destination);
            Track(entity, EntityActionKind.Stop);
        }
    }

    /// <summary>
    /// Stand-up clip ended (<c>PlayerStateStand</c>) for the transition started at <paramref name="generation"/>.
    /// A stale generation (a newer sit, a move, death) is ignored. Otherwise every pawn returns to its wait pose and a
    /// machine-driven pawn's slot goes Idle.
    /// </summary>
    public void CompletePostureTransition(Entity entity, int generation)
    {
        if (entity == null || entity.Identity == null || entity.IsDead())
            return;
        int id = entity.Identity.Id;
        if (!PostureTracker.TryCompleteTransition(id, generation, out PostureTransition completed))
            return;
        if (completed != PostureTransition.StandingUp)
            return;

        if (ControllerPacketServices.Animations != null)
            ControllerPacketServices.Animations.PlayAnimation(id, AnimationNames.WAIT.ToString(), true);
        if (IsAllowed(entity))
        {
            entity.ActionSlot.Write(EntityActionKind.Idle, null, null, Vector3.zero);
            Track(entity, EntityActionKind.Idle);
        }
    }

    public void NotifyArrived(Entity entity)
    {
        if (!IsAllowed(entity) || entity.IsDead())
            return;

        EntityActionAttack.TryFlushDeferredRemoteMelee(entity);
        if (IsSkillOrAttack(entity.ActionSlot.Action) || ShouldHoldCombatIdle(entity))
        {
            EntitySpawnShared.LogStriderGait("arrived-ignore", entity, "reason=combat");
            return;
        }

        Entity pawn = EntityPawnLookup.PawnOf(entity);
        if (entity is UserEntity && pawn != null && entity.ActionSlot.PawnDist > 0.01f)
        {
            MagicGaitTrace.Event(entity, "NotifyArrived-pawn",
                "pawnDist=" + entity.ActionSlot.PawnDist.ToString("F2") +
                " toPawn=" + VectorUtils.Distance2D(
                    entity.transform.position, pawn.transform.position).ToString("F2") +
                " → CancelMove+PlayStandWait");
            EntityActionVisual.CancelMove(entity);
            EntityActionVisual.PlayStandWait(entity);
            string pose = entity.InCombat ? "Arrived ATKWAIT" : "Arrived WAIT";
            // EntityActionCombatLog.MarkArrivedPose(pose);
            // EntityActionCombatLog.LogCiPawn(entity,
                // pose +
                // " nick=" + EntityActionCombatLog.NameOf(entity) +
                // " nowToPawn=" + VectorUtils.Distance2D(entity.transform.position, pawn.transform.position).ToString("F2") +
                // " pawnDist=" + entity.ActionSlot.PawnDist.ToString("F2") +
                // " inCombat=" + entity.InCombat +
                // " pawn=" + EntityActionCombatLog.Describe(pawn) +
                // EntityActionCombatLog.ChaseDump(entity, pawn));
            float arrivedToPawn = VectorUtils.Distance2D(entity.transform.position, pawn.transform.position);
            // if (arrivedToPawn >= 2f)
                // EntityActionCombatLog.LogGap(entity, "Arrived KEEP_RUN_FAR", pawn);
            // CharInfoSpeedLog.LogArrive(entity, pose);
            return;
        }

        // EntityActionCombatLog.LogCiPawn(entity,
            // "Arrived→Idle nick=" + EntityActionCombatLog.NameOf(entity) +
            // " now=" + EntityActionCombatLog.Vec(entity.transform.position) +
            // " dest=" + EntityActionCombatLog.Vec(entity.ActionSlot.Destination) +
            // " pawn=" + EntityActionCombatLog.Describe(pawn) +
            // " nowToPawn=" + (pawn != null
                // ? VectorUtils.Distance2D(entity.transform.position, pawn.transform.position).ToString("F2")
                // : "-") +
            // " destToPawn=" + (pawn != null
                // ? VectorUtils.Distance2D(entity.ActionSlot.Destination, pawn.transform.position).ToString("F2")
                // : "-") +
            // " " + EntityActionCombatLog.ClassifyDest(entity.transform.position, pawn));
        Set(entity, EntityActionKind.Idle, null);
        EntityActionVisual.FlushDeferredSocialAction(entity);
    }

    public void Remove(IWorldEntity worldEntity)
    {
        Entity entity = worldEntity as Entity;
        if (entity == null)
        {
            if (worldEntity != null)
            {
                Debug.LogError(
                    "[EntityActionMachine] IWorldEntity is not an Entity — World.UnregisterObject passed a different type, so the action was not removed.");
            }

            return;
        }

        if (entity.Identity == null)
            return;

        EntityActionPendingDeath.Cancel(entity);
        L2PawnRange.ClearIgnoredPawn(entity);
        _activeIds.Remove(entity.Identity.Id);
        _active.Remove(entity);
        entity.ActionSlot.Clear();
        SocialActionLocomotionArbitration.Forget(entity.Identity.Id);
        SocialActionWeaponPresentation.Clear(entity);
    }

    public void Tick()
    {
        for (int i = _active.Count - 1; i >= 0; i--)
        {
            Entity entity = _active[i];
            if (entity == null)
            {
                _active.RemoveAt(i);
                continue;
            }

            IEntityActionProcess process;
            if (_processes.TryGetValue(entity.ActionSlot.Action, out process))
                process.Tick(entity);
        }
    }

}
