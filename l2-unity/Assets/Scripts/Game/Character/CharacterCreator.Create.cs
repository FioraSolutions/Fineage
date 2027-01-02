using System;
using Object = UnityEngine.Object;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class CharacterCreator : MonoBehaviour
{
    private void Update() {
        if (_pawnView == null)
            return;

        Transform target = currentPawn != null ? currentPawn.transform : null;
        if (_pawnView.RotationTarget != target)
            _pawnView.SetRotationTarget(target);

        _pawnView.AdvanceHoldRotation(Time.deltaTime);
    }

    GameObject EnsureCharCreatePawn(int index)
    {
        if (index < 0 || index >= pawns.Length)
            return null;
        if (pawns[index] != null)
            return pawns[index];
        List<Logongrp> pawnData = LogonGrps;
        if (pawnData == null || index >= pawnData.Count)
            return null;
        if (_pawnContainer == null) {
            _pawnContainer = new GameObject("Pawns");
            LobbyPresentation.Host(_pawnContainer);
        }

        Logongrp logonGrp = pawnData[index];
        GameObject pawnObject = null;
        // Char-create gallery must use Interlude mesh path (same as lobby CharSelect) — classic
        // CreatePawn leaves Elf/etc faces broken (#933 visuals residual).
        try {
            pawnObject = CreatePawnInterlude(logonGrp.RaceId, new PlayerAppearance());
        } catch (System.Exception e) {
            Debug.LogWarning("[CharCreate] pawn " + index + " " + logonGrp.RaceId + " failed: " + e.Message);
        }
        if (pawnObject == null) {
            try { pawnObject = FallbackPawn(); } catch (System.Exception e) { Debug.LogWarning("[CharCreate] fallback failed: " + e.Message); }
        }
        if (pawnObject == null)
            return null;

        pawns[index] = pawnObject;
        PlacePawn(pawnObject, logonGrp, logonGrp.RaceId, "Pawn" + index, _pawnContainer);
        return pawnObject;
    }

    void EnsurePawnContainer()
    {
        DestroyAllPawns();
        _pawnContainer = new GameObject("Pawns");
        LobbyPresentation.Host(_pawnContainer);
    }

    void BindLobbyPawnPresentation(GameObject pawnObject, CharacterRaceAnimation characterRace) =>
        BindLobbyPawnPresentation(pawnObject, characterRace, null);

    void BindLobbyPawnPresentation(
        GameObject pawnObject,
        CharacterRaceAnimation characterRace,
        LobbyRosterSlotTiming rosterTiming)
    {
        UserGear gear = pawnObject.GetComponent<UserGear>();
        BaseAnimationController animController = pawnObject.GetComponent<BaseAnimationController>();
        SyncLobbyPawnMeshes(pawnObject);

        if (animController != null)
        {
            if (Animations == null)
            {
                throw new InvalidOperationException(
                    "[LobbyMotion] IAnimationManager missing — AppLifetimeScope did not register AnimationManager, so the lobby wait pose was not played.");
            }

            SelectableCharacterEntity selectable = pawnObject.GetComponent<SelectableCharacterEntity>();
            if (selectable == null)
            {
                throw new InvalidOperationException(
                    "[LobbyMotion] pawn '" + pawnObject.name + "' has no SelectableCharacterEntity — its controller was not registered with the animation manager.");
            }

            animController.Initialize();
            if (gear != null)
                selectable.WeaponAnim = LobbyPawnPresentation.ResolveWeaponToken(gear, characterRace);
            selectable.AnimationHandle = Animations.RegisterController(selectable.AnimationObjectId, animController, selectable);
            animController.SetObjectId(selectable.AnimationObjectId);
            Animations.SnapAnimation(
                selectable.AnimationObjectId,
                LobbyCharSelectMotionPolicy.WaitLocomotionPrefix);
            animController.OnSpawnActivated();
        }

        rosterTiming?.MarkAfterAnim();
        L2ActorPointLights.TryRegisterActorRoot(pawnObject.transform);
    }

    static void SyncLobbyPawnMeshes(GameObject pawnObject)
    {
        if (pawnObject == null)
            throw new ArgumentNullException(nameof(pawnObject));
        SkinnedMeshSync sync = pawnObject.GetComponentInChildren<SkinnedMeshSync>(true);
        if (sync == null)
        {
            throw new InvalidOperationException(
                "[LobbyMotion] pawn missing SkinnedMeshSync object=" + pawnObject.name);
        }

        sync.SyncMesh();
    }
}