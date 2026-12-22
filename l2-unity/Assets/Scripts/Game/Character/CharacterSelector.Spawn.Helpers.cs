using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using Object = UnityEngine.Object;

public partial class CharacterSelector
{
    public void SpawnInterludeCharacterSlot(int id)
    {
        CharSelectInfoPackage info = _charactersInterlude[id];
        CharacterCreator creator = LoginPacketServices.Creator;
        if (creator == null)
            return;
        if (info.Appreance != null && info.Appreance.WeaponEnchant == 0 && info.EnchantId > 0)
        {
            int weaponEnchant = EnchantGlow.Cap(info.EnchantId);
            info.Appreance.WeaponEnchant = weaponEnchant;
            if (info.Appreance.SlotEnchant == null || info.Appreance.SlotEnchant.Length < NetPaperdoll.Count)
                info.Appreance.SlotEnchant = new int[NetPaperdoll.Count];
            info.Appreance.SlotEnchant[NetPaperdoll.RightHand] = weaponEnchant;
        }
        GameObject pawnObject = creator.CreatePawnInterlude(info.CharacterRaceAnimation, info.Appreance);
        if (pawnObject == null)
        {
            // LobbyFlowLog.Error(
                // "lobby pawn null slot=" + id + " name=" + info.Name +
                // " raceAnim=" + info.CharacterRaceAnimation + " — skip (would NRE and freeze char select)");
            return;
        }

        pawnObject.GetComponent<SelectableCharacterEntity>().CharacterInfoInterlude = info;
        pawnObject.GetComponent<SelectableCharacterEntity>().WeaponAnim = LineageWarriorBodyWeapon.Token(_characters[id].CharacterRaceAnimation.ToString(), pawnObject.GetComponent<UserGear>(), pawnObject.GetComponent<UserGear>().WeaponAnim);
        string name = info.Name;
        creator.PlacePawn(pawnObject, _pawnData[id], name, _container);
        _characterGameObjects.Add(pawnObject);
        // LobbyFlowLog.Info("lobby pawn spawned slot=" + id + " name=" + name);
    }

    Bounds GetMaxBounds(GameObject parent)
    {
        var total = new Bounds(parent.transform.position, Vector3.zero);
        foreach (var child in parent.GetComponentsInChildren<Collider>())
        {
            total.Encapsulate(child.bounds);
        }
        return total;
    }

    public void SpawnCharacterSlot(int id) {
        CharacterCreator creator = LoginPacketServices.Creator;
        if (creator == null)
            return;
        GameObject pawnObject = creator.CreatePawn(_characters[id].CharacterRaceAnimation, _characters[id].PlayerAppearance);
        pawnObject.GetComponent<SelectableCharacterEntity>().CharacterInfo = _characters[id];
        pawnObject.GetComponent<SelectableCharacterEntity>().WeaponAnim = LineageWarriorBodyWeapon.Token(_characters[id].CharacterRaceAnimation.ToString(), pawnObject.GetComponent<UserGear>(), pawnObject.GetComponent<UserGear>().WeaponAnim);
        creator.PlacePawn(pawnObject, _pawnData[id], _characters[id].Name, _container);
        _characterGameObjects.Add(pawnObject);
    }
}
