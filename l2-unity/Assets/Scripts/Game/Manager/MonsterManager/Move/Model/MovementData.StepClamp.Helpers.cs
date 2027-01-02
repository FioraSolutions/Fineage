using UnityEngine;

public partial class MovementData
{
    public void OnFinish(Vector3 target)
    {
        _isMove = false;
        Vector3 dest;
        if (_movementTarget.IsActorTarget())
        {
            // MoveToPawn: already inside Dist of the pawn. Do not snap to pawn origin
            // (that ran UserEntity into the monster center).
            dest = _entity.transform.position;
            if (_entity is MonsterEntity || _entity is NpcEntity)
                dest = PawnGroundingAuthority.KeepOnWalkGround(_entity, dest);
        }
        else
        {
            float serverY = PawnGroundReferenceY(_entity.transform.position.y);
            dest = new Vector3(target.x, serverY, target.z);
            dest = WorldPlacement.KeepOnBrushForPawn(dest, serverY);
        }
        if (_entity is UserEntity)
            EntitySpawnShared.ApplyGroundedTransform(_entity.gameObject, dest, _entity.transform.rotation);
        else if (_entity is MonsterEntity || _entity is NpcEntity)
            PawnGroundingAuthority.ApplyGroundedPose(_entity.gameObject, dest, _entity.transform.rotation);
        else
            _entity.transform.position = dest;

        if (_entity.Identity != null)
        {
            if (_entity is MonsterEntity || _entity is NpcEntity)
            {
                IGravity gravity = GravityNpcPacketServices.Gravity;
                gravity?.InvalidateRestingFloor(_entity.Identity.Id);
            }
            else if (L2PawnWalkEntity.IsCharInfoPawn(_entity))
                _charInfoWalkGroundProbe.Invalidate();
        }

        SetEventToTypeEntity(_entity);
        EntitySpawnShared.LogStriderGait("arrived", _entity);
    }

    public void SetEventToTypeEntity(Entity entity)
    {
        if (entity is PlayerEntity)
            return;

        if (EntityActionPacketServices.Actions != null)
            EntityActionPacketServices.Actions.NotifyArrived(entity);
    }

    public CharacterController GetControllerToTypeEntity(Entity entity)
    {
        CharacterController character = null;

        if (entity.GetType() == typeof(MonsterEntity))
        {
            var _mEntity = (MonsterEntity)entity;
            character = _mEntity.GetCharacterController();

        }
        else if (entity.GetType() == typeof(NpcEntity))
        {
            var _mEntity = (NpcEntity)entity;
            character = _mEntity.GetCharacterController();

        }
        else if (entity.GetType() == typeof(UserEntity))
        {
            character = ((UserEntity)entity).GetCharacterController();
        }
        return character;
    }
}
