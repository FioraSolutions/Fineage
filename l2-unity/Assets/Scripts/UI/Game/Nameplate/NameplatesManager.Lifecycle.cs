using System;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering;

public partial class NameplatesManager : MonoBehaviour, INameplateRoster
{
    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            NameplatePacketServices.Bind(nameplates: this);
        }
        else
        {
            Destroy(this);
            return;
        }

        _bubbleResolver = new NameplateBubbleResolver();
        _entryStore = new NameplateEntryStore(_bubbleResolver);
        _pixelSnap = new NameplatePixelSnap();
        _textDrawer = new NameplateTextDrawer();
        _bubbleDrawer = new NameplateBubbleDrawer();
        _castBarDrawer = new NameplateCastBarDrawer();
        _questMarkDrawer = new NameplateQuestMarkDrawer();
        _crestDrawer = new NameplateCrestDrawer();
        _groundDropLabelDrawer = new GroundDropItemLabelDrawer();
        CrestPacketServices.EnsureWired();

        ApplySettingsToSubsystems();
        EnsureResources();

        _upsertUserInRange = UpsertUserInRange;
        _upsertNpcInRange = UpsertNpcInRange;
    }

    private void OnEnable()
    {
        if (!_subscribed)
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            _subscribed = true;
        }
    }

    private void OnDisable()
    {
        if (_subscribed)
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            _subscribed = false;
        }
    }

    private void OnDestroy()
    {
        OnDisable();
        _entryStore?.Clear();
        _pixelSnap?.ClearAll();
        _textDrawer?.Dispose();
        _bubbleDrawer?.Dispose();
        _castBarDrawer?.Dispose();
        _questMarkDrawer?.Dispose();
        _crestDrawer?.Dispose();
        _groundDropLabelDrawer?.Dispose();

        if (_instance == this)
        {
            _instance = null;
        }
    }

    public void SetMask(LayerMask mask)
    {
        _entityMask = mask;
    }
}
