using UnityEngine;

public class GravityData
{
    private Entity _entity;

    /// <summary>
    /// Defer gravity Move until placement + colliders settle (#930). Avoids burying mobs on spawn.
    /// </summary>
    public int ArmFrames = 2;

    /// <summary>Last Y written by <see cref="GravityNpc"/> gravity settle (idle hysteresis, #2290).</summary>
    public float SettledGroundY;
    public bool HasSettledGroundY;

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

        // Users (hero and remote) are never simulated: their root is placed by EntitySpawnShared.PlaceUserPawn.
        if (_entity is UserEntity || _entity is PlayerEntity)
            return null;
        if (_entity is MonsterEntity monster)
            return monster.GetCharacterController();
        if (_entity is NpcEntity npc)
            return npc.GetCharacterController();

        return _entity.GetComponent<CharacterController>();
    }
}
