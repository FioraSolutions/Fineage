using System;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class ClickManager : MonoBehaviour, IClickMasks
{
    void Update()
    {
        Camera cam = ResolvePickCamera();
        if (!EntityPick.IsWorldView(cam))
        {
            _hoverObjectData = null;
            return;
        }

        Ray ray = cam.ScreenPointToRay(PollInput.MousePosition);
        ItemEntity stickyDrop = null;
        if (_hoverObjectData != null && _hoverObjectData.ObjectTransform != null)
            stickyDrop = _hoverObjectData.ObjectTransform.GetComponent<ItemEntity>();

        if (SystemUIPacketServices.Ui != null && SystemUIPacketServices.Ui.BlocksWorldPointerInput())
        {
            _hoverObjectData = null;
            return;
        }

        Transform localPlayerRoot = ResolveLocalPlayerRoot();
        WorldPointerPick.Resolve(
            ray,
            MousePickDistance,
            _clickThroughMask,
            _dropPicker,
            stickyDrop,
            localPlayerRoot,
            out WorldPointerPick.Result pick);

        switch (pick.PickKind)
        {
            case WorldPointerPick.Kind.Drop:
                _hoverObjectData = new ObjectData(pick.Drop.gameObject);
                if (GameInput != null &&
                    GameInput.LeftClickDown &&
                    !GameInput.RightClickHeld)
                {
                    _targetObjectData = _hoverObjectData;
                    OnClickOnEntity();
                }
                return;
            case WorldPointerPick.Kind.Entity:
                _hoverObjectData = new ObjectData(pick.Entity.gameObject);
                if (GameInput != null &&
                    GameInput.LeftClickDown &&
                    !GameInput.RightClickHeld)
                {
                    _targetObjectData = _hoverObjectData;
                    OnClickOnEntity();
                }
                return;
            case WorldPointerPick.Kind.Move:
                _hoverObjectData = new ObjectData(pick.MoveHit.collider.gameObject);
                if (GameInput != null &&
                    GameInput.LeftClickDown &&
                    !GameInput.RightClickHeld)
                {
                    _targetObjectData = _hoverObjectData;
                    OnClickToMove(pick.MoveHit);
                }
                return;
            default:
                _hoverObjectData = null;
                return;
        }
    }

    void EnsureLocator()
    {
        if (_locator != null)
            return;

        _locator = new GameObject("ClickMoveMark");
        _locator.AddComponent<ClickMoveLocator>();
        _locator.SetActive(false);
    }
}
