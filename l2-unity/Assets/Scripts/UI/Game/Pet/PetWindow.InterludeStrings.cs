using UnityEngine;
using UnityEngine.UIElements;

public partial class PetWindow
{
    static bool _localeHookInstalled;

    static readonly (string control, int sysstring)[] DetailHeadsStatic = DetailHeads;

    void EnsurePetLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForPetWindow;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForPetWindow;
            _localeHookInstalled = false;
        });
    }

    void OnLocaleChangedForPetWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        if (_petPlate != null)
            ApplyPlateStaticLabels(_petPlate, pet: true);
        if (_servitorPlate != null)
            ApplyPlateStaticLabels(_servitorPlate, pet: false);
    }

    /// <summary>Paints PetWnd / SummonedWnd stat headers and tab captions from the active sysstring locale.</summary>
    public static void ApplyPlateStaticLabels(VisualElement plate, bool pet)
    {
        if (plate == null)
            return;

        foreach (var head in DetailHeadsStatic)
            SetText(plate, head.control, ResolveSysstring(head.sysstring));

        string[] tabs = pet
            ? new[] { "PetWnd_Status", "PetWnd_Action", "PetWnd_Inventory" }
            : new[] { "SummonedWnd_Status", "SummonedWnd_Action" };
        int[] tabStrings = { 491, 492, 493 };
        for (int i = 0; i < tabs.Length; i++)
        {
            var tab = plate.Q<Button>("TabCtrl_" + tabs[i]);
            if (tab == null)
                continue;
            tab.text = ResolveSysstring(tabStrings[i]);
        }

        if (pet)
        {
            var nameBtn = plate.Q<Button>("btnName");
            if (nameBtn != null)
                nameBtn.text = ResolveSysstring(497);
        }
    }

    static string ResolveSysstring(int id)
    {
        string s = TablePacketServices.SysStrings != null ? TablePacketServices.SysStrings.Get(id) : null;
        if (string.IsNullOrEmpty(s) || s.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError("[PetWnd] sysstring " + id + " missing.");
            return string.Empty;
        }

        return s;
    }
}