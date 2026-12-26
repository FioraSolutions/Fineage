using System;
using UnityEngine;
using UnityEngine.UIElements;

public partial class LoginWindow
{
    const string FineageSiteUrl = "https://fineage.evpoint.by";

    OptionWndController _options;
    readonly OptionsPanelOpenState _optionsState = new OptionsPanelOpenState();

    void WireLoginMenu(VisualElement root)
    {
        WireMenuButton(root, "NewAccountButton", OnNewAccountPressed);
        WireMenuButton(root, "LostAccountButton", OnLostAccountPressed);
        WireMenuButton(root, "OptionsButton", OnOptionsPressed);
        WireMenuButton(root, "ProductionTeamButton", OnProductionTeamPressed);
    }

    static void WireMenuButton(VisualElement root, string name, Action handler)
    {
        Button button = root.Q<Button>(name);
        if (button == null)
            return;

        button.AddManipulator(new ButtonClickSoundManipulator(button));
        button.RegisterCallback<ClickEvent>(_ => handler());
    }

    void OnNewAccountPressed()
    {
        Application.OpenURL(FineageSiteUrl);
    }

    void OnLostAccountPressed()
    {
        Application.OpenURL(FineageSiteUrl);
    }

    void OnOptionsPressed()
    {
        VisualElement host = _root != null && _root.panel != null
            ? _root.panel.visualTree
            : _root;
        OptionWndToggle.Toggle(host, ref _options, _optionsState);
    }

    void OnProductionTeamPressed()
    {
        Application.OpenURL("https://github.com/FioraSolutions/Fineage");
    }
}
