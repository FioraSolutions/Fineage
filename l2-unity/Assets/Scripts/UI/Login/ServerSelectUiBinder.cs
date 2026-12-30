using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Binds <see cref="ServerSelectListPresentation"/> onto native Server Select UXML (#3037).</summary>
public static class ServerSelectUiBinder
{
    static bool _loggedMissingListBackdrop;
    static bool _loggedMissingInfoPanel;

    public static void ApplyChromeLabels(VisualElement windowRoot)
    {
        if (windowRoot == null)
            return;

        Texture2D listBack = Resources.Load<Texture2D>(ServerSelectCatalog.ListBackTexturePath);
        if (listBack == null)
        {
            if (!_loggedMissingListBackdrop)
            {
                _loggedMissingListBackdrop = true;
                Debug.LogError("[ServerSelect] Missing list backdrop texture: " + ServerSelectCatalog.ListBackTexturePath);
            }
        }

        Texture2D infoBack = Resources.Load<Texture2D>(ServerSelectCatalog.InfoBackTexturePath);
        if (infoBack == null)
        {
            if (!_loggedMissingInfoPanel)
            {
                _loggedMissingInfoPanel = true;
                Debug.LogError("[ServerSelect] Missing info panel texture: " + ServerSelectCatalog.InfoBackTexturePath);
            }
        }
        else
        {
            VisualElement infoPanel = windowRoot.Q("InfoPanel");
            if (infoPanel != null)
                infoPanel.style.backgroundImage = new StyleBackground(infoBack);
        }

        Label listTitle = windowRoot.Q<Label>("ListTitle");
        if (listTitle != null)
            listTitle.text = ServerSelectCatalog.TitleFallback;

        Label infoTitle = windowRoot.Q<Label>("InfoTitle");
        if (infoTitle != null)
            infoTitle.text = ServerSelectCatalog.InfoTitleFallback;

        SetButtonCaption(windowRoot, "QualityButton", ServerSelectCatalog.QualityFallback);
        SetButtonCaption(windowRoot, "ConfirmButton", ServerSelectCatalog.OkFallback);
        SetButtonCaption(windowRoot, "CancelButton", ServerSelectCatalog.CancelFallback);

        VisualElement header = windowRoot.Q("ColumnHeader");
        if (header == null || ServerSelectCatalog.Columns.Length < 4)
            return;

        SetHeaderText(header, "ColName", ServerSelectCatalog.Columns[0].Header);
        SetHeaderText(header, "ColTraffic", ServerSelectCatalog.Columns[1].Header);
        SetHeaderText(header, "ColPing", ServerSelectCatalog.Columns[2].Header);
        SetHeaderText(header, "ColType", ServerSelectCatalog.Columns[3].Header);
    }

    public static List<VisualElement> BindRows(
        VisualElement listContainer,
        VisualTreeAsset rowTemplate,
        ServerSelectListPresentation presentation,
        System.Action<int> onRowSelected)
    {
        var rowElements = new List<VisualElement>();
        if (listContainer == null || rowTemplate == null || presentation == null)
            return rowElements;

        listContainer.Clear();

        for (int i = 0; i < presentation.Rows.Count; i++)
        {
            ServerSelectRowPresentation row = presentation.Rows[i];
            TemplateContainer rowRoot = rowTemplate.Instantiate();
            VisualElement rowEle = rowRoot.Q("ServerRow") ?? rowRoot;

            Label name = rowEle.Q<Label>("ServerName");
            Label traffic = rowEle.Q<Label>("Traffic");
            Label ping = rowEle.Q<Label>("Ping");
            Label type = rowEle.Q<Label>("Type");

            if (name != null)
                name.text = row.Name;
            if (traffic != null)
            {
                traffic.text = row.TrafficLabel;
                ApplyTone(traffic, row.TrafficToneClass);
            }

            if (ping != null)
            {
                ping.text = row.PingLabel;
                ApplyTone(ping, row.PingToneClass);
            }

            if (type != null)
                type.text = row.TypeLabel;

            rowEle.RemoveFromClassList("odd");
            rowEle.RemoveFromClassList("selected");
            if (row.OddStriped)
                rowEle.AddToClassList("odd");

            if (row.Selectable)
            {
                int capturedIndex = i;
                rowEle.RegisterCallback<ClickEvent>(_ => onRowSelected?.Invoke(capturedIndex));
                rowEle.AddManipulator(new SlotClickSoundManipulator(rowEle));
            }
            else
                rowEle.AddToClassList("il-native-server-select-row-offline");

            listContainer.Add(rowRoot);
            rowElements.Add(rowEle);
        }

        SelectRowByServerId(rowElements, presentation, presentation.LastServerId);
        return rowElements;
    }

    public static void SelectRowIndex(IReadOnlyList<VisualElement> rowElements, int rowIndex)
    {
        if (rowElements == null)
            return;
        for (int i = 0; i < rowElements.Count; i++)
            rowElements[i]?.RemoveFromClassList("selected");
        if (rowIndex >= 0 && rowIndex < rowElements.Count)
            rowElements[rowIndex]?.AddToClassList("selected");
    }

    static void SelectRowByServerId(
        IReadOnlyList<VisualElement> rowElements,
        ServerSelectListPresentation presentation,
        int serverId)
    {
        if (presentation == null || rowElements == null)
            return;
        int rowIndex = -1;
        for (int i = 0; i < presentation.Rows.Count; i++)
        {
            if (presentation.Rows[i].ServerId == serverId)
            {
                rowIndex = i;
                break;
            }
        }

        if (rowIndex < 0 && presentation.Rows.Count > 0)
            rowIndex = 0;

        SelectRowIndex(rowElements, rowIndex);
    }

    static void SetHeaderText(VisualElement header, string childName, string text)
    {
        Label label = header.Q<Label>(childName);
        if (label != null)
            label.text = text;
    }

    static void SetButtonCaption(VisualElement root, string buttonName, string caption)
    {
        Button button = root.Q<Button>(buttonName);
        if (button == null)
            return;
        Label label = button.Q<Label>("ButtonLabel");
        if (label != null)
            label.text = caption;
    }

    public static void UpdatePingLabel(VisualElement rowEle, string pingLabel, string pingToneClass)
    {
        if (rowEle == null)
            return;
        Label ping = rowEle.Q<Label>("Ping");
        if (ping == null)
            return;
        ping.text = pingLabel;
        ApplyTone(ping, pingToneClass);
    }

    static void ApplyTone(Label label, string toneClass)
    {
        label.RemoveFromClassList("light");
        label.RemoveFromClassList("normal");
        label.RemoveFromClassList("heavy");
        label.RemoveFromClassList("full");
        label.RemoveFromClassList("down");
        label.RemoveFromClassList("unknown");
        if (!string.IsNullOrEmpty(toneClass))
            label.AddToClassList(toneClass);
    }
}