using System;
using System.Collections.Generic;
using UnityEngine;

public partial class EntityActionSkill
{
    void BeginFacing(Entity entity, MagicSkillUseDto magic, Entity target)
    {
        SkillCastFacing.Apply(entity, magic, target);
    }
}