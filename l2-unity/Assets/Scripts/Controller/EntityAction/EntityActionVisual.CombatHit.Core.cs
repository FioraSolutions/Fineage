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
        entity.SetDead(true);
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
            nac.SetAnimatorSpeed(1f);
        }

        TryPlayCreatureAnim(entity, AnimationNames.DEAD.ToString());
    }
}
