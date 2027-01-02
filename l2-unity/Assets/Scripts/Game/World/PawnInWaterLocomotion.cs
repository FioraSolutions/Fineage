/// <summary>
/// Switches player/NPC locomotion clips to swim overrides when <see cref="EntityIdentity.InWater"/> is set.
/// </summary>
public static class PawnInWaterLocomotion
{
    public static void RefreshPose(Entity entity)
    {
        if (entity?.Identity == null || ControllerPacketServices.Animations == null)
            return;

        if (!entity.Identity.InWater)
        {
            RefreshGroundPose(entity);
            return;
        }

        if (entity.IsDead())
            return;

        bool moving = entity.Identity.Id != 0
            && MoveAllCharactersPacketServices.BoundMoves != null
            && MoveAllCharactersPacketServices.BoundMoves.IsMoving(entity.Identity.Id);

        if (entity is UserEntity)
        {
            string request = moving
                ? (entity.Running ? AnimationNames.RUN.ToString() : AnimationNames.WALK.ToString())
                : AnimationNames.WAIT.ToString();
            ControllerPacketServices.Animations.PlayAnimation(entity.Identity.Id, request, true);
            return;
        }

        if (EntityActionVisual.UsesCreatureAnim(entity))
        {
            string state = PlayerSwimAnim.CreatureLocomotionState(moving);
            EntityActionVisual.TryPlayCreatureAnim(entity, state);
        }
    }

    static void RefreshGroundPose(Entity entity)
    {
        if (entity.IsDead())
            return;

        bool moving = entity.Identity.Id != 0
            && MoveAllCharactersPacketServices.BoundMoves != null
            && MoveAllCharactersPacketServices.BoundMoves.IsMoving(entity.Identity.Id);

        if (entity is UserEntity)
        {
            string request = moving
                ? (entity.Running ? AnimationNames.RUN.ToString() : AnimationNames.WALK.ToString())
                : AnimationNames.WAIT.ToString();
            ControllerPacketServices.Animations.PlayAnimation(entity.Identity.Id, request, true);
            return;
        }

        if (EntityActionVisual.UsesCreatureAnim(entity))
        {
            string state = moving
                ? (entity.Running ? MonsterAnim.Run : MonsterAnim.Walk)
                : MonsterAnim.Wait;
            EntityActionVisual.TryPlayCreatureAnim(entity, state);
        }
    }
}