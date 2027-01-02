using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class NpcCursorManager : MonoBehaviour
{
    void OnEnable()
    {
        ActiveCount++;
    }

    void OnDisable()
    {
        ActiveCount--;
        // The next owner (another manager, or the lobby host) must set its own cursor, not trust a stale one.
        GameCursor.Invalidate();
    }

    private void Awake()
    {
        App.InjectGameObject(gameObject);
        WireManagerInteractionPacketServices();
    }

    void Start()
    {
        WireManagerInteractionPacketServices();
        // Icons may not be bound yet when the component is added at spawn (#1907); Update retries.
        TryReloadCursors();
        if (CombatTrace.Enabled)
            CombatTrace.Write("cursor.manager", "go=" + gameObject.name + " icons=" + (IconPacketServices.Icons != null) +
                " default=" + (_defaultCursor != null) + " attack=" + (_hoverCursorAtk != null));
    }

    // The Editor Game view (and the OS on alt-tab) drops a custom cursor when focus leaves; re-apply on return.
    void OnApplicationFocus(bool focused)
    {
        if (focused)
            GameCursor.Invalidate();
    }

    void Update()
    {
        if (_defaultCursor == null)
            TryReloadCursors();

        Camera cam = ResolvePickCamera();
        L2UI ui = SystemUIPacketServices.Ui;
        VisualElement uiPicked = ui != null ? ui.GetPointerPickedElement() : null;
        bool pointerOverPanel = ui != null && ui.IsPointerOverPanel();

        WorldPointerPick.Kind worldKind = WorldPointerPick.Kind.None;
        Entity entity = null;

        if (cam != null)
        {
            Ray ray = cam.ScreenPointToRay(PollInput.MousePosition);
            ItemDropPicker dropPicker = DropPicker;
            Transform localPlayerRoot = ResolveLocalPlayerRootForPick();
            WorldPointerPick.Resolve(
                ray,
                PickDistance,
                ResolveClickThroughMask(),
                dropPicker,
                _stickyDropItem,
                localPlayerRoot,
                out WorldPointerPick.Result pick);

            _stickyDropItem = pick.PickKind == WorldPointerPick.Kind.Drop ? pick.Drop : null;
            worldKind = pick.PickKind;
            entity = pick.Entity;
        }

        var request = new L2InterludeCursorResolver.Request
        {
            WorldKind = worldKind,
            Entity = entity,
            UiPicked = uiPicked,
            PointerOverPanel = pointerOverPanel,
            ForceAttack = GameCtrl.IsHeld,
        };

        L2InterludeCursorResolver.ResolvedKind resolved = L2InterludeCursorResolver.ResolveKind(in request);
        ApplyResolved(resolved);
    }

    void ApplyResolved(L2InterludeCursorResolver.ResolvedKind resolved)
    {
        string assetName = L2InterludeCursorResolver.AssetName(resolved);
        Texture2D texture = LoadCursorTexture(assetName);
        if (texture == null)
            return;

        int id = L2InterludeCursorResolver.GameCursorId(resolved);
        Vector2 hotspot = L2InterludeCursorResolver.Hotspot(resolved);
        GameCursor.Apply(id, texture, hotspot);
    }
}