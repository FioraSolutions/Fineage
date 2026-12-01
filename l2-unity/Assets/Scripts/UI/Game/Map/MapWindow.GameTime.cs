using UnityEngine;
using UnityEngine.UIElements;

public partial class MapWindow
{
    WorldClock _subscribedClock;
    bool _gameTimeCentered;

    void SubscribeGameTimeClock()
    {
        UnsubscribeGameTimeClock();
        _subscribedClock = WorldClockPacketServices.Clock ?? WorldClock.EnsurePersistent();
        if (_subscribedClock == null)
        {
            Debug.LogError("[MapWindow] Cannot subscribe to game time: WorldClock missing.");
            return;
        }

        _subscribedClock.GameTimeLabelChanged += OnGameTimeLabelChanged;
        RefreshMinimapGameTime();
    }

    void UnsubscribeGameTimeClock()
    {
        if (_subscribedClock == null)
            return;
        _subscribedClock.GameTimeLabelChanged -= OnGameTimeLabelChanged;
        _subscribedClock = null;
    }

    void OnGameTimeLabelChanged(int hour24, int minute) => ApplyMinimapGameTime(hour24, minute);

    public void RefreshMinimapGameTime()
    {
        WorldClock clock = _subscribedClock ?? WorldClockPacketServices.Clock;
        if (clock == null || !clock.TryGetMobiusGameHourMinute(out int hour, out int minute))
            return;
        ApplyMinimapGameTime(hour, minute);
    }

    void ApplyMinimapGameTime(int hour24, int minute)
    {
        if (_windowEle == null)
            return;

        var label = GetElementById("txtGameTime") as Label;
        if (label == null)
        {
            Debug.LogError("[MapWindow] txtGameTime missing from MinimapWnd layout.");
            return;
        }

        label.text = InterludeMinimapGameTime.FormatHudLabel(hour24, minute);

        bool day = InterludeMinimapGameTime.IsDaylightHour(hour24);
        VisualElement sun = GetElementById("texSun");
        VisualElement moon = GetElementById("texMoon");
        if (sun == null || moon == null)
        {
            Debug.LogError("[MapWindow] texSun or texMoon missing from MinimapWnd layout.");
            return;
        }

        sun.style.display = day ? DisplayStyle.Flex : DisplayStyle.None;
        moon.style.display = day ? DisplayStyle.None : DisplayStyle.Flex;
        label.style.unityTextAlign = TextAnchor.MiddleLeft;
        // Center once after xdat apply — never rewrite from live style (jumps on window drag).
        CenterGameTimeLabelOnce(label);
    }

    /// <summary>
    /// xdat: texSun at y=57 h=25, txtGameTime relative y=+12 → top 69 (bottom-biased).
    /// Fineage centers on the icon: 57 + (25-12)/2 = 63.5. WindowLayouts stays at xdat y=12
    /// so compile_window_layout / pr-sanity stay in sync with docs/ui-original.
    /// </summary>
    void CenterGameTimeLabelOnce(Label label)
    {
        if (_gameTimeCentered || label == null)
            return;
        const float sunTop = 57f;
        const float sunHeight = 25f;
        const float labelHeight = 12f;
        label.style.top = sunTop + (sunHeight - labelHeight) * 0.5f;
        _gameTimeCentered = true;
    }

    void OnDestroy()
    {
        UnsubscribeGameTimeClock();
    }
}
