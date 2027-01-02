using System;
using UnityEngine;
using UnityEngine.Animations;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public partial class InputManager : MonoBehaviour
{
    private void UpdateInputs()
    {
        if (_moveAction == null)
        {
            SetupInputActions();
            if (_moveAction == null)
                return;
        }

        if (_samplePointerInputFrame == null)
            ConfigurePointerInputSampling();

        InGamePointerInputFrame pointer = _samplePointerInputFrame();
        CameraAxis = pointer.CameraAxis;
        CameraMoving = pointer.CameraMoving;
        LeftClickDown = pointer.LeftClickDown;
        LeftClickHeld = pointer.LeftClickHeld;
        RightClickDown = pointer.RightClickDown;
        RightClickUp = pointer.RightClickUp;
        RightClickHeld = pointer.RightClickHeld;

        CloseWindow = _closeWindowAction.WasPerformedThisFrame();
        Validate = _validateAction.WasPerformedThisFrame();

        L2GameUI gameUi = SystemUIPacketServices.Ui;
        bool blocksWorldPointer = gameUi != null && gameUi.BlocksWorldPointerInput();

        if (RightClickDown)
            _rightClickPointerOwnership.OnPressDown(blocksWorldPointer);

        if (RightClickHeld)
            _rightClickPointerOwnership.TickWhileHeld(RightClickHeld, CameraMoving);

        TurnCamera = _rightClickPointerOwnership.TurnCamera;
        if (TurnCamera)
            gameUi?.DisableMouse();

        ZoomAxis = InterludeCameraZoom.ResolveZoomAxis(pointer.RawScrollY, blocksWorldPointer);

        if (RightClickUp)
        {
            bool resetPov = _rightClickPointerOwnership.ShouldResetPovOnRelease();
            _rightClickPointerOwnership.OnRelease();
            TurnCamera = false;
            gameUi?.EnableMouse();

            if (resetPov)
            {
                CameraController camera = CameraPacketServices.Controller;
                if (camera == null)
                    throw new InvalidOperationException("[Input] CameraPacketServices.Controller is not bound.");

                camera.InitializePovToCharacterFacing();
            }

            _prevRightMouseHeldForSynthetic = Mouse.current != null && Mouse.current.rightButton.isPressed;
        }

        ChatWindow chat = MessagePacketServices.Chat;
        bool chatOpen = chat != null && chat.ChatOpened;
        if (!chatOpen)
        {
            MoveInput = _moveAction.ReadValue<Vector2>();
            Jump = _jumpAction.WasPerformedThisFrame();
            JumpHeld = _jumpAction.IsPressed();
            Attack = _attackAction.WasPerformedThisFrame();
            NextTarget = _nextTargetAction.WasPerformedThisFrame();
            Sit = _sitAction.WasPerformedThisFrame();
            SitHeld = _sitAction.IsPressed();

            OpenCharacerStatus = _characterStatusAction.WasPerformedThisFrame();
            OpenInventory = _inventoryAction.WasPerformedThisFrame()
                && !InventoryPlainKeyTakenByAltI();
            OpenSystemMenu = _systemMenuAction.WasPerformedThisFrame();
            OpenCommunityBoard = _communityBoardAction != null && _communityBoardAction.WasPerformedThisFrame();
            OpenMacro = _macroAction != null && _macroAction.WasPerformedThisFrame();
            OpenActions = _actionsAction.WasPerformedThisFrame();
            OpenMap = _mapAction != null && _mapAction.WasPerformedThisFrame();
            OpenClan = _clanAction != null && _clanAction.WasPerformedThisFrame();
            OpenQuestJournal = (_questJournalAction != null && _questJournalAction.WasPerformedThisFrame())
                               || (Keyboard.current != null && Keyboard.current.uKey.wasPressedThisFrame
                                   && (Keyboard.current.leftAltKey.isPressed || Keyboard.current.rightAltKey.isPressed));
        }
        else
        {
            MoveInput = Vector2.zero;
            OpenMap = false;
            OpenClan = false;
            OpenQuestJournal = false;
            OpenCommunityBoard = false;
            OpenMacro = false;
        }

        MoveForward = LeftClickHeld && RightClickHeld;
        Move = MoveInput.y != 0 || MoveInput.x != 0 || MoveForward;

        if (SkillbarActions == null || SkillbarPressedThisFrame == null)
            return;

        int barCount = SkillbarActions.GetLength(0);
        int slotCount = SkillbarActions.GetLength(1);
        for (int skillbar = 0; skillbar < barCount; skillbar++)
        {
            for (int i = 0; i < slotCount; i++)
            {
                InputAction action = SkillbarActions[skillbar, i];
                bool pressed = action.WasPerformedThisFrame();
                bool released = action.WasReleasedThisFrame();
                bool held = action.IsPressed();
                SkillbarPressedThisFrame[skillbar, i] = pressed;
                SkillbarReleasedThisFrame[skillbar, i] = released;
                SkillbarHeld[skillbar, i] = held;
                // Filled by PlayerShortcuts hold-to-repeat; cleared here so a missing shortcut never sticks true.
                SkillbarInputs[skillbar, i] = false;
            }
        }
    }

    /// <summary>
    /// Plain Inventory is bound to I. Alt+I is Character Status (sysstring 434),
    /// so a plain I press while Alt is held must not also open Inventory.
    /// Alt+V is unaffected because it does not press I.
    /// </summary>
    static bool InventoryPlainKeyTakenByAltI()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return false;

        bool alt = keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed;
        return alt && keyboard.iKey.wasPressedThisFrame;
    }

    /// <summary>Shift/Ctrl/Alt state used to cancel hold-repeat when modifiers change mid-hold.</summary>
    public static int SkillbarModifierFingerprint()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return 0;

        int fingerprint = 0;
        if (keyboard.shiftKey.isPressed)
            fingerprint |= 1;
        if (keyboard.ctrlKey.isPressed)
            fingerprint |= 2;
        if (keyboard.altKey.isPressed)
            fingerprint |= 4;
        return fingerprint;
    }

    void OnDestroy()
    {
        _instance = null;
    }
}