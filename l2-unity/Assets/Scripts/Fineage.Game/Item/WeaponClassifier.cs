using UnityEngine;

public class WeaponClassifier
{
    public static WeaponType GetType(WeaponType weaponType, Weapongrp weaponGrp, int handness)
    {
        // Interlude/Classic shields: handness 0 on lhand (or fist placeholder).
        if (handness == 0 ||
            weaponGrp != null && weaponGrp.BodyPart == ItemSlot.lhand_shield)
        {
            return WeaponType.shield;
        }

        if (weaponType == WeaponType.hand)
        {
            weaponType = None(weaponType, weaponGrp, handness);
        }

        if (weaponType == WeaponType.sword)
        {
            weaponType = Sword(weaponType, weaponGrp, handness);
        }

        if (weaponType == WeaponType.blunt)
        {
            weaponType = Blunt(weaponType, weaponGrp, handness);
        }

        if (handness == 14)
        {
            weaponType = Staff(weaponType, weaponGrp, handness);
        }

        if (weaponType == WeaponType.shield)
        {
            weaponType = Shield(weaponType, weaponGrp, handness);
        }

        if (weaponType == WeaponType.fist && handness == 0)
        {
            return WeaponType.shield;
        }

        return weaponType;
    }

















    private static WeaponType None(WeaponType weaponType, Weapongrp weaponGrp, int handness)
    {
        if (handness == 0)
        {
            weaponType = WeaponType.none;
        }
        return weaponType;
    }
    private static WeaponType Sword(WeaponType weaponType, Weapongrp weaponGrp, int handness)
    {
        if (handness == 2)
        {
            weaponType = WeaponType.bigword;
        }
        else if (weaponGrp.Material == ItemMaterial.paper)
        {
            // Paper "swords" are spellbooks; Interlude marks them by material, since the
            // weapongrp table has no magic-weapon flag (only the Classic one did).
            weaponType = WeaponType.mbook;
        }
        else if (weaponGrp.Material == ItemMaterial.steel)
        {
            weaponType = WeaponType.sword;
        }

        return weaponType;
    }

    private static WeaponType Blunt(WeaponType weaponType, Weapongrp weaponGrp, int handness)
    {
        if (handness == 1)
        {
            weaponType = WeaponType.blunt;
        }
        return weaponType;
    }

    private static WeaponType Staff(WeaponType weaponType, Weapongrp weaponGrp, int handness)
    {
        if (weaponType == WeaponType.blunt & weaponGrp.Material == ItemMaterial.wood)
        {
            weaponType = WeaponType.staff;
        }
        else
        {
            weaponType = WeaponType.pole;
        }
        return weaponType;
    }

    private static WeaponType Shield(WeaponType weaponType, Weapongrp weaponGrp, int handness)
    {
        if (weaponGrp.Material == ItemMaterial.steel
          && handness == 0
          && weaponGrp.BodyPart == ItemSlot.lhand_shield)
        {
            weaponType = WeaponType.shield;
        }

        return weaponType;
    }
}
