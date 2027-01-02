using UnityEngine;

public sealed partial class EntityActionAttack : IEntityActionProcess
{
    public void Enter(Entity entity, object payload)
    {
        if (entity == null || entity.IsDead())
            return;

        if (payload is ReviveDto)
        {
            EntityActionVisual.CancelMove(entity);
            EntityActionVisual.PlayRevive(entity);
            return;
        }

        if (payload is AttackDto attack)
        {
            if (attack.TargetId <= 0)
            {
                EntityActionVisual.CancelMove(entity);
                entity.ActionSlot.AttackSwingId++;
                EntityActionVisual.PlayMeleeAttack(entity);
                CombatPacketServices.Hits?.ArmRemoteMeleeHit(entity, null, attack);
                return;
            }

            Entity target = ControllerPacketServices.GameWorld != null
                ? ControllerPacketServices.GameWorld.GetEntityNoLockSync(attack.TargetId)
                : null;
            if (target == null || target == entity)
            {
                // EntityActionCombatLog.LogIfWatch(entity, target,
                    // "Attack.Enter SKIP swing attacker=" + EntityActionCombatLog.NameOf(entity) +
                    // " target=" + EntityActionCombatLog.NameOf(target) +
                    // " targetNull=" + (target == null));
                return;
            }

            bool catchingUp = ShouldPreserveChaseLocomotion(entity, attack.AttackerPos);
            if (!catchingUp)
                EntityActionVisual.CancelMove(entity);

            entity.InCombat = true;
            entity.AttackTarget = target.transform;
            entity.ActionSlot.Target = target;
            // CharInfoMoveBudgetLog.Compare(entity, "ATK", target, attack.AttackerPos, true);
            L2PawnRange.TrySnapUserToPacket(
                entity,
                attack.AttackerPos,
                "Attack pos",
                preserveVisualWhenFar: catchingUp);
            if (!catchingUp)
                CombatPacketServices.EnsureFacing().TurnOnce(entity.Identity.Id, entity.transform, target.transform);
            // EntityActionCombatLog.Watch(entity);
            // EntityActionCombatLog.LogCiPawn(entity,
                // "Attack.Enter nick=" + EntityActionCombatLog.NameOf(entity) +
                // " target=" + EntityActionCombatLog.Describe(target) +
                // " dist2d=" + VectorUtils.Distance2D(entity.transform.position, target.transform.position).ToString("F2") +
                // " now=" + EntityActionCombatLog.Vec(entity.transform.position) +
                // " pawnPos=" + EntityActionCombatLog.Vec(target.transform.position) +
                // " dest=" + EntityActionCombatLog.Vec(entity.ActionSlot.Destination) +
                // " destToPawn=" + VectorUtils.Distance2D(entity.ActionSlot.Destination, target.transform.position).ToString("F2") +
                // " " + EntityActionCombatLog.ClassifyDest(entity.transform.position, target) +
                // EntityActionCombatLog.AttackDump(entity, target));
            // EntityActionCombatLog.LogIfWatch(entity, target,
                // "Attack.Enter PLAY atk01 attacker=" + EntityActionCombatLog.Describe(entity) +
                // " target=" + EntityActionCombatLog.Describe(target));
            // CharInfoSpeedLog.LogAttack(entity, target);
            float atkDist = VectorUtils.Distance2D(entity.transform.position, target.transform.position);
            CombatDiagHooks.OnMeleeAttackStart(entity, target, atkDist);
            // if (atkDist >= 2f)
                // EntityActionCombatLog.LogGap(entity, "Attack FAR", target,
                    // " dist2d=" + atkDist.ToString("F2") +
                    // " pktAtk=" + EntityActionCombatLog.Vec(attack.AttackerPos) +
                    // " pktAtkToPawn=" + VectorUtils.Distance2D(attack.AttackerPos, target.transform.position).ToString("F2") +
                    // " pktAtkToNow=" + VectorUtils.Distance2D(attack.AttackerPos, entity.transform.position).ToString("F2"));
            entity.ActionSlot.AttackSwingId++;
            if (!catchingUp)
                EntityActionVisual.PlayMeleeAttack(entity);

            var hits = CombatPacketServices.Hits;
            if (hits != null)
                hits.ArmRemoteMeleeHit(entity, target, attack);
        }
    }

    static bool ShouldPreserveChaseLocomotion(Entity entity, Vector3 wireAttackerPos)
    {
        if (entity == null || entity.Identity == null || !EntityActionVisual.UsesCreatureAnim(entity))
            return false;
        if (ControllerPacketServices.Moves == null)
            return false;

        bool locomoting = ControllerPacketServices.Moves.IsMoving(entity.Identity.Id) ||
            entity.ActionSlot.Action == EntityActionKind.Move;
        if (!locomoting)
            return false;

        float drift = VectorUtils.Distance2D(entity.transform.position, wireAttackerPos);
        return drift > L2PawnRange.AdjustSkipMetersStatic();
    }

    public void Tick(Entity entity)
    {
        if (entity == null || entity.IsDead())
            return;

        UserEntity user = entity as UserEntity;
        if (user != null && user.IsAttackVisualPlaying())
            return;
        if (user != null)
        {
            NetworkAnimationController nac = user.GetAnimatorController();
            Animator animator = nac != null ? nac.GetAnimator() : null;
            if (PlayerBasicAttackAnim.IsSwingPlaying(animator, 0.90f))
                return;
        }

        Entity target = entity.ActionSlot.Target;
        if (target == null && entity.AttackTarget != null)
            target = entity.AttackTarget.GetComponent<Entity>();
        if (target != null && target.IsDead())
        {
            if (EntityActionVisual.UsesCreatureAnim(entity))
                return;
            if (EntityActionPacketServices.Actions != null)
                EntityActionPacketServices.Actions.CancelAttackKeepStance(entity);
            return;
        }

        if (user == null || !user.ShouldReturnFromAttack())
            return;

        // EntityActionCombatLog.LogCiPawn(entity,
            // "Attack.Tick→Idle nick=" + EntityActionCombatLog.NameOf(entity) +
            // EntityActionCombatLog.IdleFromSwingDump(entity));
        user.ClearAttackVisual();
        if (EntityActionPacketServices.Actions != null)
            EntityActionPacketServices.Actions.Set(entity, EntityActionKind.Idle, null);
    }
}
