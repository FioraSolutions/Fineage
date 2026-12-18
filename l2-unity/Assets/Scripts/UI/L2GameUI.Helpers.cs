using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class L2GameUI : L2UI
{
    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    protected override void Update()
    {
        base.Update();

        InputManager input = ControllerPacketServices.Input;
        if (input != null && input.TurnCamera)
        {
            DisableMouse();
        }
        else
        {
            EnableMouse();
        }

        CheckUIInputs();
    }

    static void EnsurePartyMemberListWindow()
    {
        if (PartyPacketServices.MemberList != null || Instance == null)
            return;
        Instance.gameObject.AddComponent<PartyMemberListWindow>();
    }

    /// <summary>
    /// The Interlude summon window (PetStatusWnd) is not authored on the Game UI host prefab: attach it once
    /// per HUD load so <see cref="PetStatusPacketServices"/> has a window when SummonInfo arrives.
    /// </summary>
    static void EnsurePetStatusWindow()
    {
        if (Instance == null)
        {
            Debug.LogError("[Pet] EnsurePetStatusWindow: L2GameUI.Instance missing — summon window will not exist");
            return;
        }

        if (Instance.GetComponent<PetStatusWindow>() == null)
            Instance.gameObject.AddComponent<PetStatusWindow>();
        // #2464: PetWnd / SummonedWnd control window opened by talking to the own summon.
        if (Instance.GetComponent<PetWindow>() == null)
            Instance.gameObject.AddComponent<PetWindow>();
    }

    /// <summary>
    /// Same ensure as member list / clan ask — PartyInvitationWindow is not always on the
    /// Game UI host, so AskJoinParty would bind-null and drop the invite.
    /// </summary>
    public static void EnsurePartyInvitationWindow()
    {
        if (PartyPacketServices.PartyInvite != null)
            return;
        if (Instance == null)
        {
            Debug.LogError("[Party] EnsurePartyInvitationWindow: L2GameUI.Instance missing");
            return;
        }

        Instance.gameObject.AddComponent<PartyInvitationWindow>();
        if (PartyPacketServices.PartyInvite == null)
            Debug.LogError("[Party] EnsurePartyInvitationWindow: AddComponent did not bind PartyInvitationWindow");
    }

    /// <summary>
    /// Attach invite UXML to the game UI root when the MB was created after LoadUI.
    /// </summary>
    public static void AttachPartyInvitationWindow(PartyInvitationWindow invite)
    {
        if (invite == null)
            return;
        if (Instance == null || Instance._rootVisualContainer == null)
        {
            Debug.LogError("[Party] AttachPartyInvitationWindow: UI root missing");
            return;
        }

        if (invite.IsWindowBuilt)
            return;
        invite.AddWindow(Instance._rootVisualContainer);
        invite.HideWindow();
    }
}
