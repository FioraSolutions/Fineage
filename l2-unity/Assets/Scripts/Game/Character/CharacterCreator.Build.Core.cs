using System;
using Object = UnityEngine.Object;
using UnityEngine;
using System.Collections.Generic;
using VContainer;

public partial class CharacterCreator
{
    public GameObject CreatePawn(CharacterRaceAnimation raceId, PlayerAppearance appearance) {
        GameObject pawnObject = Builder.BuildCharacterBase(raceId, appearance, EntityType.Pawn);
        if (pawnObject == null) {
            // m0nster: временная заглушка, пока не реализованы все персонажи
            return null;
        }

        UserGear gear = pawnObject.GetComponent<UserGear>();

        gear.Initialize(-1, raceId);
        gear.SyncEquippedArmor(appearance);
        gear.SyncEquippedWeapons(appearance.RHand, appearance.LHand);
        gear.SyncArmorEnchantGlows(appearance);
        gear.SyncEnchantGlows(appearance);
        gear.SyncHeroWeaponGlows();

        return pawnObject;
    }

    public GameObject CreatePawnInterlude(CharacterRaceAnimation raceId, PlayerAppearance appearance) =>
        CreatePawnInterlude(raceId, appearance, null);

    public GameObject CreatePawnInterlude(
        CharacterRaceAnimation raceId,
        PlayerAppearance appearance,
        LobbyRosterSlotTiming rosterTiming)
    {
        GameObject pawnObject = Builder.BuildCharacterBaseInterlude(raceId, appearance, EntityType.Pawn);
        rosterTiming?.MarkAfterContainer();
        if (pawnObject == null) {
            // m0nster: временная заглушка, пока не реализованы все персонажи
            return null;
        }
        
        UserGear gear = pawnObject.GetComponent<UserGear>();
        if (gear == null)
            return pawnObject;

        // Isolate gear failures per pawn so one bad race cannot abort the lobby roster.
        try
        {
            gear.Initialize(-1, raceId);
        }
        catch (System.Exception ex)
        {
            Debug.LogException(ex);
        }

        // Armor first. A bad hair chain must not skip the body.
        try
        {
            CharacterDefaultEquipment.EquipStarterGear(gear, appearance);
        }
        catch (System.Exception ex)
        {
            Debug.LogException(ex);
        }

        rosterTiming?.MarkAfterGear();

        try
        {
            // Face/hair after Initialize — EquipFace parents to gear container + SyncMesh (#933).
            Builder.AttachFaceAndHair(gear, raceId, appearance);
        }
        catch (System.Exception ex)
        {
            Debug.LogException(ex);
        }

        rosterTiming?.MarkAfterFace();

        return pawnObject;
    }

    public void PlacePawn(GameObject pawnObject, Logongrp pawnData, CharacterRaceAnimation characterRace, string name, GameObject container) =>
        PlacePawn(pawnObject, pawnData, characterRace, name, container, null);

    public void PlacePawn(
        GameObject pawnObject,
        Logongrp pawnData,
        CharacterRaceAnimation characterRace,
        string name,
        GameObject container,
        LobbyRosterSlotTiming rosterTiming,
        LobbyRosterHiddenPawnMarker hiddenMarker = null)
    {
        UpdatePawnPosAndRot(pawnObject, pawnData);
        pawnObject.transform.name = name;
        pawnObject.transform.SetParent(container.transform, true);
        InjectLobbyPawn(pawnObject);
        UserGear gear = pawnObject.GetComponent<UserGear>();
        if (gear != null && LobbyPawnAnimationPolicy.IsLobbyPresentationPawn(pawnObject))
        {
            string weaponToken = LobbyPawnPresentation.ResolveWeaponToken(gear, characterRace);
            LobbyPawnAnimatorSetup.PrepareInactivePawn(pawnObject, characterRace, weaponToken);
            LobbyPawnPresentation.ApplyWeaponTokenToSelectable(pawnObject, characterRace);
        }

        rosterTiming?.MarkBeforeSetActive();
        pawnObject.SetActive(true);
        rosterTiming?.MarkAfterSetActive();
        LobbyPresentation.ApplyLayer(pawnObject);
        EntitySpawnShared.EnsureEntityClickArea(pawnObject);
        hiddenMarker?.RefreshHiddenVisuals();
        hiddenMarker?.EnterHiddenAnimationMode();
        rosterTiming?.MarkBeforeLobbyAnim();
        BindLobbyPawnPresentation(pawnObject, characterRace, rosterTiming);
        hiddenMarker?.WarmHiddenAnimatorPose();
        hiddenMarker?.SetPickInteractionEnabled(false);
        rosterTiming?.MarkAfterPlace();
    }

    void InjectLobbyPawn(GameObject pawnObject)
    {
        if (_lobbyScope == null)
        {
            throw new InvalidOperationException(
                "[LobbyMotion] lobby container missing — LoginLifetimeScope did not inject CharacterCreator, so the lobby pawn was not injected.");
        }

        HierarchyScopeInjection.Inject(_lobbyScope, pawnObject);
    }
}
