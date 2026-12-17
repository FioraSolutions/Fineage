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

        CameraAxis = _cameraAxisAction.ReadValue<Vector2>();
        CameraMoving = CameraAxis.y != 0 || CameraAxis.x != 0;

        LeftClickDown = _leftClickAction.WasPerformedThisFrame();
        RightClickDown = _rightClickAction.WasPerformedThisFrame();
        RightClickUp = _rightClickAction.WasReleasedThisFrame();
        LeftClickHeld = _leftClickAction.IsPressed();
        RightClickHeld = _rightClickAction.IsPressed();

        CloseWindow = _closeWindowAction.WasPerformedThisFrame();
        Validate = _validateAction.WasPerformedThisFrame();

        L2GameUI gameUi = SystemUIPacketServices.Ui;
        bool mouseOverUi = gameUi != null && gameUi.MouseOverUI;

        if (!mouseOverUi)
        {
            if (RightClickDown)
                _rightClickOrbitDrag = false;

            if (RightClickHeld && CameraMoving)
            {
                _rightClickOrbitDrag = true;
                TurnCamera = true;
                gameUi?.DisableMouse();
            }

            ZoomAxis = _zoomAxisAction.ReadValue<float>();
        }

        if (RightClickUp)
        {
            TurnCamera = false;
            gameUi?.EnableMouse();

            if (!mouseOverUi && !_rightClickOrbitDrag)
            {
                CameraController camera = CameraPacketServices.Controller;
                if (camera == null)
                    throw new InvalidOperationException("[Input] CameraPacketServices.Controller is not bound.");

                camera.InitializePovToCharacterFacing();
            }

            _rightClickOrbitDrag = false;
        }

        ChatWindow chat = MessagePacketServices.Chat;
        bool chatOpen = chat != null && chat.ChatOpened;
        if (!chatOpen)
        {
            MoveInput = _moveAction.ReadValue<Vector2>();
            Jump = _jumpAction.WasPerformedThisFrame();
            Attack = _attackAction.WasPerformedThisFrame();
            NextTarget = _nextTargetAction.WasPerformedThisFrame();
            Sit = _sitAction.WasPerformedThisFrame();

            OpenCharacerStatus = _characterStatusAction.WasPerformedThisFrame();
            OpenInventory = _inventoryAction.WasPerformedThisFrame();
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

        if (SkillbarActions == null || SkillbarInputs == null)
            return;

        for (int skillbar = 0; skillbar < 5; skillbar++)
        {
            for (int i = 0; i < 12; i++)
            {
                SkillbarInputs[skillbar, i] = SkillbarActions[skillbar, i].WasPerformedThisFrame();
            }
        }
    }

    void OnDestroy()
    {
        _instance = null;
    }
}
