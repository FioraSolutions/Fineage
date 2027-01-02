using UnityEngine;

public partial class EntityActionVisual
{
    public static void PlayDeath(Entity entity, bool alreadyCorpse = false)
    {
        if (entity == null)
            return;

        if (CombatTrace.Enabled)
        {
            int deathId = entity.Identity != null ? entity.Identity.Id : 0;
            CombatTrace.Write("anim.death", "id=" + deathId + " corpse=" + alreadyCorpse + " sinceDieMs=" + CombatTrace.SinceDieMs(deathId));
        }
        bool wasDead = entity.GetDead();
        entity.SetDead(true);
        if (alreadyCorpse)
            NpcCorpseCharacterControllerLifeSync.OnCorpseLanded(entity);
        // [agent 1] A death of a living entity is a NEW death: any held-corpse flag left on its slot belongs to an earlier
        // life or a stale pooled Animator, and must not make this death skip its clip (IsCreatureDeathVisualActive).
        if (!wasDead && !alreadyCorpse)
        {
            if (entity.ActionSlot != null)
                entity.ActionSlot.DeathPoseHeld = false;
            NetworkAnimationController deathAnim = entity.GetAnimatorController();
            deathAnim?.ClearDeathPoseHoldForNewDeath();
        }
        // One death per life: the pipeline plays the pawn's cry once; a monster's death sounds are authored on its
        // death clip and are let through once per death (AnimNotifyPlayback -> AllowClipSound).
        CombatPipelineRuntime.OnDeath(entity, alreadyCorpse);
        if (!CanPlayAnim(entity))
            return;

        if (entity is UserEntity user)
        {
            if (!alreadyCorpse && IsPlayingDeath(entity))
                return;
            PlayUserDeath(user, alreadyCorpse);
            return;
        }

        if (!UsesCreatureAnim(entity) || entity.Identity == null)
            return;

        // Terminal: clip or held corpse pose already up — do not CrossFade again.
        if (IsCreatureDeathVisualActive(entity))
            return;

        // Combat can leave animator.speed / patkspd at 0; death SMB needs a live clock.
        NetworkAnimationController nac = entity.GetAnimatorController();
        if (nac != null)
        {
            nac.SetPAtkSpeed(1f);
            AnimPlayback.RestoreAnimatorSpeed(nac);
        }

        string deathState = entity.Identity != null && entity.Identity.InWater
            ? PlayerSwimAnim.SwimDeath
            : AnimationNames.DEAD.ToString();
        TryPlayCreatureAnim(entity, deathState);
    }
}
