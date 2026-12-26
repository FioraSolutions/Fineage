using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude-styled 125x17 combo box whose popup mounts directly onto the top-level overlay root
/// (panel.visualTree when attached, or an explicit overlay host), calls BringToFront(), and never
/// clips against the 256x480 OptionWnd bounds (Refs #2911).
/// </summary>
public sealed class OptionWndComboBox : VisualElement
{
    readonly Label _valueLabel;
    readonly VisualElement _arrow;
    readonly List<string> _choices = new List<string>();
    readonly Func<VisualElement> _overlayRootProvider;
    readonly Action<OptionWndComboBox> _beforeOpen;

    VisualElement _backdrop;
    VisualElement _popup;
    int _selectedIndex = -1;

    public event Action<int> SelectedIndexChanged;

    public int SelectedIndex => _selectedIndex;
    public IReadOnlyList<string> Choices => _choices;
    public bool IsPopupOpen => _popup != null && _popup.parent != null;
    public VisualElement ActivePopup => _popup;

    public OptionWndComboBox(
        string controlName,
        Func<VisualElement> overlayRootProvider,
        Action<OptionWndComboBox> beforeOpen = null)
    {
        name = controlName;
        _overlayRootProvider = overlayRootProvider;
        _beforeOpen = beforeOpen;
        pickingMode = PickingMode.Position;
        AddToClassList("optionwnd-combo");

        VisualElement bgLeft = new VisualElement { name = controlName + "_BgLeft", pickingMode = PickingMode.Ignore };
        bgLeft.AddToClassList("optionwnd-combo-bg-left");
        Add(bgLeft);

        VisualElement bgMid = new VisualElement { name = controlName + "_BgMid", pickingMode = PickingMode.Ignore };
        bgMid.AddToClassList("optionwnd-combo-bg-mid");
        Add(bgMid);

        _valueLabel = new Label { name = controlName + "_Label", pickingMode = PickingMode.Ignore };
        _valueLabel.AddToClassList("optionwnd-combo-text");
        Add(_valueLabel);

        _arrow = new VisualElement { name = controlName + "_Arrow", pickingMode = PickingMode.Ignore };
        _arrow.AddToClassList("optionwnd-combo-arrow");
        Add(_arrow);

        RegisterCallback<DetachFromPanelEvent>(_ => ClosePopup());

        RegisterCallback<ClickEvent>(evt =>
        {
            evt.StopPropagation();
            if (IsPopupOpen)
                ClosePopup();
            else
                OpenPopup();
        });
    }

    public void SetChoices(IEnumerable<string> items, int selectedIndex = 0)
    {
        _choices.Clear();
        if (items != null)
            _choices.AddRange(items);

        if (_choices.Count == 0)
        {
            _selectedIndex = -1;
            _valueLabel.text = string.Empty;
        }
        else
        {
            SetSelectedIndexWithoutNotify(Mathf.Clamp(selectedIndex, 0, _choices.Count - 1));
        }
    }

    public void SetSelectedIndexWithoutNotify(int index)
    {
        if (_choices.Count == 0)
        {
            _selectedIndex = -1;
            _valueLabel.text = string.Empty;
            return;
        }

        _selectedIndex = Mathf.Clamp(index, 0, _choices.Count - 1);
        _valueLabel.text = _choices[_selectedIndex];
    }

    public void SelectIndex(int index)
    {
        if (_choices.Count == 0)
            return;

        int clamped = Mathf.Clamp(index, 0, _choices.Count - 1);
        bool changed = clamped != _selectedIndex;
        _selectedIndex = clamped;
        _valueLabel.text = _choices[_selectedIndex];
        ClosePopup();
        if (changed)
            SelectedIndexChanged?.Invoke(_selectedIndex);
    }

    public void OpenPopup()
    {
        if (_choices.Count == 0)
            return;

        _beforeOpen?.Invoke(this);
        ClosePopup();

        VisualElement overlayRoot = ResolveOverlayRoot();
        if (overlayRoot == null)
            return;

        _backdrop = new VisualElement
        {
            name = name + "_Backdrop",
            pickingMode = PickingMode.Position,
        };
        _backdrop.AddToClassList("optionwnd-combo-backdrop");
        _backdrop.RegisterCallback<ClickEvent>(evt =>
        {
            evt.StopPropagation();
            ClosePopup();
        });

        _popup = new VisualElement
        {
            name = name + "_Popup",
            pickingMode = PickingMode.Position,
        };
        _popup.AddToClassList("optionwnd-combo-popup");

        ScrollView scroll = new ScrollView(ScrollViewMode.Vertical)
        {
            name = name + "_Scroll",
        };
        scroll.AddToClassList("optionwnd-combo-scroll");

        for (int i = 0; i < _choices.Count; i++)
        {
            int captured = i;
            Button itemBtn = new Button(() => SelectIndex(captured))
            {
                name = name + "_Item_" + i,
                text = _choices[i],
                pickingMode = PickingMode.Position,
            };
            itemBtn.AddToClassList("optionwnd-combo-item");
            if (i == _selectedIndex)
                itemBtn.AddToClassList("optionwnd-combo-item--selected");
            scroll.Add(itemBtn);
        }

        _popup.Add(scroll);
        ApplyOverlayStyleSheet(_backdrop);
        ApplyOverlayStyleSheet(_popup);
        PositionPopupRelativeToOverlay(overlayRoot);

        VisualElement positionedPopup = _popup;
        VisualElement positionedRoot = overlayRoot;
        positionedPopup.RegisterCallback<GeometryChangedEvent>(_ =>
        {
            if (_popup == positionedPopup)
                PositionPopupRelativeToOverlay(positionedRoot);
        });
        overlayRoot.Add(_backdrop);
        overlayRoot.Add(_popup);
        _backdrop.BringToFront();
        _popup.BringToFront();
        AddToClassList("optionwnd-combo--open");
    }

    public void ClosePopup()
    {
        RemoveFromClassList("optionwnd-combo--open");
        _popup?.RemoveFromHierarchy();
        _backdrop?.RemoveFromHierarchy();
        _popup = null;
        _backdrop = null;
    }


    void ApplyOverlayStyleSheet(VisualElement element)
    {
        // StyleSheets on OptionWndController do not cascade to siblings mounted on panel.visualTree.
        // Resources.Load<StyleSheet>(OptionWnd.uss) returns the built-in "inlineStyle" sheet, not OptionWnd.
        // Reuse the OptionWnd stylesheet already attached by the UXML <Style> reference.
        StyleSheet uss = FindOptionWndStyleSheet();
        if (uss == null)
        {
            Debug.LogError("[OptionWnd] Missing OptionWnd stylesheet for dropdown overlay '" + name + "'");
            return;
        }
        if (!element.styleSheets.Contains(uss))
            element.styleSheets.Add(uss);
    }

    StyleSheet FindOptionWndStyleSheet()
    {
        for (VisualElement cur = this; cur != null; cur = cur.parent)
        {
            for (int i = 0; i < cur.styleSheets.count; i++)
            {
                StyleSheet sheet = cur.styleSheets[i];
                if (sheet != null && sheet.name == "OptionWnd")
                    return sheet;
            }
        }
        StyleSheet[] loaded = Resources.LoadAll<StyleSheet>(OptionWndAssets.UssResourcePath);
        for (int i = 0; i < loaded.Length; i++)
        {
            if (loaded[i] != null && loaded[i].name == "OptionWnd")
                return loaded[i];
        }
        return null;
    }

    VisualElement ResolveOverlayRoot()
    {
        if (panel != null && panel.visualTree != null)
            return panel.visualTree;
        VisualElement provided = _overlayRootProvider?.Invoke();
        if (provided != null)
            return provided;
        VisualElement cur = this;
        while (cur.parent != null)
            cur = cur.parent;
        return cur;
    }


    Rect ResolveOverlayBounds(VisualElement overlayRoot)
    {
        // EditMode panel.visualTree can stay at a stale default size while the UIDocument root is the real panel.
        Rect bounds = overlayRoot.worldBound;
        if (float.IsNaN(bounds.width) || float.IsNaN(bounds.height))
            bounds = new Rect(0f, 0f, 0f, 0f);
        for (int i = 0; i < overlayRoot.childCount; i++)
        {
            VisualElement child = overlayRoot[i];
            if (child == _backdrop || child == _popup)
                continue;
            Rect childBound = child.worldBound;
            if (float.IsNaN(childBound.width) || float.IsNaN(childBound.height))
                continue;
            if (childBound.width * childBound.height > bounds.width * bounds.height)
                bounds = childBound;
        }
        return bounds;
    }

    void PositionPopupRelativeToOverlay(VisualElement overlayRoot)
    {
        Rect triggerWorld = worldBound;
        Rect rootWorld = ResolveOverlayBounds(overlayRoot);
        if (_backdrop != null && !float.IsNaN(rootWorld.width) && rootWorld.width > 1f)
        {
            _backdrop.style.position = Position.Absolute;
            _backdrop.style.left = 0;
            _backdrop.style.top = 0;
            _backdrop.style.right = StyleKeyword.Auto;
            _backdrop.style.bottom = StyleKeyword.Auto;
            _backdrop.style.width = rootWorld.width;
            _backdrop.style.height = rootWorld.height;
        }
        float popupWidth = triggerWorld.width > 1f ? triggerWorld.width : 125f;
        float estHeight = Mathf.Min(168f, _choices.Count * 17f + 6f);

        float left = !float.IsNaN(triggerWorld.x) && !float.IsNaN(rootWorld.x)
            ? triggerWorld.x - rootWorld.x
            : 0f;
        float top = !float.IsNaN(triggerWorld.yMax) && !float.IsNaN(rootWorld.y)
            ? triggerWorld.yMax - rootWorld.y
            : 17f;

        if (!float.IsNaN(rootWorld.height) && rootWorld.height > 1f && top + estHeight > rootWorld.height)
        {
            float flippedTop = (triggerWorld.y - rootWorld.y) - estHeight;
            if (flippedTop >= 0f)
                top = flippedTop;
        }

        if (!float.IsNaN(rootWorld.width) && rootWorld.width > 1f)
        {
            if (left + popupWidth > rootWorld.width)
                left = rootWorld.width - popupWidth;
            if (left < 0f)
                left = 0f;
        }
        if (top < 0f)
            top = 0f;

        _popup.style.left = left;
        _popup.style.top = top;
        _popup.style.width = popupWidth;
    }
}
