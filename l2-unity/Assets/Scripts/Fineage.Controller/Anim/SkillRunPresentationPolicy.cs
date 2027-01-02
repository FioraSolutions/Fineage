/// <summary>
/// Shared rules for skill-run exit presentation (#3280 / #2291).
/// </summary>
public static class SkillRunPresentationPolicy
{
    /// <summary>
    /// Monsters and NPCs use Monster_Basic SMB stance exit. Remote users register
    /// <see cref="NetworkAnimationController"/> too — they must use the player motion-graph path instead.
    /// </summary>
    public static bool UsesMonsterSkillRunStanceExit(Entity entity)
    {
        return entity != null
               && entity is not UserEntity
               && EntityActionVisual.UsesCreatureAnim(entity);
    }
}