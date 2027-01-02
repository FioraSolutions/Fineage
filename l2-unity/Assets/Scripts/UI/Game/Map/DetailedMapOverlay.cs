using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude detailed/town map inside the Minimap 328×328 hole: '+' hotspots on the world map,
/// full-bleed TownMap art, pan, player/party pins. Close is MinimapWnd <c>btnReduce</c> (minus) —
/// Interlude has no invented X on the detailed layer.
/// </summary>
public sealed class DetailedMapOverlay
{
    readonly VisualElement _worldMap;
    readonly VisualElement _layer;
    readonly VisualElement _layerImage;
    readonly VisualElement _layerMarkersRoot;
    readonly VisualElement _playerMarker;
    readonly List<Button> _hotspotButtons = new();
    readonly List<VisualElement> _partyMarkers = new();
    VisualElement _questPin;

    DetailedMapZoneRecord _openZone;
    Vector2 _panOffset;
    Vector2 _lastPointer;
    bool _dragging;

    const string PlusTexture = "Data/UI/Map/Town/btn_town_plus";
    const string PlusOverTexture = "Data/UI/Map/Town/btn_town_plus_over";
    const string PartyPinTexture = "Data/UI/Map/MinimapPos";
    const float HoleSize = 328f;

    public bool IsDetailedOpen => _openZone != null;
    public event Action Opened;
    public event Action Closed;

    /// <summary>Refreshes world-map hotspot tooltips after locale or zone tables reload.</summary>
    public void RefreshHotspotTooltips()
    {
        DetailedMapCatalog.EnsureLoaded();
        for (int i = 0; i < _hotspotButtons.Count; i++)
        {
            Button btn = _hotspotButtons[i];
            if (btn == null)
                continue;
            string suffix = btn.name.StartsWith("detailed-map-plus-", System.StringComparison.Ordinal)
                ? btn.name.Substring("detailed-map-plus-".Length)
                : null;
            if (string.IsNullOrEmpty(suffix))
                continue;
            foreach (DetailedMapZoneRecord zone in DetailedMapCatalog.Zones)
            {
                if (zone == null || zone.id != suffix)
                    continue;
                btn.tooltip = zone.name;
                break;
            }
        }
    }

    public DetailedMapOverlay(VisualElement worldMap, VisualElement layer)
    {
        _worldMap = worldMap;
        _layer = layer;

        _layerImage = layer?.Q<VisualElement>("town-map-image");
        _layerMarkersRoot = layer?.Q<VisualElement>("town-map-markers");
        _playerMarker = layer?.Q<VisualElement>("town-map-marker");

        if (_layer != null)
        {
            _layer.pickingMode = PickingMode.Position;
            _layer.RegisterCallback<PointerDownEvent>(OnPointerDown);
            _layer.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            _layer.RegisterCallback<PointerUpEvent>(OnPointerUp);
            _layer.RegisterCallback<PointerCancelEvent>(OnPointerCancel);
        }

        DetailedMapCatalog.EnsureLoaded();
        BuildHotspotButtons();
    }

    void BuildHotspotButtons()
    {
        foreach (DetailedMapZoneRecord zone in DetailedMapCatalog.Zones)
        {
            if (zone == null || !zone.HasWorldMapHotspot)
                continue;

            var btn = new Button();
            btn.name = $"detailed-map-plus-{zone.id}";
            btn.pickingMode = PickingMode.Position;
            btn.style.position = Position.Absolute;
            btn.style.width = DetailedMapProjection.HotspotButtonSize;
            btn.style.height = DetailedMapProjection.HotspotButtonSize;
            btn.style.left = zone.hotspotMapX;
            btn.style.top = zone.hotspotMapY;
            btn.style.marginLeft = 0;
            btn.style.marginTop = 0;
            btn.style.paddingLeft = 0;
            btn.style.paddingRight = 0;
            btn.style.paddingTop = 0;
            btn.style.paddingBottom = 0;
            btn.style.backgroundImage = new StyleBackground(Resources.Load<Texture2D>(PlusTexture));
            btn.style.borderTopWidth = 0;
            btn.style.borderBottomWidth = 0;
            btn.style.borderLeftWidth = 0;
            btn.style.borderRightWidth = 0;
            btn.style.backgroundColor = Color.clear;
            btn.text = "";
            btn.tooltip = zone.name;
            btn.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                // Same AdjustMapView as Current Loc / auto-open — center on player when in zone.
                Open(zone, centerOnPlayer: true);
            });
            btn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                var over = Resources.Load<Texture2D>(PlusOverTexture);
                if (over != null)
                    btn.style.backgroundImage = new StyleBackground(over);
            });
            btn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                var normal = Resources.Load<Texture2D>(PlusTexture);
                if (normal != null)
                    btn.style.backgroundImage = new StyleBackground(normal);
            });
            btn.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());

            _worldMap.Add(btn);
            _hotspotButtons.Add(btn);
        }
    }

    public bool TryAutoOpenForPlayer()
    {
        PlayerController player = ControllerPacketServices.Player;
        if (player == null)
            return false;

        Vector2 l2 = PlayerL2(player);
        DetailedMapZoneRecord zone = DetailedMapCatalog.FindByWorldPosition(l2.x, l2.y);
        if (zone == null)
            return false;

        Open(zone, centerOnPlayer: true);
        return true;
    }

    public void Open(DetailedMapZoneRecord zone) => Open(zone, centerOnPlayer: true);

    public void Open(DetailedMapZoneRecord zone, bool centerOnPlayer)
    {
        if (zone == null || _layer == null)
            return;

        if (string.IsNullOrEmpty(zone.importedResource))
        {
            Debug.LogError(
                $"[DetailedMap] Missing texture for zone '{zone.name}' (id={zone.id}). " +
                $"Expected {zone.ExpectedTextureLabel}. " +
                "Export from the Interlude client and import to Resources — see docs/research/detailed-maps-assets.md.");
            return;
        }

        Texture2D tex = Resources.Load<Texture2D>(zone.importedResource);
        if (tex == null)
        {
            Debug.LogError(
                $"[DetailedMap] Resources.Load failed for zone '{zone.name}' (id={zone.id}), " +
                $"path='{zone.importedResource}', expected original {zone.ExpectedTextureLabel}.");
            return;
        }

        _openZone = zone;
        float texW = zone.mapPixelWidth > 0 ? zone.mapPixelWidth : tex.width;
        float texH = zone.mapPixelHeight > 0 ? zone.mapPixelHeight : tex.height;

        if (_layerImage != null)
        {
            _layerImage.style.backgroundImage = new StyleBackground(tex);
            _layerImage.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            _layerImage.style.width = texW;
            _layerImage.style.height = texH;
            _layerImage.style.left = 0f;
            _layerImage.style.top = 0f;
        }

        SetHotspotsVisible(false);
        _layer.style.display = DisplayStyle.Flex;
        UpdateMarkers();

        // Interlude AdjustMapView on town open — center on player (plus / MyLoc / auto-open).
        // Corner (0,0) only if the player is not inside this zone.
        if (centerOnPlayer && PlayerInOpenZone(out float l2X, out float l2Y))
            PanToWorldL2(l2X, l2Y);
        else
        {
            _panOffset = Vector2.zero;
            ApplyPan();
        }

        Opened?.Invoke();
    }

    bool PlayerInOpenZone(out float l2X, out float l2Y)
    {
        l2X = 0f;
        l2Y = 0f;
        if (_openZone == null)
            return false;
        PlayerController player = ControllerPacketServices.Player;
        if (player == null)
            return false;
        Vector2 l2 = PlayerL2(player);
        l2X = l2.x;
        l2Y = l2.y;
        return DetailedMapProjection.ContainsWorldPosition(_openZone, l2X, l2Y);
    }

    public void Close()
    {
        if (_openZone == null && (_layer == null || _layer.style.display == DisplayStyle.None))
            return;

        _openZone = null;
        _dragging = false;
        if (_questPin != null)
            _questPin.style.display = DisplayStyle.None;
        if (_layer != null)
            _layer.style.display = DisplayStyle.None;
        SetHotspotsVisible(true);
        Closed?.Invoke();
    }

    void SetHotspotsVisible(bool visible)
    {
        DisplayStyle display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        for (int i = 0; i < _hotspotButtons.Count; i++)
            _hotspotButtons[i].style.display = display;
    }

    static Vector2 PlayerL2(PlayerController player)
    {
        if (player == null)
            return Vector2.zero;

        Entity entity = player.GetComponent<Entity>();
        if (entity != null && entity.Identity != null)
        {
            Vector3 l2j = entity.Identity.GetL2jPos(player.GetPlayerPosition());
            return L2MapCoordinates.MapPlaneFromL2jVector(l2j);
        }

        return L2MapCoordinates.MapPlaneFromUnity(player.GetPlayerPosition());
    }

    public void UpdateMarkers()
    {
        if (_openZone == null || _layerImage == null)
            return;

        float w = _layerImage.style.width.value.value;
        float h = _layerImage.style.height.value.value;
        if (w <= 0f) w = _layerImage.layout.width;
        if (h <= 0f) h = _layerImage.layout.height;
        if (w <= 0f || h <= 0f)
            return;

        PlacePlayerMarker(w, h);
        PlacePartyMarkers(w, h);
        PlaceQuestPin(w, h);
    }

    void PlacePlayerMarker(float uiW, float uiH)
    {
        if (_playerMarker == null)
            return;

        PlayerController player = ControllerPacketServices.Player;
        if (player == null)
            return;

        Vector2 l2 = PlayerL2(player);
        Vector2 ui = DetailedMapProjection.ProjectDetailedToUi(_openZone, l2.x, l2.y, uiW, uiH);
        float mw = _playerMarker.layout.width > 0 ? _playerMarker.layout.width : 32f;
        float mh = _playerMarker.layout.height > 0 ? _playerMarker.layout.height : 32f;
        _playerMarker.style.left = ui.x - mw * 0.5f;
        _playerMarker.style.top = ui.y - mh * 0.5f;
    }

    /// <summary>Current Loc. — snap the town/dungeon viewport to the player pin once.</summary>
    public void PanToPlayer()
    {
        PlayerController player = ControllerPacketServices.Player;
        if (player == null)
            return;
        Vector2 l2 = PlayerL2(player);
        PanToWorldL2(l2.x, l2.y);
    }

    /// <summary>Party Loc / Target Loc — center detailed viewport on an L2 plane point.</summary>
    public void PanToWorldL2(float l2X, float l2Y)
    {
        if (_openZone == null || _layerImage == null)
            return;
        float w = _layerImage.style.width.value.value;
        float h = _layerImage.style.height.value.value;
        if (w <= 0f || h <= 0f)
            return;

        Vector2 ui = DetailedMapProjection.ProjectDetailedToUi(_openZone, l2X, l2Y, w, h);
        _panOffset.x = Mathf.Clamp(ui.x - HoleSize * 0.5f, 0f, Mathf.Max(0f, w - HoleSize));
        _panOffset.y = Mathf.Clamp(ui.y - HoleSize * 0.5f, 0f, Mathf.Max(0f, h - HoleSize));
        ApplyPan();
    }

    public DetailedMapZoneRecord OpenZone => _openZone;

    void ApplyPan()
    {
        if (_layerImage == null)
            return;
        _layerImage.style.left = -_panOffset.x;
        _layerImage.style.top = -_panOffset.y;
    }

    void OnPointerDown(PointerDownEvent evt)
    {
        if (_openZone == null)
            return;
        _dragging = true;
        _lastPointer = evt.localPosition;
        _layer.CapturePointer(evt.pointerId);
        evt.StopPropagation();
    }

    void OnPointerMove(PointerMoveEvent evt)
    {
        if (!_dragging || _openZone == null || _layerImage == null)
            return;

        Vector2 local = evt.localPosition;
        Vector2 delta = local - _lastPointer;
        _lastPointer = local;

        float w = _layerImage.style.width.value.value;
        float h = _layerImage.style.height.value.value;
        _panOffset.x = Mathf.Clamp(_panOffset.x - delta.x, 0f, Mathf.Max(0f, w - HoleSize));
        _panOffset.y = Mathf.Clamp(_panOffset.y - delta.y, 0f, Mathf.Max(0f, h - HoleSize));
        ApplyPan();
        evt.StopPropagation();
    }

    void OnPointerUp(PointerUpEvent evt)
    {
        if (!_dragging)
            return;
        _dragging = false;
        _layer.ReleasePointer(evt.pointerId);
        evt.StopPropagation();
    }

    void OnPointerCancel(PointerCancelEvent evt)
    {
        if (!_dragging)
            return;
        _dragging = false;
        _layer.ReleasePointer(evt.pointerId);
    }

    void PlaceQuestPin(float uiW, float uiH)
    {
        if (_layerMarkersRoot == null)
            return;

        if (!QuestTargetService.TryPrimary(out QuestTarget target)
            || !DetailedMapProjection.ContainsWorldPosition(_openZone, target.X, target.Y))
        {
            if (_questPin != null)
                _questPin.style.display = DisplayStyle.None;
            return;
        }

        if (_questPin == null)
        {
            _questPin = new VisualElement();
            _questPin.name = "town-quest-pin";
            _questPin.pickingMode = PickingMode.Ignore;
            _questPin.style.position = Position.Absolute;
            _questPin.style.width = MapWindow.QuestPinSizePx;
            _questPin.style.height = MapWindow.QuestPinSizePx;
            Texture2D tex = Resources.Load<Texture2D>(MapWindow.QuestPinTexture);
            if (tex != null)
                _questPin.style.backgroundImage = new StyleBackground(tex);
            else
                Debug.LogError("[DetailedMap] missing quest pin texture Resources key '" + MapWindow.QuestPinTexture + "'.");
            _layerMarkersRoot.Add(_questPin);
        }

        Vector2 ui = DetailedMapProjection.ProjectDetailedToUi(_openZone, target.X, target.Y, uiW, uiH);
        _questPin.style.left = ui.x - MapWindow.QuestPinTipXPx;
        _questPin.style.top = ui.y - MapWindow.QuestPinTipYPx;
        _questPin.style.display = DisplayStyle.Flex;
    }

    void PlacePartyMarkers(float uiW, float uiH)
    {
        if (_layerMarkersRoot == null)
            return;

        int localId = DomainPacketServices.LocalPlayer != null
            ? DomainPacketServices.LocalPlayer.Identity.Id
            : 0;

        var visible = new List<MapPartyPositions.MemberPosition>();
        foreach (KeyValuePair<int, MapPartyPositions.MemberPosition> kv in MapPartyPositions.Positions)
        {
            if (kv.Key == localId)
                continue;
            if (!DetailedMapProjection.ContainsWorldPosition(_openZone, kv.Value.L2X, kv.Value.L2Y))
                continue;
            visible.Add(kv.Value);
        }

        while (_partyMarkers.Count < visible.Count)
        {
            var marker = new VisualElement();
            marker.style.position = Position.Absolute;
            marker.style.width = 16;
            marker.style.height = 16;
            marker.style.backgroundImage = new StyleBackground(Resources.Load<Texture2D>(PartyPinTexture));
            _layerMarkersRoot.Add(marker);
            _partyMarkers.Add(marker);
        }

        for (int i = 0; i < _partyMarkers.Count; i++)
        {
            bool show = i < visible.Count;
            _partyMarkers[i].style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show)
                continue;

            MapPartyPositions.MemberPosition pos = visible[i];
            Vector2 ui = DetailedMapProjection.ProjectDetailedToUi(
                _openZone, pos.L2X, pos.L2Y, uiW, uiH);
            _partyMarkers[i].style.left = ui.x - 8f;
            _partyMarkers[i].style.top = ui.y - 8f;
        }
    }
}
