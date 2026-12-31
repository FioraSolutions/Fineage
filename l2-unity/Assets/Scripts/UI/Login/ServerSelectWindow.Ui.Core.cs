using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class ServerSelectWindow : L2Window
{
    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Login/ServerSelectWindow");
        _rowTemplate = LoadAsset("Data/UI/_Elements/Login/ServerSelectRow");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);

        yield return new WaitForEndOfFrame();

        if (_windowEle == null)
        {
            Debug.LogError("[ServerSelect] BuildWindow: _windowEle null after InitWindow");
            yield break;
        }

        VisualElement shell = _windowEle.Q("NCLoginServerWnd") ?? _windowEle;
        ServerSelectUiBinder.ApplyChromeLabels(shell);

        WireNativeButtons(shell);
        _listContentContainer = shell.Q<VisualElement>("ServerContainer");
        _serverRowElements = new List<VisualElement>();

        yield return new WaitForEndOfFrame();
    }

    void WireNativeButtons(VisualElement shell)
    {
        _confirmButton = shell.Q<Button>("ConfirmButton");
        if (_confirmButton != null)
        {
            _confirmButton.AddManipulator(new ButtonClickSoundManipulator(_confirmButton));
            _confirmButton.RegisterCallback<ClickEvent>(_ => ConfirmButtonPressed());
        }
        else
            Debug.LogError("[ServerSelect] ConfirmButton missing in UXML");

        _netStatusLabel = shell.Q<Label>("InfoMessage");

        Button cancelButton = shell.Q<Button>("CancelButton");
        if (cancelButton != null)
        {
            cancelButton.AddManipulator(new ButtonClickSoundManipulator(cancelButton));
            cancelButton.RegisterCallback<ClickEvent>(_ => CancelButtonPressed());
        }

        Button qualityButton = shell.Q<Button>("QualityButton");
        if (qualityButton != null)
        {
            qualityButton.AddManipulator(new ButtonClickSoundManipulator(qualityButton));
            qualityButton.RegisterCallback<ClickEvent>(_ =>
                Debug.LogError("[ServerSelect] Quality button has no Interlude handler in PR2 preview"));
        }
    }
}