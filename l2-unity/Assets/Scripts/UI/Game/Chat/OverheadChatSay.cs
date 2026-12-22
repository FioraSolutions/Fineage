using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Interlude draws a black say box above the speaker. L2UI has no balloon texture for it;
/// the client fills a black rect and prints the line in the say color. Whisper and
/// announcements stay in the chat log only.
/// </summary>
public static class OverheadChatSay
{
    const float LifetimeSec = 5f;
    const int FontSize = 13;
    const int MaxChars = 80;

    static Canvas _canvas;
    static Font _font;
    static Sprite _pixel;
    static readonly Dictionary<int, OverheadChatSayRunner> _live = new Dictionary<int, OverheadChatSayRunner>();

    public static void Show(int objectId, string text, int chatType)
    {
        if (objectId <= 0 || string.IsNullOrEmpty(text))
            return;
        if (!ShowsOverHead(chatType))
            return;

        World world = WorldApplyPacketServices.GameWorld ?? GamePacketServices.GameWorld;
        Entity entity = world != null ? world.GetEntityNoLockSync(objectId) : null;
        if (entity == null)
        {
            PlayerEntity local = DomainPacketServices.LocalPlayer;
            if (local != null && local.Identity != null && local.Identity.Id == objectId)
                entity = local;
        }
        if (entity == null || entity.transform == null)
        {
            // #2608: speaker not spawned on this client -> no box (never on the player).
            Debug.LogWarning("OverheadChatSay: speaker objectId=" + objectId + " is not spawned; overhead say skipped (chat log only).");
            return;
        }

        string shown = text.Length > MaxChars ? text.Substring(0, MaxChars) + "…" : text;
        Color color;
        if (!ColorUtility.TryParseHtmlString(NetChat.ColorFor(chatType), out color))
            color = Color.white;

        EnsureCanvas();
        if (_live.TryGetValue(objectId, out OverheadChatSayRunner previous) && previous != null)
            Object.Destroy(previous.gameObject);

        GameObject go = new GameObject("OverheadSay");
        go.transform.SetParent(_canvas.transform, false);

        Image plate = go.AddComponent<Image>();
        plate.sprite = Pixel();
        plate.type = Image.Type.Simple;
        plate.color = new Color(0f, 0f, 0f, 0.86f);
        plate.raycastTarget = false;

        GameObject textGo = new GameObject("Text");
        textGo.transform.SetParent(go.transform, false);
        Text label = textGo.AddComponent<Text>();
        label.font = _font;
        label.fontSize = FontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.supportRichText = false;
        label.text = shown;
        label.color = color;

        RectTransform textRect = textGo.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(6f, 3f);
        textRect.offsetMax = new Vector2(-6f, -3f);

        float textWidth = Mathf.Max(1f, label.preferredWidth);
        float width = Mathf.Clamp(textWidth + 14f, 36f, 280f);
        int lines = Mathf.Clamp(Mathf.CeilToInt(textWidth / (width - 14f)), 1, 3);
        float height = lines * (FontSize + 2f) + 8f;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(width, height);

        GameObject tail = new GameObject("Tail");
        tail.transform.SetParent(go.transform, false);
        Image tailImage = tail.AddComponent<Image>();
        tailImage.sprite = Pixel();
        tailImage.color = plate.color;
        tailImage.raycastTarget = false;
        RectTransform tailRect = tail.GetComponent<RectTransform>();
        tailRect.anchorMin = new Vector2(0.5f, 0f);
        tailRect.anchorMax = new Vector2(0.5f, 0f);
        tailRect.pivot = new Vector2(0.5f, 1f);
        tailRect.sizeDelta = new Vector2(8f, 5f);
        tailRect.anchoredPosition = Vector2.zero;

        // #2608: the box is born at the canvas centre (anchoredPosition 0,0), which is
        // exactly where the local player stands on screen. Keep it invisible until the
        // runner has projected the speaker's own head anchor.
        CanvasGroup group = go.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        OverheadChatSayRunner runner = go.AddComponent<OverheadChatSayRunner>();
        _live[objectId] = runner;
        runner.Begin(entity, objectId, LifetimeSec);
    }

    static bool ShowsOverHead(int chatType)
    {
        return chatType == NetChat.All
            || chatType == NetChat.Shout
            || chatType == NetChat.Party
            || chatType == NetChat.Clan
            || chatType == NetChat.Alliance;
    }

    static void EnsureCanvas()
    {
        if (_canvas != null)
            return;

        GameObject root = GameObject.Find("OverheadChatCanvas");
        if (root == null)
        {
            root = new GameObject("OverheadChatCanvas");
            Object.DontDestroyOnLoad(root);
        }

        _canvas = root.GetComponent<Canvas>();
        if (_canvas == null)
            _canvas = root.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 40;

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        if (scaler == null)
            scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        if (_font == null)
            _font = Resources.Load<Font>("Data/UI/Assets/Font/tahoma");
        if (_font == null)
            _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (_font == null)
            _font = Font.CreateDynamicFontFromOSFont("Arial", FontSize);
    }

    static Sprite Pixel()
    {
        if (_pixel != null)
            return _pixel;
        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        _pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return _pixel;
    }

    /// <summary>Number of live overhead say boxes (tests / diagnostics).</summary>
    public static int LiveCount => _live.Count;

    /// <summary>
    /// #2608: projects the speaker's own world head anchor. Returns false (box must be hidden)
    /// when the speaker is gone/inactive (despawned, culled), the camera is missing, or the
    /// anchor is behind the camera or outside the viewport. Never falls back to the player
    /// or to the screen centre.
    /// </summary>
    public static bool TryResolveSpeakerScreenBottom(
        Camera cam,
        bool speakerAlive,
        Vector3 anchorWorld,
        float lineHeightPx,
        out Vector2 screenBottomLeft)
    {
        screenBottomLeft = default;
        if (!speakerAlive || cam == null)
            return false;

        Vector3 screen = cam.WorldToScreenPoint(anchorWorld);
        if (!IsOnScreen(screen, cam.pixelWidth, cam.pixelHeight))
            return false;

        screenBottomLeft = L2NameplateScreenLayout.ResolveSayBottomLeft(
            cam.pixelHeight, screen.x, screen.y, lineHeightPx);
        return true;
    }

    public static bool IsOnScreen(Vector3 screen, float pixelWidth, float pixelHeight)
    {
        if (float.IsNaN(screen.x) || float.IsNaN(screen.y) || float.IsNaN(screen.z)
            || float.IsInfinity(screen.x) || float.IsInfinity(screen.y))
            return false;
        if (screen.z <= 0f)
            return false;
        return screen.x >= 0f && screen.x <= pixelWidth && screen.y >= 0f && screen.y <= pixelHeight;
    }

    public static bool IsSpeakerAlive(Entity entity)
    {
        return entity != null && entity.transform != null && entity.gameObject.activeInHierarchy;
    }

    internal static void Release(int objectId, OverheadChatSayRunner runner)
    {
        if (_live.TryGetValue(objectId, out OverheadChatSayRunner current) && current == runner)
            _live.Remove(objectId);
    }

    internal static bool TryApplyScreenBottomLeft(RectTransform rect, Canvas canvas, Vector2 screenBottomLeft)
    {
        if (rect == null || canvas == null)
            return false;

        RectTransform canvasRect = canvas.transform as RectTransform;
        if (canvasRect == null)
            return false;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect, screenBottomLeft, null, out Vector2 local))
        {
            return false;
        }

        rect.anchoredPosition = local;
        return true;
    }
}

/// <summary>Follows the speaker in screen space until the box expires.</summary>
public sealed class OverheadChatSayRunner : MonoBehaviour
{
    Entity _entity;
    int _objectId;
    float _endAt;
    CanvasGroup _group;

    public void Begin(Entity entity, int objectId, float lifetimeSec)
    {
        _entity = entity;
        _objectId = objectId;
        _endAt = Time.time + lifetimeSec;
        _group = GetComponent<CanvasGroup>();
        if (_group == null)
            _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        Camera cam = Camera.main;
        while (Time.time < _endAt && _entity != null)
        {
            if (cam == null)
                cam = Camera.main;

            Vector2 screenBottom = default;
            bool onScreen = false;
            bool alive = OverheadChatSay.IsSpeakerAlive(_entity);
            if (cam != null && alive)
            {
                Vector3 world = L2OverheadAnchor.GetWorldPos(_entity, _entity.transform);
                onScreen = OverheadChatSay.TryResolveSpeakerScreenBottom(
                    cam, true, world, L2NameplateScreenLayout.FallbackLineHeightPx, out screenBottom);
                NameplatesManager plates = NameplatePacketServices.Nameplates;
                if (onScreen
                    && plates != null
                    && plates.TryResolveOverheadSayScreenPos(cam, _entity, _entity.transform, out Vector2 snapped))
                {
                    // Same pixel-snapped layout as the nameplate line of this speaker.
                    screenBottom = snapped;
                }
            }

            if (onScreen)
            {
                RectTransform rect = transform as RectTransform;
                Canvas canvas = rect != null ? rect.GetComponentInParent<Canvas>() : null;
                if (rect == null
                    || canvas == null
                    || !OverheadChatSay.TryApplyScreenBottomLeft(rect, canvas, screenBottom))
                {
                    transform.position = new Vector3(screenBottom.x, screenBottom.y, 0f);
                }
            }

            // #2608: hidden whenever the speaker is not projectable, never parked at the
            // canvas centre (= on top of the local player).
            float left = _endAt - Time.time;
            float fade = left < 0.6f ? Mathf.Clamp01(left / 0.6f) : 1f;
            if (_group != null)
                _group.alpha = onScreen ? fade : 0f;
            yield return null;
        }

        OverheadChatSay.Release(_objectId, this);
        Destroy(gameObject);
    }
}
