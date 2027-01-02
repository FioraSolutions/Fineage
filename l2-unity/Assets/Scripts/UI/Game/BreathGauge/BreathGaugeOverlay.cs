using UnityEngine;

/// <summary>
/// Underwater breath timer driven by server <see cref="Fineage.Net.Contract.SetupGaugeNetMsg"/> (CYAN).
/// Rendering: <see cref="BreathGaugeHud"/>.
/// </summary>
public static class BreathGaugeOverlay
{
    static float _endTime;
    static float _duration;
    static bool _active;

    public static bool IsActive => _active && _duration > 0f;

    public static void ApplyServerGauge(int currentMs, int maxMs)
    {
        if (currentMs <= 0 || maxMs <= 0)
        {
            Hide();
            return;
        }

        float duration = maxMs / 1000f;
        float remain = currentMs / 1000f;
        if (duration <= 0f || remain < 0f)
        {
            Debug.LogError(
                "[BreathGauge] invalid SetupGauge CYAN times currentMs=" + currentMs + " maxMs=" + maxMs);
            Hide();
            return;
        }

        _duration = duration;
        _endTime = Time.time + remain;
        _active = true;
        BreathGaugeHud.EnsureVisible();
    }

    public static void Hide()
    {
        _active = false;
        _duration = 0f;
        BreathGaugeHud.EnsureHidden();
    }

    /// <summary>Remaining fill 0..1 while active; -1 when hidden.</summary>
    public static float Remaining01
    {
        get
        {
            if (!_active || _duration <= 0f)
                return -1f;
            float left = _endTime - Time.time;
            if (left <= 0f)
            {
                _active = false;
                BreathGaugeHud.EnsureHidden();
                return 0f;
            }

            return Mathf.Clamp01(left / _duration);
        }
    }

    internal static void Tick()
    {
        if (!_active)
            return;
        _ = Remaining01;
    }
}