using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Compass drawn inside the extracted RadarContainerWnd (102x102, top-right), in the original
/// back-to-front order declared by <see cref="QuestRadarLayout"/>: the <c>radar_back</c> metal disc
/// at the bottom, the rotating <c>radar_arrow</c> heading, the fixed <c>radar_n</c> north mark, the
/// <c>radar_myself</c> centre blip, then the <c>radar_target</c> quest blip.
/// The radar draws no map image under the parts; the disc is <c>radar_back</c>, and it must stay the
/// bottom layer, otherwise the marks float on whatever the world renders behind them.
/// </summary>
public sealed class QuestRadarHud : MonoBehaviour
{
    readonly System.Collections.Generic.List<QuestTarget> _targets = new();

    VisualElement _host;
    VisualElement _compass;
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
        float faceAng = Mathf.Atan2(fwd.z, fwd.x);
        AnchorNorthFixed();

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
        float toAng = Mathf.Atan2(target.X - playerL2.x, target.Y - playerL2.y);
        float rel = toAng - faceAng;

        _arrow.style.display = DisplayStyle.Flex;
        _arrow.transform.rotation = Quaternion.Euler(0f, 0f, -rel * Mathf.Rad2Deg);

        if (planarUu < QuestTargetService.RadarRadiusUu)
        {
            float r = (planarUu / QuestTargetService.RadarRadiusUu) * RimRadiusPx;
            float cx = (_sizePx * 0.5f) + Mathf.Sin(rel) * r;
            float cy = (_sizePx * 0.5f) - Mathf.Cos(rel) * r;
            float half = QuestRadarLayout.TargetPx * 0.5f;
            _target.style.display = DisplayStyle.Flex;
            _target.style.left = cx - half;
            _target.style.top = cy - half;
        }
        else
        {
            _target.style.display = DisplayStyle.None;
        }
    }

    void AnchorNorthFixed()
    {
        if (_north == null)
            return;
        // The north mark sits on the rim, centred horizontally: the centred quad offset minus the rim radius.
        QuestRadarLayout.PartRect(QuestRadarLayout.Part.North, _sizePx, out float left, out _, out _);
        _north.style.left = left;
        _north.style.top = Mathf.Max(0f, left - RimRadiusPx);
        _north.style.unityBackgroundImageTintColor = Color.white;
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

        // Load and add every part from the one table, in table order: the backdrop is loaded and added
        // first (bottom layer) and the target blip last. A part without a path or texture fails loudly.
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
        {
            Debug.LogError("[QuestRadar] Radar has no positive size in the extracted layout.");
            _assetsFailed = true;
            return false;
        }

        // Parts are added in QuestRadarLayout.DrawOrder, so the backdrop is the bottom layer and the
        // target blip the top one; adding out of table order is what let the disc go missing.
        for (int i = 0; i < QuestRadarLayout.DrawOrder.Length; i++)
        {
            QuestRadarLayout.Part part = QuestRadarLayout.DrawOrder[i];
            QuestRadarLayout.PartRect(part, _sizePx, out float left, out float top, out float size);
            VisualElement element = Image(textures[(int)part], size, left, top);
            _compass.Add(element);
            switch (part)
            {
                case QuestRadarLayout.Part.Back: _back = element; break;
                case QuestRadarLayout.Part.Arrow: _arrow = element; break;
                case QuestRadarLayout.Part.North: _north = element; break;
                case QuestRadarLayout.Part.Self: _self = element; break;
                case QuestRadarLayout.Part.Target: _target = element; break;
                default:
                    Debug.LogError("[QuestRadar] unhandled radar part='" + part + "'.");
                    break;
            }
        }

        if (_back == null || _arrow == null || _north == null || _self == null || _target == null)
        {
            Debug.LogError("[QuestRadar] the part table produced a radar without one of its drawn parts.");
            _assetsFailed = true;
            return false;
        }

        _arrow.style.display = DisplayStyle.None;
        _arrow.style.transformOrigin = new StyleTransformOrigin(
            new TransformOrigin(Length.Percent(50), Length.Percent(50)));
        _target.style.display = DisplayStyle.None;
        AnchorNorthFixed();

        VisualElement icons = new VisualElement { name = "RadarWnd" };
        icons.pickingMode = PickingMode.Ignore;
        root.Add(icons);
        if (InterludeWindowLayout.Apply(icons, "RadarWnd"))
            ShowOnlyIcon(icons, "icon1");

        _host.style.display = DisplayStyle.None;
        _ready = true;
        return true;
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
