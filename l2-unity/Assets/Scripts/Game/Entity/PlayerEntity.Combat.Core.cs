using System;
using UnityEngine;
using VContainer;

public partial class PlayerEntity : Entity
{
    protected override void OnDeath()
    {
        base.OnDeath();
        PlayerStatePacketServices.PlayerState.NotifyEvent(Event.DEAD);
    }

    public string GetCurrentAnimName()
    {
        return _gear.WeaponAnim;
    }

    public GameObject GetGoEtcItem()
    {
        return _gear.GetGoEtcItem();
    }
}
