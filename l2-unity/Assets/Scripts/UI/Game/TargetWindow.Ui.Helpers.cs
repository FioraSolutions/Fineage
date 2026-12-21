using System;

using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class TargetWindow : L2Window
{
    private void TooogleHide(bool isHideHpBar)
    {
        if (isHideHpBar){
            HideBar();
        }
        else{
            ShowBar();
        }
    }

    private void HideBar()
    {
        if (_HPBarBG != null)
            _HPBarBG.style.display = DisplayStyle.None;
        if (_HPBar != null)
            _HPBar.style.display = DisplayStyle.None;
    }

    private void ShowBar()
    {
        if (_HPBarBG != null)
            _HPBarBG.style.display = DisplayStyle.Flex;
        if (_HPBar != null)
            _HPBar.style.display = DisplayStyle.Flex;
    }
}