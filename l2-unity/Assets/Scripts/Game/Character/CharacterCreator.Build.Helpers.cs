using System;
using Object = UnityEngine.Object;
using UnityEngine;
using System.Collections.Generic;
using VContainer;

public partial class CharacterCreator
{
    public void UpdatePawnPosAndRot(GameObject pawnObject, Logongrp pawnData) {
        Vector3 pawnPosition = new Vector3(pawnData.X, pawnData.Y, pawnData.Z);
        pawnPosition = VectorUtils.ConvertPosToUnity(pawnPosition);
        pawnObject.transform.position = pawnPosition;
        pawnObject.transform.eulerAngles = new Vector3(0, 360.00f * pawnData.Yaw / 65536, 0);
        // Pin the slot as destination so a pawn never slides back to its Instantiate origin.
        SelectableCharacterEntity selectable = pawnObject.GetComponent<SelectableCharacterEntity>();
        if (selectable != null)
            selectable.SetDestination(pawnData);
    }

    public void RotatePawn(bool right)
    {
        if (_pawnView == null)
        {
            throw new InvalidOperationException(
                "[CharacterCreator] RotatePawn: LobbyPawnViewManipulator missing — login scope did not register the lobby pawn view.");
        }

        _pawnView.BeginRotateRight(right);
    }

    public void StopRotatingPawn()
    {
        if (_pawnView == null)
        {
            throw new InvalidOperationException(
                "[CharacterCreator] StopRotatingPawn: LobbyPawnViewManipulator missing — login scope did not register the lobby pawn view.");
        }

        _pawnView.EndRotate();
    }

    public GameObject FallbackPawn() {
        return CreatePawnInterlude(CharacterRaceAnimation.FFighter, new PlayerAppearance());
    }
}
