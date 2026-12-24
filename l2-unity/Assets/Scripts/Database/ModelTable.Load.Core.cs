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

    /// <summary>Legacy sync warmup for tests; production lobby uses roster preload instead.</summary>
    public void InitializeLobbyEquipmentCaches()
    {
        CacheArmors();
        CacheWeapons();
    }

    public void CacheDeferredEtcItems() => EnsureEtcItemModelCache();

    public void CacheDeferredNpcs() => BuildNpcMaterialCatalog();

    /// <summary>NPC/etc prefabs load on demand; lobby armor/weapon preload is roster-driven.</summary>
    public void InitializeWorldAssetCaches()
    {
        EnsureEtcItemModelCache();
        BuildNpcMaterialCatalog();
    }

    void EnsureEtcItemModelCache()
    {
        if (_etcItems == null)
            _etcItems = new Dictionary<string, GameObject>();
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
