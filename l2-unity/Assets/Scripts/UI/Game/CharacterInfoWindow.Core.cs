using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class CharacterInfoWindow : L2PopupWindow, ICharacterInfoValues
{
    void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            WireHudCorePacketServices();
        }
        else
        {
            Destroy(this);
        }
    }

    void OnDestroy()
    {
        _questTree?.Dispose();
        _questTree = null;
        _instance = null;
    }

    void Start()
    {
        WireHudCorePacketServices();
    }
}
