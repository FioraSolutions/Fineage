using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude HUD notification buttons: <c>TutorialBtnWnd</c> ("?", effectType 0) and <c>QuestBtnWnd</c>
/// (scroll with quill, effectType 1), both 32x32 above <c>ChatWnd</c> at x 5 / 42, y -5
/// (<c>interface.xdat</c> root anchor parentPoint=BOTTOM_LEFT, thisPoint=TOP_LEFT, relativeTo=ChatWnd).
/// One service owns both windows: each is laid out from the extracted xdat, and the flashing is a direct
/// port of <c>NCEffectButton</c> (nwindow.dll 0x100051b0 BeginEffect, 0x10004fa0 OnTimer, 0x10005a80 OnPaint):
/// <list type="bullet">
/// <item>timer 0xf0e0f0, interval +0x338 = 1 ms: toggles the highlight flag (+0x340). The highlight is not
/// a hover face — it is a strobe, so it is applied on the frame after the tick flips it.</item>
/// <item>timer 0xf0e0f1, 10 ms: alpha +0x35c swings 0→255 in +15 steps, then back −15. When it crosses 0 the
/// glow flag +0x365 clears and both the alpha and the scale timers are unregistered: one pulse per BeginEffect.</item>
/// <item>timer 0xf0e0f2, 50 ms: scale +0x360 starts at 50 and grows +5 per tick.</item>
/// </list>
/// OnPaint: normal face; then, while the glow is active, effectTex1 (glowbtn1) 128x128 at (-48,-48) with the pulsing
/// alpha and effectTex2 (glowbtn2) sized <c>scale × 1.28</c> centred on the 32x32 face; while the glow is over the
/// highlight face is drawn at 32x32 with alpha 255. Clicking hides the window and stops every timer.
/// Docking follows <c>SystemMsgWnd.uc</c> <c>ChangeAnchorEffectButton</c>: while SystemMsgWnd is shown the buttons are
/// anchored to it instead of ChatWnd.
/// </summary>
public sealed class HudNotificationButtons : MonoBehaviour
{
    public const string TutorialWindow = "TutorialBtnWnd";
    public const string QuestWindow = "QuestBtnWnd";

    // interface.xdat root anchors: TutorialBtnWnd (5,-5), QuestBtnWnd (42,-5) above ChatWnd.
    const float TutorialX = 5f;
    const float QuestX = 42f;
    const float AnchorY = -5f;

    // NCEffectButton constants (nwindow.dll).
    const float FaceSize = 32f;
    const int GlowTextureSize = 128;
    const int GlowStartScale = 50;      // +0x360 = 0x32
    const int GlowScaleStep = 5;        // timer 0xf0e0f2
    const float GlowScaleFactor = 1.28f; // (scale << 7) * 0x51eb851f >> 37
    const float AlphaStep = 15f / 255f;  // timer 0xf0e0f1 ±0x0f
    const float AlphaInterval = 0.010f;
    const float ScaleInterval = 0.050f;

    static HudNotificationButtons _instance;

    sealed class Effect
    {
        public string WindowName;
        public VisualElement Host;
        public Button Face;
        public Texture2D Normal;
        public Texture2D Pushed;
        public Texture2D Highlight;
        public Texture2D Glow1;
        public Texture2D Glow2;
        public VisualElement Glow1Element;
        public VisualElement Glow2Element;

        public bool Visible;
        public int EffectNumber;      // +0x348: the BeginEffect argument (QuestionID / QuestID)
        public int EffectType;        // xdat effectType: 0 tutorial, 1 quest

        public bool HighlightOn;      // +0x340
        public bool GlowActive;       // +0x365
        public bool AlphaRising;      // +0x364 (0 = rising until 255)
        public float Alpha;           // +0x35c, normalised
        public int Scale;             // +0x360
        public float AlphaClock;
        public float ScaleClock;
    }

    readonly List<Effect> _effects = new();
    Effect _tutorial;
    Effect _quest;
    VisualElement _host;
    VisualElement _chat;
    VisualElement _systemMsg;
    bool _docked;

    public static HudNotificationButtons Ensure()
    {
        if (_instance != null)
            return _instance;
        var go = new GameObject(nameof(HudNotificationButtons));
        if (SystemUIPacketServices.Ui != null)
            go.transform.SetParent(SystemUIPacketServices.Ui.transform, false);
        return go.AddComponent<HudNotificationButtons>();
    }

    void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        TutorialPacketServices.Bind(this);
    }

    void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
        TutorialPacketServices.Bind(null, this);
    }

    /// <summary>Called from <see cref="L2GameUI"/> after the HUD windows exist.</summary>
    public void Attach(VisualElement host)
    {
        if (host == null)
        {
            Debug.LogError("[HudNotificationButtons] Attach was given a null host.");
            return;
        }
        if (_tutorial != null)
            return;

        _host = host;
        _tutorial = Create(TutorialWindow, "btnTutorial", TutorialX);
        _quest = Create(QuestWindow, "btnQuest", QuestX);
    }

    Effect Create(string windowName, string controlName, float anchorX)
    {
        var host = new VisualElement { name = windowName };
        host.pickingMode = PickingMode.Ignore;
        _host.Add(host);
        if (!InterludeWindowLayout.Apply(host, windowName))
        {
            Debug.LogError($"[HudNotificationButtons] layout '{windowName}' is missing from Data/UI/Interlude/WindowLayouts.json.");
            host.RemoveFromHierarchy();
            return null;
        }

        var face = host.Q<Button>(controlName);
        if (face == null)
        {
            Debug.LogError($"[HudNotificationButtons] {windowName}.{controlName} was not created by the layout.");
            return null;
        }

        var effect = new Effect
        {
            WindowName = windowName,
            Host = host,
            Face = face,
        };
        string prefix = controlName == "btnQuest" ? "QuestBtn" : "TutorialBtn";
        effect.Normal = Tex(prefix);
        effect.Pushed = Tex(prefix + "_down");
        effect.Highlight = Tex(prefix + "_light");
        effect.Glow1 = Tex("glowbtn1");
        effect.Glow2 = Tex("glowbtn2");
        effect.EffectType = controlName == "btnQuest" ? 1 : 0;

        host.style.overflow = Overflow.Visible;
        host.style.width = FaceSize;
        host.style.height = FaceSize;
        host.style.display = DisplayStyle.None;
        host.userData = effect;

        face.pickingMode = PickingMode.Position;
        face.style.overflow = Overflow.Visible;
        face.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
        face.style.backgroundImage = new StyleBackground(effect.Normal);
        face.RegisterCallback<PointerDownEvent>(_ => face.style.backgroundImage = new StyleBackground(effect.Pushed));
        face.RegisterCallback<PointerUpEvent>(_ => face.style.backgroundImage = new StyleBackground(effect.Normal));
        face.RegisterCallback<ClickEvent>(_ => OnClick(effect));

        effect.Glow1Element = GlowQuad(host, effect.Glow1, "glow1");
        effect.Glow2Element = GlowQuad(host, effect.Glow2, "glow2");
        _effects.Add(effect);
        return effect;
    }

    static VisualElement GlowQuad(VisualElement host, Texture2D texture, string name)
    {
        var quad = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
        quad.style.position = Position.Absolute;
        quad.style.backgroundImage = new StyleBackground(texture);
        quad.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
        quad.style.display = DisplayStyle.None;
        host.Add(quad);
        return quad;
    }

    static Texture2D Tex(string name)
    {
        string path = "Data/UI/Console/" + name;
        Texture2D texture = Resources.Load<Texture2D>(path);
        if (texture == null)
            throw new InvalidOperationException($"[HudNotificationButtons] missing texture Resources/{path} (L2UI_ch3.ConsoleBtn).");
        return texture;
    }

    /// <summary>ChatWindow.BuildWindow: ChatWnd is the default anchor of both buttons.</summary>
    public void DockAboveChat(VisualElement chat)
    {
        _chat = chat;
        if (chat != null && !_docked)
        {
            _docked = true;
            chat.RegisterCallback<GeometryChangedEvent>(_ => SyncDock());
        }
        SyncDock();
    }

    /// <summary>SystemMsgWnd.uc OnShow/OnHide → ChangeAnchorEffectButton.</summary>
    public void SetSystemMsgAnchor(VisualElement systemMsg)
    {
        _systemMsg = systemMsg;
        SyncDock();
    }

    void SyncDock()
    {
        VisualElement anchor = null;
        if (_systemMsg != null && _systemMsg.resolvedStyle.display == DisplayStyle.Flex && _systemMsg.worldBound.height > 1f)
            anchor = _systemMsg;
        if (anchor == null)
            anchor = _chat;
        if (anchor == null || _host == null)
            return;

        Rect rect = anchor.worldBound;
        if (rect.width <= 1f || float.IsNaN(rect.x))
            return;
        Rect parent = _host.worldBound;

        for (int i = 0; i < _effects.Count; i++)
        {
            Effect effect = _effects[i];
            if (effect.Host == null)
                continue;
            float x = effect == _quest ? QuestX : TutorialX;
            // SetAnchor(button, anchor, "TopLeft", "BottomLeft", x, -5): the anchor's TOP_LEFT receives the
            // button's BOTTOM_LEFT + (x, -5), so the button's bottom edge is 5 px above the anchor's top edge.
            float height = effect.Host.resolvedStyle.height;
            if (float.IsNaN(height) || height <= 1f)
                height = FaceSize;
            effect.Host.style.left = rect.x - parent.x + x;
            effect.Host.style.top = rect.y - parent.y + AnchorY - height;
        }
    }

    void LateUpdate()
    {
        SyncDock();
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f)
            return;

        for (int i = 0; i < _effects.Count; i++)
        {
            Effect effect = _effects[i];
            if (!effect.Visible)
                continue;

            // Timer 0xf0e0f0: 1 ms ⇒ the flag flips every tick, the face is redrawn once per frame.
            effect.HighlightOn = !effect.HighlightOn;
            effect.Face.style.backgroundImage = new StyleBackground(effect.HighlightOn ? effect.Highlight : effect.Normal);

            if (!effect.GlowActive)
                continue;

            effect.AlphaClock += dt;
            while (effect.AlphaClock >= AlphaInterval)
            {
                effect.AlphaClock -= AlphaInterval;
                if (!effect.AlphaRising)
                {
                    effect.Alpha += AlphaStep;
                    if (effect.Alpha >= 1f)
                    {
                        effect.Alpha = 1f;
                        effect.AlphaRising = true;
                    }
                }
                else
                {
                    effect.Alpha -= AlphaStep;
                    if (effect.Alpha <= 0f)
                    {
                        effect.Alpha = 0f;
                        effect.GlowActive = false;
                        break;
                    }
                }
            }

            effect.ScaleClock += dt;
            while (effect.ScaleClock >= ScaleInterval)
            {
                effect.ScaleClock -= ScaleInterval;
                effect.Scale += GlowScaleStep;
            }

            PaintGlow(effect);
        }
    }

    static void PaintGlow(Effect effect)
    {
        if (!effect.GlowActive)
        {
            effect.Glow1Element.style.display = DisplayStyle.None;
            effect.Glow2Element.style.display = DisplayStyle.None;
            return;
        }

        float size = effect.Scale * GlowScaleFactor;
        float offset = FaceSize * 0.5f - size * 0.5f;

        effect.Glow1Element.style.display = DisplayStyle.Flex;
        effect.Glow1Element.style.left = -(GlowTextureSize - (int)FaceSize) / 2f;
        effect.Glow1Element.style.top = -(GlowTextureSize - (int)FaceSize) / 2f;
        effect.Glow1Element.style.width = GlowTextureSize;
        effect.Glow1Element.style.height = GlowTextureSize;
        effect.Glow1Element.style.opacity = effect.Alpha;

        effect.Glow2Element.style.display = DisplayStyle.Flex;
        effect.Glow2Element.style.left = offset;
        effect.Glow2Element.style.top = offset;
        effect.Glow2Element.style.width = size;
        effect.Glow2Element.style.height = size;
        effect.Glow2Element.style.opacity = effect.Alpha;
    }

    // ---- retail events ----

    /// <summary>TutorialUiNetMsg QuestionMark → Interface event 1510: show TutorialBtnWnd + BeginEffect(QuestionID).</summary>
    public void ShowQuestionMark(int questionId)
    {
        BeginEffect(_tutorial, questionId);
    }

    /// <summary>ShowQuestMarkNetMsg → Interface event 1520: show QuestBtnWnd + BeginEffect(QuestID).</summary>
    public void ShowQuestMark(int questId)
    {
        if (questId <= 0)
        {
            Debug.LogError($"[HudNotificationButtons] ShowQuestMark without a quest id ({questId}).");
            return;
        }
        BeginEffect(_quest, questId);
    }

    void BeginEffect(Effect effect, int effectNumber)
    {
        if (effect == null)
        {
            Debug.LogError("[HudNotificationButtons] BeginEffect before the HUD buttons were attached (ChatWnd not built yet).");
            return;
        }

        effect.EffectNumber = effectNumber;
        effect.Scale = GlowStartScale;
        effect.Alpha = 0f;
        effect.AlphaRising = false;
        effect.GlowActive = true;
        effect.AlphaClock = 0f;
        effect.ScaleClock = 0f;
        effect.Visible = true;
        effect.Host.style.display = DisplayStyle.Flex;
        effect.Host.BringToFront();
        SyncDock();
    }

    void OnClick(Effect effect)
    {
        int number = effect.EffectNumber;
        Hide(effect);

        switch (effect.EffectType)
        {
            case 0:
                // nwindow.dll 0x100066dd: RequestTutorialQuestionMark(+0x348).
                ZoneCommands.Send(new RequestTutorialQuestionMarkCommand(number));
                break;
            case 1:
                // nwindow.dll 0x10006679: select the quest, open MainWnd's 5th tab, raise event 730 (QuestID).
                if (HudCorePacketServices.CharacterInfo == null)
                {
                    Debug.LogError("[HudNotificationButtons] CharacterInfoWindow is not bound; the quest journal cannot open.");
                    return;
                }
                HudCorePacketServices.CharacterInfo.ShowWindow();
                HudCorePacketServices.CharacterInfo.OpenQuestJournal();
                QuestJournalState.SelectCurrent(number);
                break;
            default:
                Debug.LogError($"[HudNotificationButtons] {effect.WindowName} has unsupported effectType {effect.EffectType}.");
                break;
        }
    }

    static void Hide(Effect effect)
    {
        effect.Visible = false;
        effect.GlowActive = false;
        effect.HighlightOn = false;
        effect.Host.style.display = DisplayStyle.None;
        effect.Face.style.backgroundImage = new StyleBackground(effect.Normal);
        effect.Glow1Element.style.display = DisplayStyle.None;
        effect.Glow2Element.style.display = DisplayStyle.None;
    }
}
