using System;
using System.Collections.Generic;
using UnityEngine;

public partial class ModelTable : AbstractCache
{
    public void Initialize()
    {
        InitializeCharacterSpawnTables();
        InitializeWorldAssetCaches();
    }

    public void InitializeLobbyEquipmentCaches()
    {
        CacheArmors();
        CacheWeapons();
    }

    public void InitializeDeferredWorldCaches()
    {
        CacheDeferredEtcItems();
        CacheDeferredNpcs();
    }

    public void CacheDeferredEtcItems() => CacheEtcItems();

    public void CacheDeferredNpcs() => CacheNpcs();

    /// <summary>NPC/weapon/armor/etc prefab caches — deferred until after login (#2762).</summary>
    public void InitializeWorldAssetCaches()
    {
        InitializeLobbyEquipmentCaches();
        InitializeDeferredWorldCaches();
    }

    /// <summary>Race containers, face and hair prefabs — enough for <see cref="CharacterBuilder"/> spawn in EditMode / lobby.</summary>
    public void InitializeCharacterSpawnTables()
    {
        CacheRaceContainers();
        CacheFaces();
        CacheHair();
    }

    private static string RaceFolder(CharacterRaceAnimation raceId)
    {
        CharacterRace race = CharacterRaceParser.ParseRace(raceId);
        return "Data/Animations/" + race + "/" + raceId;
    }

    private void CacheRaceContainers()
    {
        _playerContainers = new GameObject[RACE_COUNT];
        _userContainers = new GameObject[RACE_COUNT];
        _pawnContainers = new GameObject[RACE_COUNT];

        for (int r = 0; r < RACE_COUNT; r++)
        {
            CharacterRaceAnimation raceId = (CharacterRaceAnimation)r;
            string folder = RaceFolder(raceId);
            _playerContainers[r] = Resources.Load<GameObject>(folder + "/Player_" + raceId);
            _userContainers[r] = Resources.Load<GameObject>(folder + "/User_" + raceId);
            _pawnContainers[r] = Resources.Load<GameObject>(folder + "/Pawn_" + raceId);
        }
    }
}
