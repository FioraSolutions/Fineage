using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using Object = UnityEngine.Object;

public partial class CharacterSelector
{
    public void SpawnLobbyCharacterSlot(int index)
    {
        SpawnLobbyCharacterSlotAt(index);
    }

    void SpawnLobbyCharacterSlotAt(int index) => SpawnLobbyCharacterSlotAt(index, null);

    void SpawnLobbyCharacterSlotAt(int index, LobbyRosterBatchRevealCoordinator batchReveal)
    {
        if (_lobbyCharacters == null || index < 0 || index >= _lobbyCharacters.Count)
            return;
        EnsureCharacterContainer();
        while (_characterGameObjects.Count <= index)
            _characterGameObjects.Add(null);
        while (_lobbySlotFingerprints.Count <= index)
            _lobbySlotFingerprints.Add(0);

        LobbyCharacter character = _lobbyCharacters[index];
        CharSelectInfoPackage info = ToSelectPackage(character);
        CharacterCreator creator = LoginPacketServices.Creator;
        if (creator == null)
        {
            _characterGameObjects[index] = null;
            _lobbySlotFingerprints[index] = 0;
            return;
        }

        if (_characterGameObjects[index] != null)
        {
            UnityEngine.Object.Destroy(_characterGameObjects[index]);
            _characterGameObjects[index] = null;
        }

        var rosterTiming = new LobbyRosterSlotTiming();
        GameObject pawnObject = null;
        try
        {
            pawnObject = creator.CreatePawnInterlude(
                info.CharacterRaceAnimation,
                info.Appreance,
                rosterTiming);
            if (pawnObject == null)
            {
                batchReveal?.MarkSlotFailed(index, new InvalidOperationException("CreatePawnInterlude returned null"));
                return;
            }

            LobbyRosterHiddenPawnMarker hiddenMarker = batchReveal != null
                ? LobbyRosterHiddenPawnMarker.Attach(pawnObject, interactionEnabled: false)
                : null;

            _characterGameObjects[index] = pawnObject;
            _lobbySlotFingerprints[index] = LobbyRosterAppearanceFingerprint.Compute(character);

            SelectableCharacterEntity entity = pawnObject.GetComponent<SelectableCharacterEntity>();
            entity.CharacterInfoInterlude = info;
            UserGear gear = pawnObject.GetComponent<UserGear>();
            if (gear != null)
                entity.WeaponAnim = LineageWarriorBodyWeapon.Token(
                    info.CharacterRaceAnimation.ToString(),
                    gear,
                    gear.WeaponAnim);
            creator.PlacePawn(
                pawnObject,
                _pawnData[index],
                character.Name,
                _container,
                rosterTiming,
                hiddenMarker);
            rosterTiming.Log(index, info.CharacterRaceAnimation);
            batchReveal?.MarkSlotFinished(index, hiddenMarker);
        }
        catch (Exception ex)
        {
            if (pawnObject != null)
                Object.Destroy(pawnObject);
            Debug.LogException(ex);
            batchReveal?.MarkSlotFailed(index, ex);
            _characterGameObjects[index] = null;
            _lobbySlotFingerprints[index] = 0;
        }
    }

    public void SelectLobbyCharacter(int index)
    {
        if (!_lobbyMode || _lobbyCharacters == null || index < 0 || index >= _lobbyCharacters.Count)
            return;
        if (_selectedLobbyIndex == index)
            return;
        if (_pawnData == null || _pawnData.Count < 8)
            return;

        if (_selectedLobbyIndex != -1)
            MoveLobbyPawn(_selectedLobbyIndex, _selectedLobbyIndex);

        MoveLobbyPawn(index, 7);
        _selectedLobbyIndex = index;
        _selectedCharacterSlot = _lobbyCharacters[index].Slot;
        if (LoginPacketServices.CharSelect != null)
            LoginPacketServices.CharSelect.SelectLobbySlot(index);
    }

    public static CharSelectInfoPackage ToSelectPackage(LobbyCharacter character)
    {
        CharSelectInfoPackage info = new CharSelectInfoPackage();
        info.Name = character.Name;
        info.Slot = character.Slot;
        info.ObjId = character.Id;
        info.ClassId = character.ClassId;
        info.Race = character.Race;
        info.Sex = character.Sex;
        info.Lvl = character.Level;
        info.HairStyle = character.HairStyle;
        info.HairColor = character.HairColor;
        info.Face = character.Face;
        info.Hp = character.CurHp;
        info.MaxHp = character.MaxHp;
        info.Mp = character.CurMp;
        info.MaxMp = character.MaxMp;
        info.Exp = character.Exp;
        info.Sp = character.Sp;
        info.Karma = character.Karma;
        ApplyLobbyPaperdoll(info.Appreance, character);
        info.EnchantId = (byte)Mathf.Clamp(info.Appreance.WeaponEnchant, 0, byte.MaxValue);
        int baseClass = (int)BaseClass.Fighter;
        if (CharacterClassParser.IsMage(character.ClassId))
            baseClass = (int)BaseClass.MMagic;
        info.Appreance.BaseClass = baseClass;
        CharacterRace race = character.Race >= 0 && character.Race <= (int)CharacterRace.Dwarf
            ? (CharacterRace)character.Race
            : MapClassId.GetCharacterRace(character.ClassId);
        info.CharacterRaceAnimation = CharacterRaceAnimationParser.ParseRaceInterlude(race, character.Sex, baseClass);
        return info;
    }

    static void ApplyLobbyPaperdoll(PlayerAppearance appearance, LobbyCharacter character)
    {
        int[] doll = character.Paperdoll;
        if (doll != null && doll.Length > NetPaperdoll.Feet)
        {
            appearance.RHand = NetPaperdoll.ItemIdAt(doll, NetPaperdoll.RightHand);
            appearance.LHand = NetPaperdoll.ItemIdAt(doll, NetPaperdoll.LeftHand);
            appearance.Gloves = NetPaperdoll.ItemIdAt(doll, NetPaperdoll.Gloves);
            appearance.Chest = NetPaperdoll.ItemIdAt(doll, NetPaperdoll.Chest);
            appearance.Legs = NetPaperdoll.ItemIdAt(doll, NetPaperdoll.Legs);
            appearance.Feet = NetPaperdoll.ItemIdAt(doll, NetPaperdoll.Feet);
        }

        if (appearance.RHand == 0 && character.WeaponItemId > 0)
            appearance.RHand = character.WeaponItemId;

        int weaponEnchant = EnchantGlow.Cap(character.WeaponEnchant);
        appearance.WeaponEnchant = weaponEnchant;
        if (appearance.SlotEnchant == null || appearance.SlotEnchant.Length < NetPaperdoll.Count)
            appearance.SlotEnchant = new int[NetPaperdoll.Count];
        appearance.SlotEnchant[NetPaperdoll.RightHand] = weaponEnchant;
    }

    void MoveLobbyPawn(int characterIndex, int pawnDataIndex)
    {
        if (_characterGameObjects == null || characterIndex < 0 || characterIndex >= _characterGameObjects.Count)
            return;
        GameObject pawn = _characterGameObjects[characterIndex];
        if (pawn == null || _pawnData == null || pawnDataIndex < 0 || pawnDataIndex >= _pawnData.Count)
            return;
        SelectableCharacterEntity entity = pawn.GetComponent<SelectableCharacterEntity>();
        if (entity != null)
            entity.SetDestination(_pawnData[pawnDataIndex]);
    }

    int IndexOfLobbySlot(int slot)
    {
        if (_lobbyCharacters == null)
            return -1;
        for (int i = 0; i < _lobbyCharacters.Count; i++)
        {
            if (_lobbyCharacters[i] != null && _lobbyCharacters[i].Slot == slot)
                return i;
        }

        return -1;
    }
}
