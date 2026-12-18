using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Compass in <c>RadarContainerWnd</c> (102×102). <c>radar_arrow</c> is the heading arrow: it is always drawn
/// and always points straight up (the top of the screen is the camera heading), it never turns to a quest.
/// Y-squash lives on <c>RadarDiscTilt</c> only; <c>radar_back</c>
/// and <c>radar_arrow</c> rotate inside it without inheriting each other's angle. <c>radar_n</c> and
/// <c>radar_target</c> sit on the compass with elliptical rim math (readable N, no double rotation).
/// </summary>
public sealed class QuestRadarHud : MonoBehaviour
{
    readonly System.Collections.Generic.List<QuestTarget> _targets = new();

    VisualElement _host;
    VisualElement _compass;
    VisualElement _discTilt;
    VisualElement _back;
    VisualElement _arrow;
    VisualElement _north;
    VisualElement _target;
    VisualElement _self;
    float _sizePx;
    bool _assetsFailed;
    bool _ready;

    void OnDestroy()
    {
        if (_host != null && _host.parent != null)
            _host.RemoveFromHierarchy();
    }

    void LateUpdate()
    {
        if (!EnsureUi())
            return;

        PlayerEntity player = DomainPacketServices.LocalPlayer;
        if (player == null)
        {
            _host.style.display = DisplayStyle.None;
            return;
        }

        _host.style.display = DisplayStyle.Flex;

        Vector3 fwd = ResolveRadarForward(player);
        float faceAng = QuestRadarOrientation.CameraForwardAngleRad(fwd);
        ApplyBackRotation(faceAng);
        PlaceNorthOnRim(faceAng);

        // Heading arrow: fixed, pointing up, drawn with or without a tracked quest.
        _arrow.style.display = DisplayStyle.Flex;
        ApplyZRotation(_arrow, QuestRadarOrientation.HeadingArrowRotationDegrees);

        QuestTargetService.CollectRadarTargets(_targets);
        if (_targets.Count == 0)
        {
            _target.style.display = DisplayStyle.None;
            return;
        }

        QuestTarget target = _targets[0];
        Vector3 playerL2 = QuestTargetService.PlayerL2();
        float planarUu = QuestTargetService.PlanarUu(playerL2.x, playerL2.y, target.X, target.Y);
        float toAng = QuestRadarOrientation.TargetBearingRad(playerL2.x, playerL2.y, target.X, target.Y);
        float rel = toAng - faceAng;

        // Quest blip sits at its distance inside the disc; a target beyond radar range stays on the rim
        // in its direction instead of disappearing.
        float radiusFraction = QuestRadarOrientation.QuestBlipRadiusFraction(planarUu, QuestTargetService.RadarRadiusUu);
        QuestRadarOrientation.RimBlipRect(_sizePx, rel, radiusFraction, QuestRadarLayout.TargetPx,
            out float left, out float top);
        _target.style.display = DisplayStyle.Flex;
        _target.style.left = left;
        _target.style.top = top;
    }

    void ApplyBackRotation(float faceAngRad)
    {
        if (_back == null)
            return;
        ApplyZRotation(_back, QuestRadarOrientation.DialRotationDegrees(faceAngRad));
    }

    void PlaceNorthOnRim(float faceAngRad)
    {
        if (_north == null)
            return;
        float bearing = QuestRadarOrientation.NorthRimBearingRad(faceAngRad);
        QuestRadarOrientation.RimBlipRect(_sizePx, bearing, 1f, QuestRadarLayout.NorthPx, out float left,
            out float top);
        _north.style.left = left;
        _north.style.top = top;
        ApplyZRotation(_north, 0f);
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

        var textures = new Texture2D[QuestRadarLayout.DrawOrder.Length];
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

        _host = new VisualElement { name = "RadarContainerWnd" };
        _host.pickingMode = PickingMode.Ignore;
        root.Add(_host);
        if (!InterludeWindowLayout.Apply(_host, "RadarContainerWnd"))
        {
            _assetsFailed = true;
            return false;
        }

        _compass = _host.Q<VisualElement>("Radar");
        if (_compass == null)
        {
            Debug.LogError("[QuestRadar] Radar is missing from RadarContainerWnd.");
            _assetsFailed = true;
            return false;
        }

        _sizePx = _compass.resolvedStyle.width;
        if (float.IsNaN(_sizePx) || _sizePx <= 1f)
            _sizePx = _compass.style.width.value.value;
        if (_sizePx <= 1f)
            _sizePx = QuestRadarLayout.ContainerPx;
        if (_sizePx <= 1f)
        {
            Debug.LogError("[QuestRadar] Radar has no positive size in the extracted layout.");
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
        _discTilt.style.scale = new Scale(new Vector3(1f, QuestRadarOrientation.DiscVerticalScale, 1f));
        _compass.Add(_discTilt);

        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Back, _sizePx, out float backLeft, out float backTop,
            out float backSize);
        _back = Image(textures[(int)QuestRadarLayout.Part.Back], backSize, backLeft, backTop);
        _discTilt.Add(_back);

        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Arrow, _sizePx, out float arrowLeft, out float arrowTop,
            out float arrowSize);
        _arrow = Image(textures[(int)QuestRadarLayout.Part.Arrow], arrowSize, arrowLeft, arrowTop);
        _discTilt.Add(_arrow);

        QuestRadarOrientation.NorthMarkRect(_sizePx, out float northLeft, out float northTop, out float northSize);
        _north = Image(textures[(int)QuestRadarLayout.Part.North], northSize, northLeft, northTop);
        _compass.Add(_north);

        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Self, _sizePx, out float selfLeft, out float selfTop,
            out float selfSize);
        _self = Image(textures[(int)QuestRadarLayout.Part.Self], selfSize, selfLeft, selfTop);
        _compass.Add(_self);

        _target = Image(textures[(int)QuestRadarLayout.Part.Target], QuestRadarLayout.TargetPx, 0f, 0f);
        _compass.Add(_target);

        if (_back == null || _arrow == null || _north == null || _self == null || _target == null)
        {
            Debug.LogError("[QuestRadar] the part table produced a radar without one of its drawn parts.");
            _assetsFailed = true;
            return false;
        }

        SetRotationOriginCenter(_back);
        SetRotationOriginCenter(_arrow);

        _arrow.style.display = DisplayStyle.None;
        _target.style.display = DisplayStyle.None;
        _north.style.unityBackgroundImageTintColor = StyleKeyword.Null;

        VisualElement icons = new VisualElement { name = "RadarWnd" };
        icons.pickingMode = PickingMode.Ignore;
        root.Add(icons);
        if (InterludeWindowLayout.Apply(icons, "RadarWnd"))
            ShowOnlyIcon(icons, "icon1");

        _host.style.display = DisplayStyle.None;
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
        element.transform.rotation = Quaternion.Euler(0f, 0f, degrees);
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

    static Vector3 ResolveRadarForward(PlayerEntity player)
    {
        CameraController camera = CameraPacketServices.Controller;
        Vector3 fwd = camera != null ? camera.transform.forward : player.transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f)
            fwd = player.transform.forward;
        fwd.y = 0f;
        return fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.right;
    }
}