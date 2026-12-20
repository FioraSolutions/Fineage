using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Original Lineage 2 Interlude <c>ItemEnchantWnd</c> layout, text, sound, and state helpers
/// (source: <c>system/interface.xdat</c> ct0, <c>Interface.u/ItemEnchantWnd.uc</c>, <c>official-waves.tsv</c>).
/// </summary>
public static class InterludeItemEnchantWnd
{
    public const string LayoutName = "ItemEnchantWnd";
    public const float WindowWidth = 256f;
    public const float WindowHeight = 401f;
    public const float TitleBarHeight = InterludeWindowTitleChrome.TitleBarHeight;
    public const float BackPlateHeight = WindowHeight - TitleBarHeight;

    public const string BackTexturePath = "Data/UI/Inventory/itemenchant_back";
    public const string BackPlateName = "Back_Image";
    public const string AnimOverlayName = "animelement";
    public const string TitleLabelId = "txtTitle";
    public const string ItemGridId = "ItemWnd";
    public const string OkButtonId = "btnOK";
    public const string CancelButtonId = "btnCancel";

    public const int SysStringWindowTitle = 1220;
    public const int SysStringPrompt = 1221;
    public const int SysStringOk = 140;
    public const int SysStringCancel = 141;

    public const int GridColumns = 6;
    public const int GridRows = 9;
    public const int GridCapacity = GridColumns * GridRows;

    public const string DefaultWindowTitle = "Item Enchant";
    public const string DefaultPromptText = "Choose Enchant Target";
    public const string SoundSuccess = "ItemSound3.sys_enchant_success";
    public const string SoundFail = "ItemSound3.sys_enchant_failed";

    public const float AnimOverlaySize = 216f;
    public const float AnimOverlayLeft = 20f;
    public const float AnimOverlayTop = 96f;

    public enum Phase
    {
        Closed = 0,
        Selecting = 1,
        AwaitingServer = 2,
        Animating = 3
    }

    /// <summary>
    /// Builds the Interlude <c>ItemEnchantWnd</c> visual tree on <paramref name="host"/> from
    /// <c>WindowLayouts.json</c>, attaches the 20px <see cref="InterludeWindowTitleChrome"/>, and places
    /// <c>itemenchant_back</c> at 1:1 texel scale directly below the title bar (y=20) so the 6x9 slot wells
    /// align pixel-for-pixel with <c>ItemWnd</c> and <c>btnOK</c>/<c>btnCancel</c> fit inside the 401px frame.
    /// Fails loud with <see cref="Debug.LogError"/> on any missing layout, texture, or control.
    /// </summary>
    public static bool ApplyLayout(
        VisualElement host,
        out VisualElement body,
        out VisualElement itemWnd,
        out Label txtTitle,
        out Button btnOk,
        out Button btnCancel,
        out VisualElement animOverlay)
    {
        body = null;
        itemWnd = null;
        txtTitle = null;
        btnOk = null;
        btnCancel = null;
        animOverlay = null;

        if (host == null)
        {
            Debug.LogError("[ItemEnchantWnd] ApplyLayout called with null host.");
            return false;
        }

        if (!InterludeWindowLayout.Apply(host, LayoutName))
        {
            Debug.LogError("[ItemEnchantWnd] Layout '" + LayoutName
                + "' is missing from Resources/Data/UI/Interlude/WindowLayouts.json.");
            return false;
        }

        var titleRoot = new InterludeLayoutControl
        {
            name = LayoutName,
            type = "Window",
            width = WindowWidth,
            height = WindowHeight,
            text = DefaultWindowTitle
        };
        body = InterludeWindowTitleChrome.Ensure(host, titleRoot, WindowWidth, WindowHeight);
        if (body == null)
        {
            Debug.LogError("[ItemEnchantWnd] InterludeWindowTitleChrome.Ensure returned null body.");
            return false;
        }

        // Move backTex off the root host onto Back_Image at top=20px (below FrameBack title strip).
        // itemenchant_back.png is 256x512 with visible artwork in y=0..379; paint 1:1 cropped, never stretched.
        host.style.backgroundImage = StyleKeyword.None;
        host.style.backgroundColor = Color.clear;
        host.style.overflow = Overflow.Hidden;

        Texture2D backTex = Resources.Load<Texture2D>(BackTexturePath);
        if (backTex == null)
        {
            Debug.LogError("[ItemEnchantWnd] Missing required background texture '" + BackTexturePath + "'.");
            return false;
        }

        VisualElement backPlate = body.Q<VisualElement>(BackPlateName);
        if (backPlate == null)
        {
            backPlate = new VisualElement { name = BackPlateName };
            body.Insert(0, backPlate);
        }
        else if (body.IndexOf(backPlate) != 0)
        {
            backPlate.SendToBack();
        }

        backPlate.pickingMode = PickingMode.Ignore;
        backPlate.style.position = Position.Absolute;
        backPlate.style.left = 0f;
        backPlate.style.top = TitleBarHeight;
        backPlate.style.width = WindowWidth;
        backPlate.style.height = BackPlateHeight;
        backPlate.style.overflow = Overflow.Hidden;
        backPlate.style.backgroundImage = new StyleBackground(backTex);
        backPlate.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
        backPlate.style.backgroundSize = new BackgroundSize(
            new Length(backTex.width, LengthUnit.Pixel),
            new Length(backTex.height, LengthUnit.Pixel));
        backPlate.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left);
        backPlate.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top);
        backPlate.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);

        txtTitle = body.Q<Label>(TitleLabelId) ?? host.Q<Label>(TitleLabelId);
        itemWnd = body.Q<VisualElement>(ItemGridId) ?? host.Q<VisualElement>(ItemGridId);
        btnOk = body.Q<Button>(OkButtonId) ?? host.Q<Button>(OkButtonId);
        btnCancel = body.Q<Button>(CancelButtonId) ?? host.Q<Button>(CancelButtonId);

        if (txtTitle == null)
        {
            Debug.LogError("[ItemEnchantWnd] Missing required control '" + TitleLabelId + "' after layout pass.");
            return false;
        }
        if (itemWnd == null)
        {
            Debug.LogError("[ItemEnchantWnd] Missing required control '" + ItemGridId + "' after layout pass.");
            return false;
        }
        if (btnOk == null)
        {
            Debug.LogError("[ItemEnchantWnd] Missing required control '" + OkButtonId + "' after layout pass.");
            return false;
        }
        if (btnCancel == null)
        {
            Debug.LogError("[ItemEnchantWnd] Missing required control '" + CancelButtonId + "' after layout pass.");
            return false;
        }

        txtTitle.pickingMode = PickingMode.Ignore;
        txtTitle.style.width = WindowWidth - 22f;
        txtTitle.style.height = 16f;
        txtTitle.style.overflow = Overflow.Hidden;
        txtTitle.style.whiteSpace = WhiteSpace.NoWrap;
        txtTitle.style.textOverflow = TextOverflow.Ellipsis;
        txtTitle.style.fontSize = 11f;
        txtTitle.style.color = new Color32(220, 220, 220, 255);
        txtTitle.style.unityTextAlign = TextAnchor.MiddleLeft;
        txtTitle.text = DefaultPromptText;

        animOverlay = body.Q<VisualElement>(AnimOverlayName);
        if (animOverlay == null)
        {
            animOverlay = new VisualElement { name = AnimOverlayName };
            body.Add(animOverlay);
        }
        animOverlay.pickingMode = PickingMode.Ignore;
        animOverlay.style.position = Position.Absolute;
        animOverlay.style.left = AnimOverlayLeft;
        animOverlay.style.top = AnimOverlayTop;
        animOverlay.style.width = AnimOverlaySize;
        animOverlay.style.height = AnimOverlaySize;
        animOverlay.style.display = DisplayStyle.None;
        animOverlay.BringToFront();

        VisualElement titleBar = host.Q<VisualElement>(InterludeWindowTitleChrome.TitleBarName);
        if (titleBar != null)
            titleBar.BringToFront();

        return true;
    }

    /// <summary>
    /// Formats the Interlude window title: <c>GetSystemString(1220) $ "(" $ GetItemName(ClassID) $ ")"</c>.
    /// </summary>
    public static string FormatWindowTitle(string baseTitle, string scrollName)
    {
        string prefix = string.IsNullOrWhiteSpace(baseTitle) ? DefaultWindowTitle : baseTitle.Trim();
        if (string.IsNullOrWhiteSpace(scrollName))
            return prefix;
        return prefix + "(" + scrollName.Trim() + ")";
    }

    /// <summary>
    /// Formats the status text displayed in <c>txtTitle</c> after an enchant roll resolves.
    /// </summary>
    public static string FormatResultText(bool isSuccess, int enchantLevel, int crystalCount)
    {
        if (isSuccess)
        {
            return enchantLevel > 0
                ? "Success! The item is now +" + enchantLevel
                : "Success!";
        }

        return crystalCount > 0
            ? "Failed! Obtained " + crystalCount + " crystal(s)."
            : "Failed!";
    }

    /// <summary>
    /// Official Interlude sound token from <c>systemmsg-e.tsv</c> / <c>official-waves.tsv</c>.
    /// </summary>
    public static string ResultSoundToken(bool isSuccess)
    {
        return isSuccess ? SoundSuccess : SoundFail;
    }

    /// <summary>
    /// Returns the Interlude crystal itemId for a given grade letter (<c>d</c>, <c>c</c>, <c>b</c>, <c>a</c>, <c>s</c>).
    /// Returns 0 for <c>none</c> or unknown grades.
    /// </summary>
    public static int CrystalItemIdForGrade(string gradeName)
    {
        if (string.IsNullOrEmpty(gradeName))
            return 0;

        switch (gradeName.Trim().ToLowerInvariant())
        {
            case "d": return 1458;
            case "c": return 1459;
            case "b": return 1460;
            case "a": return 1461;
            case "s": return 1462;
            default: return 0;
        }
    }

    /// <summary>
    /// True when an item's category matches the enchant scroll's <c>EtcItemType</c>.
    /// </summary>
    public static bool MatchesScrollType(string scrollEtcType, bool isWeapon, bool isArmorOrJewel)
    {
        if (string.IsNullOrEmpty(scrollEtcType))
            return false;

        if (scrollEtcType.EndsWith("_enchant_wp", StringComparison.Ordinal))
            return isWeapon;

        if (scrollEtcType.EndsWith("_enchant_am", StringComparison.Ordinal)
            || scrollEtcType.EndsWith("_enchant_ag", StringComparison.Ordinal))
            return isArmorOrJewel;

        return false;
    }

    /// <summary>
    /// Pure state machine for <c>ItemEnchantWnd</c> lifecycle and server/player close handshakes.
    /// </summary>
    public sealed class State
    {
        public Phase CurrentPhase { get; private set; }
        public bool IsZoneWire { get; private set; }
        public int ScrollObjectId { get; private set; }
        public int SelectedObjectId { get; private set; }
        public bool PendingCloseFromServer { get; private set; }

        public bool AcceptsTarget => IsZoneWire && CurrentPhase == Phase.Selecting;

        public void Open(int scrollObjectId, bool zoneWire)
        {
            CurrentPhase = Phase.Selecting;
            IsZoneWire = zoneWire;
            ScrollObjectId = scrollObjectId;
            SelectedObjectId = 0;
            PendingCloseFromServer = false;
        }

        public bool SelectTarget(int objectId)
        {
            if (CurrentPhase != Phase.Selecting)
                return false;
            if (objectId <= 0)
                return false;
            if (IsZoneWire && objectId == ScrollObjectId)
                return false;

            SelectedObjectId = objectId;
            return true;
        }

        public bool CanConfirm()
        {
            return CurrentPhase == Phase.Selecting
                && SelectedObjectId > 0
                && (!IsZoneWire || SelectedObjectId != ScrollObjectId);
        }

        public bool BeginConfirm()
        {
            if (!CanConfirm())
                return false;
            CurrentPhase = Phase.AwaitingServer;
            return true;
        }

        public bool BeginAnimation(bool closeAfterAnimation)
        {
            if (CurrentPhase == Phase.Closed)
                return false;
            CurrentPhase = Phase.Animating;
            PendingCloseFromServer = closeAfterAnimation;
            return true;
        }

        public bool FinishAnimation()
        {
            bool shouldClose = PendingCloseFromServer;
            PendingCloseFromServer = false;
            if (CurrentPhase == Phase.Animating)
                CurrentPhase = Phase.Selecting;
            return shouldClose;
        }

        public bool Close(bool fromServer)
        {
            bool shouldSendCancel = IsZoneWire && !fromServer && CurrentPhase != Phase.Closed;
            CurrentPhase = Phase.Closed;
            IsZoneWire = false;
            ScrollObjectId = 0;
            SelectedObjectId = 0;
            PendingCloseFromServer = false;
            return shouldSendCancel;
        }
    }
}
