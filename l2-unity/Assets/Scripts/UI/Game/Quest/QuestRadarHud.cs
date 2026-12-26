using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Compass in <c>RadarContainerWnd</c> (102×102, native Interlude <c>interface.xdat</c> layout).
/// Draws <c>radar_back</c> (rotated opposite camera yaw, Y-squashed by camera pitch on <c>RadarDiscTilt</c>),
/// <c>radar_arrow</c> (centre quest direction arrow on <c>RadarDiscTilt</c>, rotated independently toward
/// the active quest target), native 16x16 red <c>radar_n</c> outside the north needle tip, <c>radar_myself</c>
/// silhouette anchored by its feet (#2933), and 6.72 px <c>radar_target</c> blips (<c>TargetTexturePx * DiscScale</c>) clamped to the scaled rim (#2896).
/// </summary>
public sealed class QuestRadarHud : MonoBehaviour
{
    readonly List<QuestTarget> _targets = new();
    readonly List<VisualElement> _targetBlips = new();

    VisualElement _host;
    VisualElement _icons;
    VisualElement _compass;
    VisualElement _discTilt;
    VisualElement _back;
    VisualElement _arrow;
    VisualElement _north;
    VisualElement _self;
    Texture2D _targetTexture;
    float _sizePx;
    float _appliedVerticalScale = -1f;
    bool _assetsFailed;
    bool _ready;



    void OnDestroy()
    {
        if (_host != null && _host.parent != null)
            _host.RemoveFromHierarchy();
        if (_icons != null && _icons.parent != null)
            _icons.RemoveFromHierarchy();
    }

    void LateUpdate()
    {
        if (!EnsureUi())
            return;

        PlayerEntity player = DomainPacketServices.LocalPlayer;
        if (player == null)
        {
            SetHudVisible(false);
            return;
        }

        SetHudVisible(true);

        Vector3 camFwd3D = ResolveRadarCameraForward(player);
        float pitchDeg = QuestRadarOrientation.CameraPitchDegrees(camFwd3D);
        float verticalScale = QuestRadarOrientation.DiscVerticalScaleForPitch(pitchDeg);
        ApplyDiscTilt(verticalScale);

        Vector3 fwd = ResolveRadarForward(player, camFwd3D);
        float faceAng = QuestRadarOrientation.CameraForwardAngleRad(fwd);
        ApplyBackRotation(faceAng);
        UpdateQuestArrow(faceAng);
        PlaceNorthOnRim(faceAng, verticalScale);

        QuestTargetService.CollectRadarTargets(_targets);
        UpdateTargetBlips(faceAng, verticalScale);
    }

    void SetHudVisible(bool visible)
    {
        DisplayStyle display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (_host != null)
            _host.style.display = display;
        if (_icons != null)
            _icons.style.display = display;
    }

    void ApplyDiscTilt(float verticalScale)
    {
        if (_discTilt == null)
            return;
        if (Mathf.Abs(verticalScale - _appliedVerticalScale) < 1e-4f)
            return;
        _appliedVerticalScale = verticalScale;
        _discTilt.style.scale = new Scale(new Vector3(1f, verticalScale, 1f));
    }

    void ApplyBackRotation(float faceAngRad)
    {
        if (_back == null)
            return;
        ApplyZRotation(_back, QuestRadarOrientation.DialRotationDegrees(faceAngRad));
    }

    void UpdateQuestArrow(float faceAngRad)
    {
        if (_arrow == null)
            return;

        if (!QuestTargetService.TryArrowTarget(out QuestTarget arrowTarget))
        {
            _arrow.style.display = DisplayStyle.None;
            return;
        }

        Vector3 playerL2 = QuestTargetService.PlayerL2();
        if (!QuestRadarOrientation.TryComputeArrowRotationDegrees(
                playerL2.x, playerL2.y, arrowTarget.X, arrowTarget.Y, faceAngRad, out float arrowDeg))
        {
            _arrow.style.display = DisplayStyle.None;
            return;
        }

        _arrow.style.display = DisplayStyle.Flex;
        ApplyZRotation(_arrow, arrowDeg);
    }

    void PlaceNorthOnRim(float faceAngRad, float verticalScale)
    {
        if (_north == null)
            return;
        float bearing = QuestRadarOrientation.NorthRimBearingRad(faceAngRad);
        QuestRadarOrientation.NorthMarkRect(_sizePx, bearing, verticalScale, out float left, out float top, out _);
        _north.style.left = left;
        _north.style.top = top;
        ApplyZRotation(_north, 0f);
    }

    void UpdateTargetBlips(float faceAngRad, float verticalScale)
    {
        int count = _targets.Count;
        if (count > 0)
        {
            Vector3 playerL2 = QuestTargetService.PlayerL2();
            for (int i = 0; i < count; i++)
            {
                VisualElement blip = EnsureTargetBlip(i);
                QuestTarget target = _targets[i];
                float planarUu = QuestTargetService.PlanarUu(playerL2.x, playerL2.y, target.X, target.Y);
                float toAng = QuestRadarOrientation.TargetBearingRad(playerL2.x, playerL2.y, target.X, target.Y);
                float rel = toAng - faceAngRad;

                // Quest blip sits at its distance inside the disc; targets beyond radar range clamp to
                // the circular ring edge. The compass has no zoom control, so the blip quad stays TargetPx.
                float radiusFraction = QuestRadarOrientation.QuestBlipRadiusFraction(planarUu, QuestTargetService.RadarRadiusUu);
                QuestRadarOrientation.RimBlipRect(_sizePx, rel, radiusFraction, QuestRadarLayout.TargetPx,
                    verticalScale, out float left, out float top);
                blip.style.display = DisplayStyle.Flex;
                blip.style.left = left;
                blip.style.top = top;
                blip.style.width = QuestRadarLayout.TargetPx;
                blip.style.height = QuestRadarLayout.TargetPx;
            }
        }

        for (int i = count; i < _targetBlips.Count; i++)
            _targetBlips[i].style.display = DisplayStyle.None;
    }

    VisualElement EnsureTargetBlip(int index)
    {
        while (_targetBlips.Count <= index)
        {
            VisualElement blip = Image(_targetTexture, QuestRadarLayout.TargetPx, 0f, 0f);
            blip.name = "RadarTargetBlip" + _targetBlips.Count;
            blip.style.display = DisplayStyle.None;
            _compass.Add(blip);
            _targetBlips.Add(blip);
        }

        return _targetBlips[index];
    }

    bool EnsureUi()
    {
        if (_ready)
            return true;
        if (_assetsFailed)
            return false;

        L2GameUI ui = L2GameUI.Instance;
        if (ui == null)
            return false;
        UIDocument document = ui.GetComponent<UIDocument>();
        VisualElement root = document != null ? document.rootVisualElement : null;
        if (root == null)
            return false;

        int partSlotCount = System.Enum.GetNames(typeof(QuestRadarLayout.Part)).Length;
        var textures = new Texture2D[partSlotCount];
        for (int i = 0; i < QuestRadarLayout.DrawOrder.Length; i++)
        {
            QuestRadarLayout.Part part = QuestRadarLayout.DrawOrder[i];
            string path = QuestRadarLayout.ResourcePath(part);
            if (string.IsNullOrEmpty(path))
            {
                Debug.LogError("[QuestRadar] part='" + part + "' has no resource path in QuestRadarLayout.");
                _assetsFailed = true;
                return false;
            }

            textures[(int)part] = Load(path);
            if (textures[(int)part] == null)
            {
                _assetsFailed = true;
                return false;
            }
        }

        _targetTexture = textures[(int)QuestRadarLayout.Part.Target];

        _host = new VisualElement { name = "RadarContainerWnd" };
        _host.pickingMode = PickingMode.Ignore;
        root.Add(_host);
        if (!InterludeWindowLayout.Apply(_host, "RadarContainerWnd"))
        {
            Debug.LogError("[QuestRadar] failed to apply InterludeWindowLayout for 'RadarContainerWnd'.");
            _host.RemoveFromHierarchy();
            _host = null;
            _assetsFailed = true;
            return false;
        }
        _host.style.overflow = Overflow.Visible;
        // #2933: the native 16x16 N reaches past the screen right edge when north points right
        // (DiscScale 0.84 was tuned for the 12 px N). Move the whole radar left/down by exactly that
        // overflow instead of sliding the N along the rim or pushing it onto the needle; the disc keeps
        // its size and the N keeps its exact north direction. See QuestRadarLayout.ScreenEdgeShiftLeftPx.
        _host.style.right = QuestRadarLayout.ScreenEdgeShiftLeftPx;
        _host.style.top = QuestRadarLayout.ScreenEdgeShiftDownPx;

        _compass = _host.Q<VisualElement>("Radar");
        if (_compass == null)
        {
            Debug.LogError("[QuestRadar] Radar is missing from RadarContainerWnd.");
            _host.RemoveFromHierarchy();
            _host = null;
            _assetsFailed = true;
            return false;
        }
        _compass.style.overflow = Overflow.Visible;

        Length compassWidth = _compass.style.width.value;
        _sizePx = QuestRadarLayout.ResolveContainerSizePx(_compass.resolvedStyle.width, compassWidth.value, compassWidth.unit == LengthUnit.Pixel);
        if (_sizePx <= 1f)
        {
            Debug.LogError("[QuestRadar] Radar has no positive size in the extracted layout.");
            _host.RemoveFromHierarchy();
            _host = null;
            _assetsFailed = true;
            return false;
        }

        _discTilt = new VisualElement { name = "RadarDiscTilt" };
        _discTilt.pickingMode = PickingMode.Ignore;
        _discTilt.style.position = Position.Absolute;
        _discTilt.style.left = 0;
        _discTilt.style.top = 0;
        _discTilt.style.width = _sizePx;
        _discTilt.style.height = _sizePx;
        _discTilt.style.transformOrigin = new StyleTransformOrigin(
            new TransformOrigin(Length.Percent(50), Length.Percent(50)));
        ApplyDiscTilt(QuestRadarOrientation.DiscVerticalScale);
        _compass.Add(_discTilt);

        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Back, _sizePx, out float backLeft, out float backTop,
            out float backSize);
        _back = Image(textures[(int)QuestRadarLayout.Part.Back], backSize, backLeft, backTop);
        _back.name = "RadarBack";
        _discTilt.Add(_back);

        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Arrow, _sizePx, out float arrowLeft, out float arrowTop,
            out float arrowSize);
        _arrow = Image(textures[(int)QuestRadarLayout.Part.Arrow], arrowSize, arrowLeft, arrowTop);
        _arrow.name = "RadarQuestArrow";
        _arrow.style.display = DisplayStyle.None;
        _discTilt.Add(_arrow);

        QuestRadarOrientation.NorthMarkRect(_sizePx, out float northLeft, out float northTop, out float northSize);
        _north = Image(textures[(int)QuestRadarLayout.Part.North], northSize, northLeft, northTop);
        _north.name = "RadarNorth";
        _north.style.unityBackgroundImageTintColor = new StyleColor(QuestRadarLayout.NorthTintColor);
        _compass.Add(_north);

        QuestRadarLayout.SelfRect(_sizePx, out float selfLeft, out float selfTop, out float selfSize);
        _self = Image(textures[(int)QuestRadarLayout.Part.Self], selfSize, selfLeft, selfTop);
        _self.name = "RadarSelf";
        _compass.Add(_self);

        VisualElement initialTarget = EnsureTargetBlip(0);

        if (_back == null || _arrow == null || _north == null || _self == null || initialTarget == null)
        {
            Debug.LogError("[QuestRadar] the part table produced a radar without one of its drawn parts.");
            _assetsFailed = true;
            return false;
        }

        SetRotationOriginCenter(_back);
        SetRotationOriginCenter(_arrow);

        _icons = new VisualElement { name = "RadarWnd" };
        _icons.pickingMode = PickingMode.Ignore;
        root.Add(_icons);
        if (InterludeWindowLayout.Apply(_icons, "RadarWnd"))
            ShowOnlyIcon(_icons, "icon1");
        else
            Debug.LogError("[QuestRadar] failed to apply InterludeWindowLayout for 'RadarWnd'.");

        SetHudVisible(false);
        _ready = true;
        return true;
    }

    static void SetRotationOriginCenter(VisualElement element)
    {
        element.style.transformOrigin = new StyleTransformOrigin(
            new TransformOrigin(Length.Percent(50), Length.Percent(50)));
    }

    static void ApplyZRotation(VisualElement element, float degrees)
    {
        if (element == null)
            return;
        element.style.rotate = new Rotate(new Angle(degrees, AngleUnit.Degree));
    }

    static void ShowOnlyIcon(VisualElement icons, string visibleName)
    {
        icons.Query<VisualElement>(className: "il-xdat").ForEach(element =>
        {
            if (element == icons || element.name == "RadarWnd")
                return;
            element.style.display = element.name == visibleName ? DisplayStyle.Flex : DisplayStyle.None;
        });
    }

    static VisualElement Image(Texture2D tex, float size, float left, float top)
    {
        var el = new VisualElement();
        el.pickingMode = PickingMode.Ignore;
        el.style.position = Position.Absolute;
        el.style.left = left;
        el.style.top = top;
        el.style.width = size;
        el.style.height = size;
        el.style.backgroundImage = new StyleBackground(tex);
        return el;
    }

    static Texture2D Load(string path)
    {
        var tex = Resources.Load<Texture2D>(path);
        if (tex == null)
            Debug.LogError("[QuestRadar] missing texture path='" + path + "'.");
        return tex;
    }

    static Vector3 ResolveRadarCameraForward(PlayerEntity player)
    {
        CameraController camera = CameraPacketServices.Controller;
        if (camera != null)
            return camera.transform.forward;
        return player.transform.forward;
    }

    static Vector3 ResolveRadarForward(PlayerEntity player, Vector3 camFwd3D)
    {
        Vector3 fwd = camFwd3D;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f)
            fwd = player.transform.forward;
        fwd.y = 0f;
        return fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.right;
    }
}
