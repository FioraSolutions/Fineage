using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class ExitWindow : L2PopupWindow
{
    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            WireSystemUIPacketServices();
        }
        else
        {
            Destroy(this);
        }
    }

    private void Start()
    {
        WireSystemUIPacketServices();
    }

    private void WireSystemUIPacketServices()
    {
        SystemUIPacketServices.Bind(ui: _gameUi, audio: _audio, exit: this);
    }

    private void OnDestroy()
    {
        _instance = null;
    }

    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset(ExitWindowCatalog.UxmlResource);
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);
        ExitWindowChrome.Apply(this, _windowEle, L10n.Get(ExitWindowCatalog.UiKeyPlayReportTitle));
        ApplyExitWindowChrome();
    }
}
