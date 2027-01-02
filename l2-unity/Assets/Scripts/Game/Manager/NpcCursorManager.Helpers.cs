using UnityEngine;
using VContainer;

public partial class NpcCursorManager : MonoBehaviour
{
    private Texture2D _defaultCursor;
    private Texture2D _hoverCursorAtk;
    private Texture2D _hoverCursorTalk;
    private Texture2D _hoverCursorPickup;
    private Texture2D _handCursor;
    private bool _loggedMissing;
    private bool _loggedMissingPickup;
    private bool _loggedMissingHand;

    Texture2D LoadCursorTexture(string assetName)
    {
        switch (assetName)
        {
            case L2InterludeGameCursorCatalog.DefaultAsset:
                return _defaultCursor;
            case L2InterludeGameCursorCatalog.AttackAsset:
                return _hoverCursorAtk;
            case L2InterludeGameCursorCatalog.TalkAsset:
                return _hoverCursorTalk;
            case L2InterludeGameCursorCatalog.PickupAsset:
                return _hoverCursorPickup;
            case L2InterludeGameCursorCatalog.HandAsset:
                return _handCursor;
            default:
                Debug.LogError("[Cursor] Unknown cursor asset name \"" + assetName + "\"; the OS cursor stays.");
                return null;
        }
    }

    void TryReloadCursors()
    {
        IconManager icons = IconPacketServices.Icons;
        if (icons == null)
            return;
        _defaultCursor = icons.LoadCursorByName(L2InterludeGameCursorCatalog.DefaultAsset);
        _hoverCursorAtk = icons.LoadCursorByName(L2InterludeGameCursorCatalog.AttackAsset);
        _hoverCursorTalk = icons.LoadCursorByName(L2InterludeGameCursorCatalog.TalkAsset);
        _hoverCursorPickup = icons.LoadCursorByName(L2InterludeGameCursorCatalog.PickupAsset);
        _handCursor = icons.LoadCursorByName(L2InterludeGameCursorCatalog.HandAsset);
        GameCursor.Invalidate();
        if (_defaultCursor == null && !_loggedMissing)
        {
            _loggedMissing = true;
            Debug.LogError("[Cursor] Default cursor texture did not load (IconManager.LoadCursorByName(\"" +
                L2InterludeGameCursorCatalog.DefaultAsset + "\") returned null); the OS cursor stays.");
        }
        if (_hoverCursorPickup == null && !_loggedMissingPickup)
        {
            _loggedMissingPickup = true;
            Debug.LogError("[Cursor] Pickup cursor missing (" + L2InterludeGameCursorCatalog.PickupAsset +
                ".png, nwindow.dll GROUP_CURSOR " + L2InterludeGameCursorCatalog.PickupGroupCursorId +
                "); ground drops and the map stay on the arrow.");
        }
        if (_handCursor == null && !_loggedMissingHand)
        {
            _loggedMissingHand = true;
            Debug.LogError("[Cursor] Hand cursor missing (" + L2InterludeGameCursorCatalog.HandAsset +
                ".png, extracted from UWindow.Icons.MouseHand); clickable UI hover stays on the arrow.");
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