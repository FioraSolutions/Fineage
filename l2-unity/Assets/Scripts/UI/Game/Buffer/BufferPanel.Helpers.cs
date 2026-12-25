using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using static UnityEngine.Rendering.DebugUI;

public partial class BufferPanel : L2Window
{
    protected override void LoadAssets()
    {
        _barSlotTemplate = LoadAsset("Data/UI/_Elements/Template/SlotBuffer");
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/Buffer/SkillTray");
    }

    /// <summary>interface.xdat AbnormalStatusWnd: TOP_LEFT 176,0 (docs/ui-original/AbnormalStatusWnd.json).</summary>
    const float InterludeAbnormalStatusWndLeft = 176f;
    const float InterludeAbnormalStatusWndTop = 0f;

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        if (_windowEle == null)
        {
            Debug.LogError("[BufferPanel] SkillTray.uxml did not instantiate — the buff tray is missing.");
            yield break;
        }

        // Native flex layout (SkillTray.uxml + .il-native-buff-* in L2StyleSheet.uss): the window sizes
        // itself to the visible icons. InterludeWindowLayout.Apply is not used here: it pins the xdat
        // 38x26 root and lays StatusIcon out as an absolute 26x26 box, so extra rows could not grow it.
        _windowEle.AddToClassList("drag-area");
        _windowEle.style.position = Position.Absolute;
        _windowEle.style.left = InterludeAbnormalStatusWndLeft;
        _windowEle.style.top = InterludeAbnormalStatusWndTop;

        // Left 12px column: the shared native SmallWnd frame rail, which follows the live window height.
        VisualElement rail = InterludeHudLeftFrameRail.PaintRootGutter(_windowEle, "AbnormalStatusWnd");
        if (rail == null)
            Debug.LogError("[BufferPanel] Failed to attach shared left frame rail (InterludeSmallWndLeftRail).");

        _content = GetElementById("content");
        if (_content == null)
            _content = _windowEle;
        DragManipulator drag = new DragManipulator(_windowEle, _windowEle);
        _windowEle.AddManipulator(drag);

        CreateItemsPanel1();

        yield return new WaitForEndOfFrame();

        SyncVisibility();
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
        _dictElement?.Clear();
        _dictElement = null;
        _bLink?.OnDisable();
    }
}
