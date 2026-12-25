using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// NCComboBox of NCLobbyWnd_CharInfo (nwindow.dll ctor 0x1017C0D7: rect (46,13) 138x17, drop button on the right).
/// Shows the selected character name; the drop button opens the roster list, picking a row selects that character.
/// Same surface the char-select window used from ArrowInputManipulator: Index, UpdateValues, SelectIndex, ClearInput.
/// </summary>
public sealed class LobbyCharacterCombo
{
    private readonly VisualElement _root;
    private readonly Label _text;
    private readonly VisualElement _button;
    private readonly VisualElement _list;
    private readonly VisualElement _panel;
    private readonly Action<int, string> _onSelected;
    private string[] _values = Array.Empty<string>();
    private int _index = -1;
    private VisualElement _outsidePointerTree;

    public LobbyCharacterCombo(VisualElement root, Action<int, string> onSelected)
    {
        _root = root ?? throw new ArgumentNullException(nameof(root));
        _onSelected = onSelected;
        _text = root.Q<Label>("CharNameText");
        _button = root.Q<VisualElement>("CharComboButton");
        // The popup lives as the last child of the panel so it paints above every row and bar.
        VisualElement panel = root;
        while (panel != null && panel.name != "CharSelectDetailWindow")
            panel = panel.parent;
        _panel = panel ?? root;
        _list = _panel.Q<VisualElement>("CharComboList");
        if (_text == null || _button == null || _list == null)
        {
            UnityEngine.Debug.LogError("[CharSelect] CharSelectDetailWindow is missing CharNameText, CharComboButton or CharComboList.");
            return;
        }

        _button.RegisterCallback<ClickEvent>(evt =>
        {
            Toggle();
            evt.StopPropagation();
        });
        _text.RegisterCallback<ClickEvent>(evt =>
        {
            Toggle();
            evt.StopPropagation();
        });
        _text.pickingMode = PickingMode.Position;

        // A click anywhere else closes the open list, like NCComboBox::ReleaseFocus.
        // The combo may be built after the tree is already on a panel, so attach now when possible;
        // AttachToPanelEvent covers later (re)attachments. The handler lives on the panel root, which is
        // already gone from root.panel during DetachFromPanelEvent, so remember the tree we registered on.
        if (root.panel != null)
            RegisterOutsidePointerDown(root.panel.visualTree);
        root.RegisterCallback<AttachToPanelEvent>(evt => RegisterOutsidePointerDown(evt.destinationPanel?.visualTree));
        root.RegisterCallback<DetachFromPanelEvent>(_ => UnregisterOutsidePointerDown());
    }

    public int Index { get { return _index; } }

    public void UpdateValues(string[] newVals)
    {
        _values = newVals ?? Array.Empty<string>();
        _index = -1;
        if (_text != null)
            _text.text = "";
        Close();
    }

    public void SelectIndex(int index)
    {
        if (index < 0 || index >= _values.Length)
            return;
        _index = index;
        if (_text != null)
            _text.text = _values[index];
        Close();
    }

    public void ClearInput()
    {
        _index = -1;
        if (_text != null)
            _text.text = "";
        Close();
    }

    void Toggle()
    {
        if (_list == null)
            return;
        if (_list.style.display == DisplayStyle.Flex)
            Close();
        else
            Open();
    }

    void Open()
    {
        if (_values.Length == 0)
            return;
        _list.Clear();
        for (int i = 0; i < _values.Length; i++)
        {
            int index = i;
            Label item = new Label(_values[i]);
            item.AddToClassList("cs-combo-item");
            item.RegisterCallback<ClickEvent>(evt =>
            {
                Close();
                if (index != _index)
                    _onSelected?.Invoke(index, _values[index]);
                evt.StopPropagation();
            });
            _list.Add(item);
        }
        PlaceListUnderCombo();
        _list.style.display = DisplayStyle.Flex;
        _list.BringToFront();
    }

    // Popup rect = combo rect in panel coordinates, directly below the combo box.
    void PlaceListUnderCombo()
    {
        Rect combo = _root.worldBound;
        Rect panel = _panel.worldBound;
        if (float.IsNaN(combo.width) || float.IsNaN(panel.width))
            return;
        _list.style.left = combo.xMin - panel.xMin - _panel.resolvedStyle.borderLeftWidth;
        _list.style.top = combo.yMax - panel.yMin - _panel.resolvedStyle.borderTopWidth;
        _list.style.width = combo.width;
    }

    void Close()
    {
        if (_list != null)
            _list.style.display = DisplayStyle.None;
    }

    void RegisterOutsidePointerDown(VisualElement panelTree)
    {
        if (panelTree == null || panelTree == _outsidePointerTree)
            return;
        UnregisterOutsidePointerDown();
        panelTree.RegisterCallback<PointerDownEvent>(OnOutsidePointerDown, TrickleDown.TrickleDown);
        _outsidePointerTree = panelTree;
    }

    void UnregisterOutsidePointerDown()
    {
        if (_outsidePointerTree == null)
            return;
        _outsidePointerTree.UnregisterCallback<PointerDownEvent>(OnOutsidePointerDown, TrickleDown.TrickleDown);
        _outsidePointerTree = null;
    }

    void OnOutsidePointerDown(PointerDownEvent evt)
    {
        if (_list == null || _list.style.display != DisplayStyle.Flex)
            return;
        VisualElement target = evt.target as VisualElement;
        if (target != null && (target == _root || _root.Contains(target) || target == _list || _list.Contains(target)))
            return;
        Close();
    }
}
