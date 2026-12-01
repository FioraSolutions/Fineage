using UnityEngine;
using VContainer;

public partial class NpcCursorManager : MonoBehaviour
{
    static void ApplyCursor(int id, Texture2D texture) => GameCursor.Apply(id, texture);

    void TryReloadCursors()
    {
        IconManager icons = IconPacketServices.Icons;
        if (icons == null)
            return;
        _defaultCursor = icons.LoadCursorByName("Default");
        _hoverCursorAtk = icons.LoadCursorByName("Attack");
        _hoverCursorTalk = icons.LoadCursorByName("Talk");
        _hoverCursorPickup = icons.LoadCursorByName("Pickup");
        GameCursor.Invalidate();
        if (_defaultCursor == null && !_loggedMissing)
        {
            _loggedMissing = true;
            Debug.LogError("[Cursor] Default cursor texture did not load (IconManager.LoadCursorByName(\"Default\") returned null); the OS cursor stays.");
        }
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
