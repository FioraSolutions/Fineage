using UnityEngine;

public partial class Gear
{
    public void SyncHeroWeaponGlows()
    {
        ApplyHandHeroGlow(GetRightHandBone(), weaponName, false);
        if (_leftHandShield != null)
            ApplyHandHeroGlow(GetShieldBone(), shieldName, true);
        else
            ApplyHandHeroGlow(GetLeftHandBone(), weaponName, true);
    }

    void ApplyHandHeroGlow(Transform bone, string prefix, bool leftHand)
    {
        Transform hand = FindPrefixedChild(bone, prefix);
        if (hand == null)
            return;

        int itemId = ItemIdFromPrefixedName(hand.name, prefix);
        Weapongrp grp = itemId != 0 && TablePacketServices.Items != null
            ? TablePacketServices.Items.GetWeapon(itemId)?.Weapongrp
            : null;

        ItemWeaponHeroGlowView view = hand.GetComponent<ItemWeaponHeroGlowView>();
        if (grp == null || !grp.IsHeroWeapon)
        {
            if (view != null)
                view.Clear();
            return;
        }

        WeaponHeroHandEffect handEffect = WeaponHeroEffect.PickHand(
            grp.HeroEffectRight,
            grp.HeroEffectLeft,
            leftHand);

        if (!handEffect.Present)
        {
            WeaponHeroEffectLog.MissingEffectNameOnce(itemId);
            if (view != null)
                view.Clear();
            return;
        }

        if (view == null)
            view = hand.gameObject.AddComponent<ItemWeaponHeroGlowView>();
        view.Apply(handEffect, itemId);
    }
}