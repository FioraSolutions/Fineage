using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Compass drawn inside the extracted RadarContainerWnd (102x102, top-right), in the original
/// back-to-front order declared by <see cref="QuestRadarLayout"/>: the <c>radar_back</c> metal disc
/// at the bottom (perspective squash + dial rotation), the rotating <c>radar_arrow</c> heading,
/// the <c>radar_n</c> north mark on the rim (red texture, rotates with the dial), the
/// <c>radar_myself</c> centre blip, then the <c>radar_target</c> quest blip.
/// </summary>
public sealed class QuestRadarHud : MonoBehaviour
{
    readonly System.Collections.Generic.List<QuestTarget> _targets = new();

    VisualElement _host;
    VisualElement _compass;
    VisualElement _dial;
    VisualElement _back;
    VisualElement _arrow;
    VisualElement _north;
    VisualElement _target;
    VisualElement _self;
    float _sizePx;
    bool _assetsFailed;
    bool _ready;

    float RimRadiusPx => QuestRadarLayout.RimRadiusPx;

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
        ApplyDialRotation(faceAng);

        QuestTargetService.CollectRadarTargets(_targets);
        if (_targets.Count == 0)
        {
            _arrow.style.display = DisplayStyle.None;
            _target.style.display = DisplayStyle.None;
            return;
        }

        // Step 4 (#2080) draws every target; until then the first one (journal before server RadarControl).
        QuestTarget target = _targets[0];
        Vector3 playerL2 = QuestTargetService.PlayerL2();
        float planarUu = QuestTargetService.PlanarUu(playerL2.x, playerL2.y, target.X, target.Y);
        float toAng = QuestRadarOrientation.TargetBearingRad(playerL2.x, playerL2.y, target.X, target.Y);
        float rel = toAng - faceAng;

        _arrow.style.display = DisplayStyle.Flex;
        _arrow.transform.rotation =
            Quaternion.Euler(0f, 0f, QuestRadarOrientation.TargetArrowRotationDegrees(toAng, faceAng));

        if (planarUu < QuestTargetService.RadarRadiusUu)
        {
            float radiusFraction = planarUu / QuestTargetService.RadarRadiusUu;
            QuestRadarOrientation.RimBlipRect(_sizePx, rel, radiusFraction, QuestRadarLayout.TargetPx,
                out float left, out float top);
            _target.style.display = DisplayStyle.Flex;
            _target.style.left = left;
            _target.style.top = top;
        }
        else
        {
            _target.style.display = DisplayStyle.None;
        }
    }

    void ApplyDialRotation(float faceAngRad)
    {
        if (_dial == null)
            return;
        float deg = QuestRadarOrientation.DialRotationDegrees(faceAngRad);
        _dial.transform.rotation = Quaternion.Euler(0f, 0f, deg);
        _dial.style.rotate = new Rotate(new Angle(deg, AngleUnit.Degree));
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

        _dial = new VisualElement { name = "RadarDial" };
        _dial.pickingMode = PickingMode.Ignore;
        _dial.style.position = Position.Absolute;
        _dial.style.left = 0;
        _dial.style.top = 0;
        _dial.style.width = _sizePx;
        _dial.style.height = _sizePx;
        _dial.style.transformOrigin = new StyleTransformOrigin(
            new TransformOrigin(Length.Percent(50), Length.Percent(50)));
        _compass.Add(_dial);

        for (int i = 0; i < QuestRadarLayout.DrawOrder.Length; i++)
        {
            QuestRadarLayout.Part part = QuestRadarLayout.DrawOrder[i];
            if (part == QuestRadarLayout.Part.Self)
                continue;

            ResolvePartRect(part, out float left, out float top, out float size);
            VisualElement parent = _dial;
            VisualElement element = Image(textures[(int)part], size, left, top);
            parent.Add(element);
            switch (part)
            {
                case QuestRadarLayout.Part.Back: _back = element; break;
                case QuestRadarLayout.Part.Arrow: _arrow = element; break;
                case QuestRadarLayout.Part.North: _north = element; break;
                case QuestRadarLayout.Part.Target: _target = element; break;
                default:
                    Debug.LogError("[QuestRadar] unhandled radar part='" + part + "'.");
                    break;
            }
        }

        QuestRadarLayout.PartRect(QuestRadarLayout.Part.Self, _sizePx, out float selfLeft, out float selfTop,
            out float selfSize);
        _self = Image(textures[(int)QuestRadarLayout.Part.Self], selfSize, selfLeft, selfTop);
        _compass.Add(_self);

        if (_back == null || _arrow == null || _north == null || _self == null || _target == null)
        {
            Debug.LogError("[QuestRadar] the part table produced a radar without one of its drawn parts.");
            _assetsFailed = true;
            return false;
        }

        ApplyDiscPerspective(_back);
        ApplyDiscPerspective(_arrow);

        _arrow.style.display = DisplayStyle.None;
        _arrow.style.transformOrigin = new StyleTransformOrigin(
            new TransformOrigin(Length.Percent(50), Length.Percent(50)));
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

    void ResolvePartRect(QuestRadarLayout.Part part, out float left, out float top, out float sizePx)
    {
        if (part == QuestRadarLayout.Part.North)
        {
            QuestRadarOrientation.NorthMarkRect(_sizePx, out left, out top, out sizePx);
            return;
        }

        QuestRadarLayout.PartRect(part, _sizePx, out left, out top, out sizePx);
    }

    static void ApplyDiscPerspective(VisualElement discPart)
    {
        discPart.style.transformOrigin = new StyleTransformOrigin(
            new TransformOrigin(Length.Percent(50), Length.Percent(50)));
        discPart.style.scale = new Scale(new Vector3(1f, QuestRadarOrientation.DiscVerticalScale, 1f));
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