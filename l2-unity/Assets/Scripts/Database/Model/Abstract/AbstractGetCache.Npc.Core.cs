using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VContainer;

public abstract partial class AbstractGetCache
{
    public GameObject GetContainer(CharacterRaceAnimation raceId, EntityType entityType)
    {
        GameObject go = null;

        switch (entityType)
        {
            case EntityType.User:
                go = _userContainers[(byte)raceId];
                break;
            case EntityType.Player:
                go = _playerContainers[(byte)raceId];
                break;
            case EntityType.Pawn:
                go = _pawnContainers[(byte)raceId];
                break;
        }

        if (go == null)
        {
            // Debug.LogError($"Can't find container for race {raceId} and entity type {entityType}");
        }

        return go;
    }

    public GameObject GetFace(CharacterRaceAnimation raceId, byte face) {
        GameObject go = _faces[(byte)raceId, face];
        if (go == null) {
            Debug.LogError(
                "[ModelTable] missing face mesh raceId=" + raceId + " faceIndex=" + face
                + " (Resources Faces/" + raceId + "_f_" + face + ")");
        }

        return go;
    }

    public bool HasHairMesh(CharacterRaceAnimation raceId, byte hairStyle, byte hairColor, bool backHair)
    {
        int index = ResolveHairTableIndex(raceId, hairStyle, hairColor, backHair);
        return _hair[(byte)raceId, index] != null;
    }

    /// <summary>Loads a hair prefab from the model table or throws when the slot is empty.</summary>
    public GameObject GetHairMeshOrThrow(
        CharacterRaceAnimation raceId,
        byte hairStyle,
        byte hairColor,
        bool backHair)
    {
        int index = ResolveHairTableIndex(raceId, hairStyle, hairColor, backHair);
        string part = backHair ? "bh" : "ah";
        string hairResourceId = raceId + "_h_" + hairStyle + "_" + hairColor + "_" + part;

        GameObject go = _hair[(byte)raceId, index];
        if (go == null)
        {
            throw new InvalidOperationException(
                "[ModelTable] missing hair mesh raceId=" + raceId
                + " style=" + hairStyle
                + " color=" + hairColor
                + " back=" + backHair
                + " tableIndex=" + index
                + " hairResourceId=" + hairResourceId);
        }

        return go;
    }

    int ResolveHairTableIndex(CharacterRaceAnimation raceId, byte hairStyle, byte hairColor, bool backHair)
    {
        // Slot layout is style-major: each style owns HAIR_COLOR_COUNT colour pairs.
        int index = hairStyle * (HAIR_COLOR_COUNT * 2) + hairColor * 2;
        if (backHair)
            index += 1;
        return GetRemappedIndex(raceId, (byte)index);
    }

    public GameObject GetHair(CharacterRaceAnimation raceId, byte hairStyle, byte hairColor, bool bh)
    {
        if (!HasHairMesh(raceId, hairStyle, hairColor, bh))
            return null;
        return GetHairMeshOrThrow(raceId, hairStyle, hairColor, bh);
    }
}
