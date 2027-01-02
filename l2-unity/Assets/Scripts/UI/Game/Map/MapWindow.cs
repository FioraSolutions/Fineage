using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class MapWindow : L2PopupWindow
{
    private static MapWindow _instance;
    private const string _mapTemplateName = "Data/UI/_Elements/Game/Map/MapAdenTemplate";
    private VisualTreeAsset _mapTemplate;
    private MapPanner _mapPanner;
    private MapMarkerFollowCamera _mapMarkerFollowCamera;
    private DetailedMapOverlay _detailedMap;
    [Obsolete("Use [Inject] / PacketServices instead")]
    public static MapWindow Instance { get { return _instance; } }

    private void Awake()
    {
        if (_instance == null)
        {
            _mapPanner = new MapPanner();
            _mapMarkerFollowCamera = new MapMarkerFollowCamera();
            _instance = this;
            WireHudCorePacketServices();

        }
        else
        {
            Destroy(this);
        }
    }

    
    private void Start()
    {
        WireHudCorePacketServices();
    }

    private void WireHudCorePacketServices()
    {
        HudCorePacketServices.Bind(map: this);
    }

    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/Map/MapWindow");
        _mapTemplate = LoadAsset(_mapTemplateName);
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);

        InterludeWindowLayout.Apply(_windowEle, "MinimapWnd");
        _windowEle.pickingMode = PickingMode.Position;

        VisualElement minimap = GetElementById("Minimap");
        VisualElement host = GetElementById("map-host");
        if (minimap == null || host == null)
        {
            Debug.LogError("[MapWindow] Minimap or map-host is missing from the extracted layout.");
            yield break;
        }

        minimap.pickingMode = PickingMode.Position;
        minimap.style.overflow = Overflow.Hidden;
        minimap.Add(host);
        host.style.position = Position.Absolute;
        host.style.left = 0f;
        host.style.top = 0f;
        host.style.right = 0f;
        host.style.bottom = 0f;
        host.style.overflow = Overflow.Hidden;
        if (_mapTemplate != null)
            host.Add(_mapTemplate.Instantiate());

        BindWorldMap(host);

        // Keep the extracted 328×328 Minimap hole. Percent sizing on TemplateContainer
        // often resolves to 0 height and leaves the opaque-black MapBack hole empty.
        VisualElement inject = host.Q("inject_content");
        if (inject != null)
        {
            inject.style.position = Position.Absolute;
            inject.style.left = 0f;
            inject.style.top = 0f;
            inject.style.right = 0f;
            inject.style.bottom = 0f;
            inject.style.width = Length.Percent(100f);
            inject.style.height = Length.Percent(100f);
        }

        VisualElement viewport = host.Q("viewport");
        if (viewport != null)
        {
            viewport.style.position = Position.Absolute;
            viewport.style.left = 0f;
            viewport.style.top = 0f;
            viewport.style.width = 328f;
            viewport.style.height = 328f;
            viewport.style.flexGrow = 0f;
        }

        Button button = GetElementById("MyLocButton") as Button;
        Button partyButton = GetElementById("PartyLocButton") as Button;
        Button targetButton = GetElementById("TargetButton") as Button;
        VisualElement map = host.Q("map");
        VisualElement marker = host.Q("minimapPos");
        if (viewport == null || map == null || marker == null || button == null || partyButton == null)
        {
            Debug.LogError("[MapWindow] map viewport, marker, MyLocButton, or PartyLocButton is missing.");
        }
        else
        {
            _mapPanner.SetElements(viewport, map, marker, button);
            _mapPanner.RegisterCallback();
            _detailedMap = new DetailedMapOverlay(map, host.Q("town-map-layer"));
            _detailedMap.Opened += OnDetailedMapOpened;
            _detailedMap.Closed += OnDetailedMapClosed;
            WireLocButtons(button, partyButton, targetButton);
            _mapMarkerFollowCamera.SetElement(marker);
            VisualElement detailedPin = host.Q("town-map-marker");
            if (detailedPin == null)
                Debug.LogError("[MapWindow] town-map-marker missing — detailed-map arrow cannot turn.");
            else
                _mapMarkerFollowCamera.SetDetailedMarker(detailedPin);
        }

        // Interlude MapButton_ZoomOut (minus): only while a town/dungeon map is open.
        Button reduce = GetElementById("btnReduce") as Button;
        if (reduce != null)
        {
            reduce.clicked += () => _detailedMap?.Close();
            SetReduceVisible(false);
        }
        else
        {
            Debug.LogError("[MapWindow] btnReduce missing from MinimapWnd layout.");
        }

        // FrameBack title strip from InterludeWindowTitleChrome (xdat title "Map").
        VisualElement dragArea = GetElementByClass("drag-area");
        if (dragArea == null)
            dragArea = _windowEle;
        DragManipulator drag = new DragManipulator(dragArea, _windowEle);
        dragArea.AddManipulator(drag);
        RegisterClickWindowEvent(_windowEle, dragArea);
        RegisterCloseWindowEventByName(InterludeWindowTitleChrome.CloseButtonName);
        RegisterCloseWindowEvent("btn-close-frame");
        L2InterludeHudSkinPipeline.ValidateTextures(
            InterludeHudWindowCatalog.MinimapWnd,
            nameof(MapWindow));

        // Vignette shadows must sit above the map hole (xdat order can lose to map-host).
        BringChromeAboveMap("texShadowTop");
        BringChromeAboveMap("texShadowBottom");

        SubscribeGameTimeClock();
        ApplyMapChrome();

        yield return new WaitForEndOfFrame();
    }

    void BringChromeAboveMap(string name)
    {
        VisualElement ele = GetElementById(name);
        if (ele == null || _windowEle == null)
            return;
        ele.pickingMode = PickingMode.Ignore;
        ele.BringToFront();
    }

    const string WorldMapResource = "Data/UI/Map/WorldMap_Black";

    static void BindWorldMap(VisualElement host)
    {
        VisualElement map = host.Q("map");
        if (map == null)
        {
            Debug.LogError("[MapWindow] map element is missing from MapAdenTemplate.");
            return;
        }

        // right/bottom together with left/top stretch the 1812×2620 art into the
        // 328 hole, and resource() on the multi-sprite import paints nothing.
        map.style.right = StyleKeyword.Auto;
        map.style.bottom = StyleKeyword.Auto;
        map.style.position = Position.Absolute;

        // WorldMap_Black is imported as Sprite (Multiple). StyleBackground(Texture2D)
        // on that import paints a flat sheet; the sprite rect paints the composed art.
        Sprite[] sprites = Resources.LoadAll<Sprite>(WorldMapResource);
        if (sprites != null && sprites.Length > 0 && sprites[0] != null)
        {
            Sprite sprite = sprites[0];
            float w = sprite.rect.width;
            float h = sprite.rect.height;
            map.style.backgroundImage = new StyleBackground(sprite);
            map.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            map.style.backgroundSize = new BackgroundSize(new Length(w), new Length(h));
            map.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            map.style.width = w;
            map.style.height = h;
            return;
        }

        Texture2D texture = Resources.Load<Texture2D>(WorldMapResource);
        if (texture == null)
        {
            Debug.LogError("[MapWindow] world map texture '" + WorldMapResource + "' did not load.");
            return;
        }

        // Interlude MinimapCtrl draws L2Font-e Minimap.int_worldmap* as opaque tiles.
        // Composed WorldMap_Black must keep alpha=255; a zero-alpha export paints
        // nothing and the MapBack hole shows as an empty pane.
        map.style.backgroundImage = new StyleBackground(texture);
        map.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
        map.style.backgroundSize = new BackgroundSize(
            new Length(texture.width), new Length(texture.height));
        map.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        map.style.width = texture.width;
        map.style.height = texture.height;
    }

    public void LateUpdate()
    {
        if (_mapPanner == null)
            return;
        // World-map pin follows only while the town/dungeon layer is closed.
        if (_detailedMap == null || !_detailedMap.IsDetailedOpen)
            _mapPanner.UpdateMarker(_isWindowHidden);
        _detailedMap?.UpdateMarkers();
        RefreshCurrentPositionLabel();
        RefreshWorldOverlayPins();
        TryApplyDeferredPlayerSnap();
        // Orbit look yaw from CameraController (not Camera.main) — same as QuestRadarHud.
        if (!_isWindowHidden)
            _mapMarkerFollowCamera.TurnUpdate(false, ResolveLookYaw());
    }

    void OnDetailedMapOpened() => SetReduceVisible(true);

    /// <summary>
    /// Interlude <c>btnReduce</c> → <c>RequestReduceBtn</c>: leave town layer, then same
    /// <c>AdjustMapView(player, false)</c> path as Current Loc (world snap, no re-zoom).
    /// </summary>
    void OnDetailedMapClosed()
    {
        SetReduceVisible(false);
        SnapToL2PlayerOrOpenTown(zoomToTown: false);
    }

    void SetReduceVisible(bool visible)
    {
        VisualElement reduce = GetElementById("btnReduce");
        if (reduce == null)
            return;
        reduce.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    public void TurnMarker(Camera targetCamera)
    {
        _mapMarkerFollowCamera.TurnUpdate(_isWindowHidden, ResolveLookYaw());
    }

    public override void ShowWindow()
    {
        SubscribeGameTimeClock();
        RefreshMinimapGameTime();
        _mapPanner.SetDisabled(false);
        float yaw = ResolveLookYaw();
        _mapMarkerFollowCamera.ManualTurnUpdate(yaw);
        base.ShowWindow();
        // OnShow → AdjustMapToPlayerPosition(true).
        OnClickMyLoc();
        _mapMarkerFollowCamera.TurnUpdate(false, yaw);
    }

    /// <summary>
    /// Look yaw for map pin. Fineage.UI cannot reference CameraPacketServices — resolve here.
    /// </summary>
    static float ResolveLookYaw()
    {
        CameraController camera = CameraPacketServices.Controller;
        if (camera != null)
        {
            Vector3 fwd = camera.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 1e-6f)
                return Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        }

        Camera main = Camera.main;
        return main != null ? main.transform.eulerAngles.y : 0f;
    }

    public override void HideWindow()
    {
        _mapPanner.SetDisabled(true);
        if (_detailedMap != null)
            _mapPanner.MoveMarkerToOrigin();
        _detailedMap?.Close();
        SetReduceVisible(false);
        base.HideWindow();
    }
}

