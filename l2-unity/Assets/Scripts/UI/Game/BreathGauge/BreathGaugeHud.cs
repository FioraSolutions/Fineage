using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Native UI Toolkit breath bar (cyan SetupGauge CYAN).</summary>
public static class BreathGaugeHud
{
    const string RootClass = "il-native-breath-gauge-root";
    const string FillClass = "il-native-breath-gauge-fill";

    static VisualElement _root;
    static VisualElement _fill;
    static BreathGaugeHudDriver _driver;

    public static void Mount(VisualElement gameRoot)
    {
        if (gameRoot == null || _root != null)
            return;

        _root = new VisualElement { name = "BreathGaugeRoot", pickingMode = PickingMode.Ignore };
        _root.AddToClassList(RootClass);
        _root.style.display = DisplayStyle.None;

        _fill = new VisualElement { name = "BreathGaugeFill", pickingMode = PickingMode.Ignore };
        _fill.AddToClassList(FillClass);
        _root.Add(_fill);

        gameRoot.Add(_root);

        if (_driver == null)
        {
            var host = new GameObject(nameof(BreathGaugeHudDriver));
            Object.DontDestroyOnLoad(host);
            _driver = host.AddComponent<BreathGaugeHudDriver>();
        }
    }

    public static void EnsureVisible()
    {
        if (_root != null)
            _root.style.display = DisplayStyle.Flex;
    }

    public static void EnsureHidden()
    {
        if (_root != null)
            _root.style.display = DisplayStyle.None;
    }

    internal static void RefreshFill()
    {
        if (_fill == null)
            return;

        float rem = BreathGaugeOverlay.Remaining01;
        if (rem < 0f)
        {
            EnsureHidden();
            return;
        }

        EnsureVisible();
        _fill.style.width = new Length(rem * 100f, LengthUnit.Percent);
    }

    sealed class BreathGaugeHudDriver : MonoBehaviour
    {
        void Update()
        {
            BreathGaugeOverlay.Tick();
            RefreshFill();
        }
    }
}