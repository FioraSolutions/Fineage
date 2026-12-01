using UnityEngine;

public class GravityData
{
    private Entity _entity;

    /// <summary>
    /// Defer gravity Move until placement + colliders settle (#930). Avoids burying mobs on spawn.
    /// </summary>
    public int ArmFrames = 2;

    public Entity Entity => _entity;

    public GravityData(Entity entity)
    {
        _entity = entity;
    }

    public bool IsDead()
    {
        return _entity != null && _entity.IsDead();
    }

    public CharacterController GetControllerToTypeEntity()
    {
        if (_entity == null)
            return null;

        // Same feet settle for every pawn with a CharacterController — remotes used to
        // be skipped (UserEntity), so CharInfo spawns stayed half-buried after a bad snap.
        if (_entity is UserEntity user)
            return user.GetCharacterController();
        if (_entity is MonsterEntity monster)
            return monster.GetCharacterController();
        if (_entity is NpcEntity npc)
            return npc.GetCharacterController();

        return _entity.GetComponent<CharacterController>();
    }
}
