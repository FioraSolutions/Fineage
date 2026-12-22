using System;
using Object = UnityEngine.Object;
using UnityEngine;
using System.Collections.Generic;
using VContainer;

public partial class CharacterCreator
{
    public void ReBuildFace(CharacterRaceAnimation raceId, byte _face)
    {
        GameObject pawnObject = pawns[currentPawnIndex];
        if (pawnObject == null)
            return;

        UserGear gear = pawnObject.GetComponent<UserGear>();
        if (gear == null)
            return;

        if (!Builder.TryEquipFace(gear, raceId, _face))
        {
            Debug.LogError(
                "[CharCreate] ReBuildFace failed pawnIndex=" + currentPawnIndex + " raceId=" + raceId + " face=" + _face);
            return;
        }

        LobbyPresentation.ApplyLayer(pawnObject);
    }

    public void ReBuildHair(CharacterRaceAnimation raceId, byte hairColor, byte hairStyle)
    {
        GameObject pawnObject = pawns[currentPawnIndex];

        if (pawnObject != null)
        {
            UserGear gear = pawnObject.GetComponent<UserGear>();
            if (gear != null)
            {
                gear.EnsureGearContainerResolved();
                gear.EquipAppearanceHair(Models, raceId, hairStyle, hairColor);
                LobbyPresentation.ApplyLayer(pawnObject);
            }
        }
    }

}
