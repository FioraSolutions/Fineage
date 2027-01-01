using FMOD;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VContainer;

using UnityEngine.UIElements;

public partial class ShowListWindow : L2PopupWindow
{
    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            WireGameWindowPacketServices();
        }
        else
        {
            Destroy(this);
        }
    }

    private void Start()
    {
        WireGameWindowPacketServices();
    }

    private void WireGameWindowPacketServices()
    {
        GameWindowPacketServices.Bind(showList: this);
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        yield return new WaitForEndOfFrame();

        _СЃancelButton = _windowEle.Q<Button>("CancelButton");
        _okButton = _windowEle.Q<Button>("StartButton");
        VisualElement content = _windowEle.Q("content");

        _dropdown = content.Q<DropdownField>("comboBox");

        DisableEventOnOver(_dropdown);

        _dropdown.RegisterValueChangedCallback(OnDropdownValueChanged);

        _okButton.RegisterCallback<ClickEvent>(OnClick);
        _СЃancelButton.RegisterCallback<ClickEvent>(OnCancel);

        OnCenterScreen(_root);
    }
}
