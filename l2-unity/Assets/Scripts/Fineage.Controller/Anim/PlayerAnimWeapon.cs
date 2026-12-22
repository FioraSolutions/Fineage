/// <summary>
/// Weapon suffix shared by player Animator states
/// (wait/walk/run/atkwait/jatk… + _hand / _1HS / _2HS / _pole / _dual / _bow).
/// </summary>
public enum PlayerAnimWeapon
{
    Hand,
    OneHS,
    TwoHS,
    Pole,
    Dual,
    Bow,
    /// <summary>Dual fist (weapongrp handness 7): LineageWarrior.int weapon index 7, distinct from bare hand 0.</summary>
    DualFist
}
