using UnityEngine;
using VContainer;

public partial class NpcCursorManager : MonoBehaviour
{
    void ApplyCursor(int id, Texture2D texture) => GameCursor.Apply(id, texture, ArrowHotspot);

    /// <summary>
    /// Hotspots are the original <c>GROUP_CURSOR</c> values from <c>nwindow.dll</c>: the 32x32 cursors use
    /// (1,8) and the 31x32 force-attack daggers use (1,24). Kept here as the single source the Unity
    /// cursor is applied with.
    /// </summary>
    static readonly Vector2 ArrowHotspot = GameCursor.ArrowHotspot;
    static readonly Vector2 DaggerHotspot = GameCursor.DaggerHotspot;

    void TryReloadCursors()
    {
        IconManager icons = IconPacketServices.Icons;
        if (icons == null)
            return;
        _defaultCursor = icons.LoadCursorByName("Default");
        _hoverCursorAtk = icons.LoadCursorByName("Attack");
        _hoverCursorTalk = icons.LoadCursorByName("Talk");
        _hoverCursorPickup = icons.LoadCursorByName("Pickup");
        _forceAttackCursor = icons.LoadCursorByName("Wand");
        _forceAttackHostileCursor = icons.LoadCursorByName("Wand2");
        _handCursor = icons.LoadCursorByName("Hand");
        GameCursor.Invalidate();
        if (_defaultCursor == null && !_loggedMissing)
        {
            _loggedMissing = true;
            Debug.LogError("[Cursor] Default cursor texture did not load (IconManager.LoadCursorByName(\"Default\") returned null); the OS cursor stays.");
        }
        if ((_forceAttackCursor == null || _forceAttackHostileCursor == null) && !_loggedMissingForceAttack)
        {
            _loggedMissingForceAttack = true;
            Debug.LogError("[Cursor] Force-attack daggers missing (Wand.png / Wand2.png, original nwindow.dll CURSOR 8/9); Ctrl will keep the normal cursor.");
        }
        if (_hoverCursorPickup == null && !_loggedMissingPickup)
        {
            _loggedMissingPickup = true;
            Debug.LogError("[Cursor] Pickup cursor missing (Pickup.png, nwindow.dll GROUP_CURSOR 107); ground drops stay on the arrow.");
        }
        if (_handCursor == null && !_loggedMissingHand)
        {
            _loggedMissingHand = true;
            Debug.LogError("[Cursor] Hand cursor missing (Hand.png, extracted from UWindow.Icons.MouseHand); map/UI hover stays on the arrow.");
        }
    }

    static Transform ResolveLocalPlayerRootForPick()
    {
        Entity local = DomainPacketServices.LocalPlayer;
        if (local != null)
            return local.transform;
        PlayerController player = ControllerPacketServices.Player;
        return player != null ? player.transform : null;
    }

    static LayerMask ResolveClickThroughMask()
    {
        World world = ControllerPacketServices.GameWorld;
        return world != null ? world.ClickThroughMask : 0;
    }

    static Camera ResolvePickCamera()
    {
        CameraController controller = CameraPacketServices.Controller;
        if (controller != null)
        {
            Camera cam = controller.GetComponent<Camera>();
            if (cam != null && cam.enabled && cam.gameObject.activeInHierarchy)
                return cam;
        }

        return Camera.main;
    }

    private void WireManagerInteractionPacketServices()
    {
        ManagerInteractionPacketServices.Bind(dropPicker: _dropPicker);
    }
}
