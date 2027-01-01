using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;
using VContainer;

public partial class ExitWindow : L2PopupWindow
{
    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);

        // root.Add(_windowEle);

        yield return new WaitForEndOfFrame();

        _expAcquired = (Label)GetElementById("CountExp");
        _adenaAcquired = (Label)GetElementById("CountAdena");
        _itemAcquired = (Label)GetElementById("CountItem");
        _restartButton = (Button)GetElementByClass("restart-button");
        _exitButton = (Button)GetElementByClass("exit-button");

        Button initializeButton = (Button)GetElementByClass("initialize-button");
        initializeButton.AddManipulator(new ButtonClickSoundManipulator(initializeButton));

        OnCenterScreen(_root);
        HideWindow();

        _restartButton.RegisterCallback<ClickEvent>((evt) => HandleRestartButtonClick());
        _exitButton.RegisterCallback<ClickEvent>((evt) => HandleExitButtonClick());
    }

    public void OpenWindow(bool exit)
    {
        if (exit)
        {
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, "Exit Game");
            _restartButton.style.display = DisplayStyle.None;
            _exitButton.style.display = DisplayStyle.Flex;
        }
        else
        {
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, "Restart Game");
            _restartButton.style.display = DisplayStyle.Flex;
            _exitButton.style.display = DisplayStyle.None;
        }

        ShowWindow();
    }

    public override void ShowWindow()
    {
        base.ShowWindow();
        SystemUIPacketServices.Ui.WindowOpened(this);
    }

    public override void HideWindow()
    {
        base.HideWindow();
        SystemUIPacketServices.Audio.PlayUISound("window_close");
        SystemUIPacketServices.Ui.WindowClosed(this);
    }

    private void HandleRestartButtonClick()
    {
        HideWindow();
        GameManager manager = GamePacketServices.Manager;
        if (manager != null)
            manager.RestartToCharacterSelect();
    }

    private void HandleExitButtonClick()
    {
        HideWindow();
        IGameManager manager = NetGameHost.TryGet()
            ?? (IGameManager)GamePacketServices.Manager;
        if (manager != null)
            manager.QuitGame();
        else
            Application.Quit();
    }
}
