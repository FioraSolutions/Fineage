using UnityEngine;

/// <summary>
/// Shared lobby pawn locomotion token resolution (char select / char create gallery).
/// </summary>
public static class LobbyPawnPresentation
{
    public static string ResolveWeaponToken(UserGear gear, CharacterRaceAnimation race)
    {
        string bodyName = race.ToString();
        string gearSuffix = gear != null ? gear.WeaponAnim : null;
        if (string.IsNullOrEmpty(gearSuffix))
            gearSuffix = "hand";
        return LineageWarriorBodyWeapon.Token(bodyName, gear, gearSuffix);
    }

    public static string ResolveWeaponTokenFromPaperdoll(
        CharacterRaceAnimation race,
        PlayerAppearance appearance,
        ItemTable items)
    {
        string body = race.ToString();
        if (appearance == null || appearance.RHand <= 0 || items == null)
            return "hand";
        Weapon weapon = items.GetWeapon(appearance.RHand);
        if (weapon?.Weapongrp == null)
            return "hand";
        return LineageWarriorBodyWeapon.BodyToken(body, appearance.RHand, weapon.Weapongrp);
    }

    public static void ApplyWeaponTokenToSelectable(GameObject pawnRoot, CharacterRaceAnimation race)
    {
        if (pawnRoot == null)
            return;
        SelectableCharacterEntity selectable = pawnRoot.GetComponent<SelectableCharacterEntity>();
        if (selectable == null)
            return;
        UserGear gear = pawnRoot.GetComponent<UserGear>();
        selectable.WeaponAnim = ResolveWeaponToken(gear, race);
    }
}