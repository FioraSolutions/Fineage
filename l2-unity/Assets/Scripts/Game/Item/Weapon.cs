using System;

[System.Serializable]
public class Weapon : AbstractItem
{
    public Weapongrp Weapongrp { get { return (Weapongrp)_itemgrp; } }

    public Weapon(int id, ItemName itemName, Weapongrp weapongrp) : base(id, itemName, weapongrp, weapongrp.Icon)
    {
    }
}
