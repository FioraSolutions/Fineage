
using UnityEngine;

public partial class MagicSkillUseDto : INetworkModel
{
    public void SetAttacker(Entity entity)
    {
        attacker = entity;
    }
}
