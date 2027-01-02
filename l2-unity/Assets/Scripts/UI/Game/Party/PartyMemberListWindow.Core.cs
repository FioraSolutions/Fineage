using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class PartyMemberListWindow : L2Window
{
    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            WirePartyPacketServices();
        }
        else if (_instance != this)
        {
            Destroy(this);
        }
    }

    private void Start()
    {
        WirePartyPacketServices();
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private void WirePartyPacketServices()
    {
        PartyPacketServices.Bind(memberList: this);
    }

    /// <summary>
    /// Late bind for tests / re-attach: a rebuilt HUD host drops the component reference but the packet
    /// path still resolves through <see cref="PartyPacketServices"/>.
    /// </summary>
    internal void BindForRuntime()
    {
        _instance = this;
        PartyPacketServices.Bind(memberList: this);
    }

    protected override void LoadAssets()
    {
        // PartyWnd has no authored body in the .uc script beyond its xdat controls: the plates, the two
        // small buttons and the eight rows all come from the extracted layout asset, so the UXML files are
        // empty hosts, exactly like PetStatusWindow.
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/PartyWindow");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        if (_windowEle == null)
        {
            Debug.LogError("[Party] PartyWnd host element missing — the party window cannot be built.");
            yield break;
        }

        VisualElement rail = InterludeHudLeftFrameRail.PaintRootGutter(_windowEle, NormalLayoutName);
        if (rail == null)
        {
            Debug.LogError("[Party] PartyWnd failed to attach shared left frame rail (InterludeSmallWndLeftRail).");
        }

        _normalHost = _windowEle;
        _showSmallParty = PlayerPrefs.GetInt(SmallPartyPreferenceKey, 0) != 0;
        _pendingSmallParty = _showSmallParty;

        InterludeWindowLayout.Apply(_normalHost, NormalLayoutName);
        BuildCompactHost(root);

        yield return new WaitForEndOfFrame();

        _rows = BindRows(_normalHost, NormalLayoutName);
        _compactRows = BindRows(_compactHost, CompactLayoutName);

        _normalBuffButton = FindInHost(_normalHost, "btnBuff") as Button;
        _compactBuffButton = FindInHost(_compactHost, "btnBuff") as Button;
        _compactToggleButton = FindInHost(_compactHost, "btnOption") as Button;
        Button compactButton = FindInHost(_normalHost, "btnCompact") as Button;

        WireBuffButton(_normalBuffButton);
        WireBuffButton(_compactBuffButton);

        if (compactButton != null)
            compactButton.RegisterCallback<ClickEvent>(_ => ToggleOptionWindow());
        else
            Debug.LogError("[Party] PartyWnd.btnCompact missing after layout — the party window option cannot be opened.");

        if (_compactToggleButton != null)
            _compactToggleButton.RegisterCallback<ClickEvent>(_ => ToggleOptionWindow());
        else
            Debug.LogError("[Party] PartyWndCompact.btnOption missing after layout — the full window cannot be restored.");

        BuildOptionWindow(root);
        ApplySmallPartyWindow(_showSmallParty);

        DragManipulator drag = new DragManipulator(_normalHost, _normalHost);
        _normalHost.AddManipulator(drag);
        if (_compactHost != null)
            _compactHost.AddManipulator(new DragManipulator(_compactHost, _compactHost));

        // The zone may have pushed the roster while the tree was still cloning.
        RefreshFromList(PartyPacketServices.LastMemberList);
        ApplyPartyWindowStaticLabels();
        yield return null;
    }

#if UNITY_EDITOR
    /// <summary>
    /// Edit-mode path for tests: builds the host from the layout asset without a running coroutine host.
    /// </summary>
    public void BuildForTests(VisualElement root)
    {
        if (_windowEle != null)
            return;
        EnsureAssetsLoaded();
        IEnumerator build = BuildWindow(root);
        while (build.MoveNext())
        {
        }
    }
#endif
}
