using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public sealed partial class DeadWindow : L2Window
{

    private static DeadWindow _instance;
    [Obsolete("Use [Inject] / PacketServices instead")]
    public static DeadWindow Instance { get { return _instance; } }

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
        GameWindowPacketServices.Bind(dead: this);
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }


    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/DeadWindow");
    }


    protected override IEnumerator BuildWindow(VisualElement root)
    {

        InitWindow(root);

        yield return new WaitForEndOfFrame();

        OnCenterScreen(root);
        WireRestartButtons();

    }

}