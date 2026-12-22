using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude MinimapWnd loc buttons + current-zone label:
/// MyLoc / PartyLoc / TargetButton and <c>GetCurrentZoneName</c> → txtVarCurLoc.
/// </summary>
public partial class MapWindow
{
    const string PartyPinTexture = "Data/UI/Map/MinimapPos";
    /// <summary>
    /// Interlude quest mark on the map: <c>L2UI_CH3.Minimap.mapicon_mark</c>, the 32x32 push pin with a yellow
    /// head and a metal needle (the radar itself uses the 8x8 red <c>radar_target</c> dot, the map does not).
    /// </summary>
    public const string QuestPinTexture = "Data/UI/Map/mapicon_mark";
    public const float QuestPinSizePx = 32f;
    /// <summary>Needle tip of <c>mapicon_mark</c> inside its 32x32 texture; the tip marks the quest location.</summary>
    public const float QuestPinTipXPx = 3f;
    public const float QuestPinTipYPx = 26f;

    int _partyLocIndex = -1;
    string _lastCurLocLabel = "";
    int _lastCurLocCellX = int.MinValue;
    int _lastCurLocCellY = int.MinValue;
    readonly List<VisualElement> _worldPartyPins = new();
    VisualElement _worldQuestPin;
    bool _deferPlayerSnap;

    void WireLocButtons(Button myLoc, Button partyLoc, Button targetLoc)
    {
        if (myLoc != null)
            myLoc.clicked += OnClickMyLoc;
        if (partyLoc != null)
            partyLoc.clicked += OnClickPartyLoc;
        else
            Debug.LogError("[MapWindow] PartyLocButton missing from MinimapWnd layout.");
        if (targetLoc != null)
            targetLoc.clicked += OnClickTargetLoc;
        else
            Debug.LogError("[MapWindow] TargetButton missing from MinimapWnd layout.");
    }

    /// <summary>
    /// Interlude <c>OnClickMyLocButton</c> → <c>AdjustMapToPlayerPosition(true)</c>.
    /// </summary>
    void OnClickMyLoc()
    {
        SnapToL2PlayerOrOpenTown(zoomToTown: true);
    }

    /// <summary>
    /// Interlude <c>OnClickPartyLocButton</c> — cycle party members, <c>AdjustMapView(loc, false)</c>.
    /// </summary>
    void OnClickPartyLoc()
    {
        int localId = DomainPacketServices.LocalPlayer != null
            ? DomainPacketServices.LocalPlayer.Identity.Id
            : 0;
        List<MapPartyPositions.MemberPosition> members = MapPartyPositions.SnapshotOrdered(localId);
        if (members.Count == 0)
            return;

        _partyLocIndex = (_partyLocIndex + 1) % members.Count;
        MapPartyPositions.MemberPosition member = members[_partyLocIndex];
        SnapToWorldPoint(member.L2X, member.L2Y, zoomToTown: false);
    }

    /// <summary>
    /// Interlude <c>OnClickTargetButton</c> — pan to active quest direction target.
    /// </summary>
    void OnClickTargetLoc()
    {
        if (!QuestTargetService.TryPrimary(out QuestTarget target))
            return;
        SnapToWorldPoint(target.X, target.Y, zoomToTown: false);
    }

    /// <summary>
    /// Shared Interlude <c>AdjustMapView(player, zoomToTown)</c> for world + detailed.
    /// Town open still snaps the world layer underneath so Reduce lands on the player.
    /// </summary>
    void SnapToL2PlayerOrOpenTown(bool zoomToTown)
    {
        if (!L2MapLocalPlayer.TryMapPlaneFromLocalPlayer(out Vector2 l2XY))
        {
            if (MapPlayerAdjustViewPolicy.ShouldDeferSnapUntilLocalPlayer(localPlayerOnMap: false))
                _deferPlayerSnap = true;
            return;
        }

        _deferPlayerSnap = false;
        SnapToWorldPoint(l2XY.x, l2XY.y, zoomToTown);
    }

    internal void TryApplyDeferredPlayerSnap()
    {
        if (!_deferPlayerSnap)
            return;
        if (!L2MapLocalPlayer.TryMapPlaneFromLocalPlayer(out Vector2 l2XY))
            return;
        _deferPlayerSnap = false;
        SnapToWorldPoint(l2XY.x, l2XY.y, zoomToTown: true);
    }

    /// <summary>
    /// Shared Interlude <c>AdjustMapView(loc, zoomToTown)</c> — one path for MyLoc / Party /
    /// Target / Reduce. World pan always updates; detailed opens only when zoom asks for it.
    /// </summary>
    void SnapToWorldPoint(float l2X, float l2Y, bool zoomToTown)
    {
        if (zoomToTown && _detailedMap != null)
        {
            DetailedMapZoneRecord zone = DetailedMapCatalog.FindByWorldPosition(l2X, l2Y);
            if (zone != null)
            {
                // World under town first — Reduce must not inherit a stale world offset.
                _mapPanner.SnapToWorldL2(l2X, l2Y);
                _detailedMap.Open(zone);
                _detailedMap.PanToWorldL2(l2X, l2Y);
                return;
            }
        }

        if (_detailedMap != null && _detailedMap.IsDetailedOpen)
        {
            DetailedMapZoneRecord open = _detailedMap.OpenZone;
            if (open != null && DetailedMapProjection.ContainsWorldPosition(open, l2X, l2Y))
            {
                _detailedMap.PanToWorldL2(l2X, l2Y);
                return;
            }

            // Leaving a town that does not contain the point — same as Reduce then world snap.
            _detailedMap.Close();
            // Close → OnDetailedMapClosed also snaps player; still snap the requested point.
        }

        _mapPanner.SnapToWorldL2(l2X, l2Y);
    }

    /// <summary>
    /// Interlude <c>SetCurrentLocation</c> / <c>GetCurrentZoneName</c> — prefer detailed-map
    /// zone name, else map-region town cell (same catalog as the zone banner).
    /// </summary>
    void RefreshCurrentPositionLabel()
    {
        if (_isWindowHidden || _windowEle == null)
            return;
        var label = GetElementById("txtVarCurLoc") as Label;
        if (label == null)
            return;
        if (!L2MapLocalPlayer.TryMapPlaneFromLocalPlayer(out Vector2 l2XY))
            return;

        VectorUtils.GetSwMapTile(new Vector3(l2XY.x, l2XY.y, 0f), out int cellX, out int cellY);
        if (cellX == _lastCurLocCellX && cellY == _lastCurLocCellY && !string.IsNullOrEmpty(_lastCurLocLabel))
        {
            if (label.text != _lastCurLocLabel)
                label.text = _lastCurLocLabel;
            return;
        }

        _lastCurLocCellX = cellX;
        _lastCurLocCellY = cellY;

        string name = null;
        if (_detailedMap != null && _detailedMap.IsDetailedOpen && _detailedMap.OpenZone != null)
            name = _detailedMap.OpenZone.name;
        if (string.IsNullOrEmpty(name))
        {
            DetailedMapZoneRecord zone = DetailedMapCatalog.FindByWorldPosition(l2XY.x, l2XY.y);
            if (zone != null)
                name = zone.name;
        }

        if (string.IsNullOrEmpty(name) && ClientMapRegionCatalog.TryResolveTownName(l2XY.x, l2XY.y, out string town))
            name = town;

        if (string.IsNullOrEmpty(name))
        {
            Debug.LogError(
                "[MapWindow] no zone name for L2 (" + ((int)l2XY.x) + "," + ((int)l2XY.y) +
                ") cell (" + cellX + "," + cellY + ")");
            name = ((int)l2XY.x) + ", " + ((int)l2XY.y);
        }

        _lastCurLocLabel = name;
        label.text = name;
    }

    void RefreshWorldOverlayPins()
    {
        if (_isWindowHidden || _mapPanner == null || _detailedMap == null || _detailedMap.IsDetailedOpen)
        {
            SetWorldPinsVisible(false);
            return;
        }

        VisualElement map = _mapPanner.MapElement;
        if (map == null)
            return;

        SetWorldPinsVisible(true);
        EnsureWorldPartyPinCount(map, MapPartyPositions.Positions.Count);
        int i = 0;
        int localId = DomainPacketServices.LocalPlayer != null
            ? DomainPacketServices.LocalPlayer.Identity.Id
            : 0;
        foreach (KeyValuePair<int, MapPartyPositions.MemberPosition> kv in MapPartyPositions.Positions)
        {
            if (kv.Key == localId)
                continue;
            if (i >= _worldPartyPins.Count)
                break;
            VisualElement pin = _worldPartyPins[i++];
            Vector2 mapPx = DetailedMapProjection.ProjectWorldMapPixel(kv.Value.L2X, kv.Value.L2Y);
            float mw = pin.style.width.value.value;
            float mh = pin.style.height.value.value;
            if (mw <= 0f)
                mw = 24f;
            if (mh <= 0f)
                mh = 24f;
            pin.style.left = mapPx.x - mw * 0.5f;
            pin.style.top = mapPx.y - mh * 0.5f;
            pin.style.display = DisplayStyle.Flex;
        }

        for (; i < _worldPartyPins.Count; i++)
            _worldPartyPins[i].style.display = DisplayStyle.None;

        if (_worldQuestPin == null)
        {
            _worldQuestPin = MakeWorldPin(map, QuestPinTexture, QuestPinSizePx);
            _worldQuestPin.name = "world-quest-pin";
        }

        if (QuestTargetService.TryPrimary(out QuestTarget target))
        {
            Vector2 q = DetailedMapProjection.ProjectWorldMapPixel(target.X, target.Y);
            _worldQuestPin.style.left = q.x - QuestPinTipXPx;
            _worldQuestPin.style.top = q.y - QuestPinTipYPx;
            _worldQuestPin.style.display = DisplayStyle.Flex;
        }
        else
        {
            _worldQuestPin.style.display = DisplayStyle.None;
        }
    }

    void EnsureWorldPartyPinCount(VisualElement map, int count)
    {
        while (_worldPartyPins.Count < count)
            _worldPartyPins.Add(MakeWorldPin(map, PartyPinTexture, 24f));
    }

    static VisualElement MakeWorldPin(VisualElement map, string texturePath, float size)
    {
        var pin = new VisualElement();
        pin.pickingMode = PickingMode.Ignore;
        pin.style.position = Position.Absolute;
        pin.style.width = size;
        pin.style.height = size;
        Texture2D tex = Resources.Load<Texture2D>(texturePath);
        if (tex != null)
            pin.style.backgroundImage = new StyleBackground(tex);
        else
            Debug.LogError("[MapWindow] missing map pin texture Resources key '" + texturePath + "'.");
        map.Add(pin);
        return pin;
    }

    void SetWorldPinsVisible(bool visible)
    {
        DisplayStyle d = visible ? DisplayStyle.Flex : DisplayStyle.None;
        for (int i = 0; i < _worldPartyPins.Count; i++)
            _worldPartyPins[i].style.display = d;
        if (_worldQuestPin != null && !visible)
            _worldQuestPin.style.display = DisplayStyle.None;
    }
}
