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

    /// <summary>Rotate button pressed: dir +1 = TurnLeftButton, -1 = TurnRightButton (pre-#2347 yaw signs).</summary>
    public void BeginRotatePawn(int dir) {
        LobbyPawnViewManipulator view = PawnView;
        view.SetRotationTarget(currentPawn != null ? currentPawn.transform : null);
        if (dir > 0)
            view.BeginRotateLeft();
        else
            view.BeginRotateRight();
    }

    public void StopRotatingPawn() {
        if (_pawnView != null)
            _pawnView.EndRotate();
    }

    public GameObject FallbackPawn() {
        return CreatePawnInterlude(CharacterRaceAnimation.FFighter, new PlayerAppearance());
    }
}
