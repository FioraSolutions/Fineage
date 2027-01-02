using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class ServerSelectNativeUiEditModeTests
{
    [Test]
    public void Uxml_loads_and_uses_il_native_server_select_primitives()
    {
        VisualTreeAsset windowAsset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/ServerSelectWindow");
        VisualTreeAsset rowAsset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/ServerSelectRow");
        Assert.IsNotNull(windowAsset, "ServerSelectWindow.uxml");
        Assert.IsNotNull(rowAsset, "ServerSelectRow.uxml");

        TemplateContainer tree = windowAsset.Instantiate();
        VisualElement root = tree.Q("NCLoginServerWnd");
        Assert.IsNotNull(root, "NCLoginServerWnd");
        Assert.IsTrue(root.ClassListContains("il-native-server-select-window"));
        Assert.IsNotNull(root.Q("ListChromeBack"));
        Assert.IsNotNull(root.Q("InfoBack"));
        Assert.IsNotNull(root.Q("ListBody"));
        Assert.IsNotNull(root.Q("ServerContainer"));
        Button confirm = root.Q<Button>("ConfirmButton");
        Assert.IsNotNull(confirm);
        Assert.IsTrue(confirm.ClassListContains("il-native-btn-sm"));
    }

    [Test]
    public void Uss_matches_catalog_window_and_column_widths()
    {
        string uss = File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Data/UI/_Elements/L2StyleSheet.uss"));
        AssertCssPx(uss, ".il-native-server-select-window", "width", ServerSelectCatalog.WindowWidthPx);
        AssertCssPx(uss, ".il-native-server-select-window", "height", ServerSelectCatalog.WindowHeightPx);
        AssertCssPx(uss, ".il-native-server-select-col-name", "width", ServerSelectCatalog.Columns[0].WidthPx);
        AssertCssPx(uss, ".il-native-server-select-col-traffic", "width", ServerSelectCatalog.Columns[1].WidthPx);
        AssertCssPx(uss, ".il-native-server-select-col-ping", "width", ServerSelectCatalog.Columns[2].WidthPx);
        AssertCssPx(uss, ".il-native-server-select-col-type", "width", ServerSelectCatalog.Columns[3].WidthPx);
        float columnSum = 0f;
        foreach (ServerSelectCatalog.Column column in ServerSelectCatalog.Columns)
            columnSum += column.WidthPx;
        Assert.AreEqual(ServerSelectCatalog.ChromeInnerContentWidthPx, columnSum, 0.01f, "column widths");

        AssertCssContains(
            uss,
            ".il-native-server-select-chrome-back",
            "background-image: resource('Data/UI/Windows/MISC_DF_SERVERSELECT_BACK')");
        AssertCssPx(uss, ".il-native-server-select-chrome-back", "width", ServerSelectCatalog.ChromeWidthPx);
        AssertCssPx(uss, ".il-native-server-select-chrome-back", "height", ServerSelectCatalog.ChromeHeightPx);

        Texture2D listBack = Resources.Load<Texture2D>(ServerSelectCatalog.ListBackTexturePath);
        Assert.IsNotNull(listBack, ServerSelectCatalog.ListBackTexturePath);

        Texture2D infoBack = Resources.Load<Texture2D>(ServerSelectCatalog.InfoBackTexturePath);
        Assert.IsNotNull(infoBack, ServerSelectCatalog.InfoBackTexturePath);
        Assert.AreEqual((int)ServerSelectCatalog.InfoPanelWidthPx, infoBack.width, "Info panel back width (1:1, no stretch)");
        Assert.AreEqual((int)ServerSelectCatalog.InfoPanelHeightPx, infoBack.height, "Info panel back height (1:1, no stretch)");

        AssertCssContains(
            uss,
            ".il-native-server-select-info-back",
            "background-image: resource('Data/UI/Windows/MISC_DF_SERVERINFO_BACK')");
        AssertCssBackgroundSize(
            uss,
            ".il-native-server-select-info-back",
            ServerSelectCatalog.InfoPanelWidthPx,
            ServerSelectCatalog.InfoPanelHeightPx);
        AssertCssPx(uss, ".il-native-server-select-list-body", "left", ServerSelectCatalog.ChromeInnerHorizontalInsetPx);
    }

    [Test]
    public void Layout_selected_server_row_stays_inside_chrome_inner_bounds()
    {
        VisualElement shell = BuildLaidOutServerSelectShell();
        try
        {
            VisualElement listChrome = shell.Q("ListChrome");
            VisualElement listBody = shell.Q("ListBody");
            Assert.IsNotNull(listChrome);
            Assert.IsNotNull(listBody);

            VisualTreeAsset rowAsset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/ServerSelectRow");
            var servers = new List<GameServerEntryNet>();
            for (int i = 0; i < 12; i++)
            {
                servers.Add(new GameServerEntryNet
                {
                    ServerId = i + 1,
                    Name = i == 0 ? "Fineage" : "Server " + (i + 1),
                    Status = "online",
                    Traffic = i == 0 ? "unknown" : "good",
                    Type = "normal",
                });
            }

            var list = new ServerListMsg { LastServerId = 1, Servers = servers.ToArray() };
            ServerSelectListPresentation model = ServerSelectNetBinding.FromServerList(
                list,
                new Dictionary<int, int> { { 1, 1 } });
            VisualElement container = shell.Q("ServerContainer");
            List<VisualElement> rows = ServerSelectUiBinder.BindRows(container, rowAsset, model, _ => { });
            Assert.Greater(rows.Count, 0);
            rows[0].AddToClassList("selected");
            ForceLayout(shell);

            Rect chromeRect = listChrome.worldBound;
            Rect innerLeft = listBody.worldBound;
            float innerRight = chromeRect.xMax - ServerSelectCatalog.ChromeInnerHorizontalInsetPx;
            const float tolerance = 0.75f;
            foreach (VisualElement row in rows)
            {
                Rect rowRect = row.worldBound;
                Assert.GreaterOrEqual(rowRect.xMin, innerLeft.xMin - tolerance, "row left inset");
                Assert.LessOrEqual(rowRect.xMax, innerRight + tolerance, "row must not pass chrome inner right edge");
            }

            Label typeCell = rows[0].Q<Label>("Type");
            Assert.IsNotNull(typeCell);
            Assert.LessOrEqual(typeCell.worldBound.xMax, innerRight + tolerance, "Type column overflow");
        }
        finally
        {
            TearDownMeasureHost(shell);
        }
    }

    [Test]
    public void Net_binding_without_ping_sample_shows_dash_never_zero_ms()
    {
        var list = new ServerListMsg
        {
            Servers = new[]
            {
                new GameServerEntryNet
                {
                    ServerId = 1,
                    Name = "NoPingYet",
                    Status = "online",
                    Traffic = "good",
                    Type = "normal",
                },
            },
        };

        const string dash = ServerSelectPresentation.PingUnavailableLabel;
        ServerSelectListPresentation withoutSamples = ServerSelectNetBinding.FromServerList(
            list,
            new Dictionary<int, int>());
        Assert.AreEqual(dash, withoutSamples.Rows[0].PingLabel);
        Assert.AreNotEqual("0 ms", withoutSamples.Rows[0].PingLabel);

        ServerSelectListPresentation zeroSample = ServerSelectNetBinding.FromServerList(
            list,
            new Dictionary<int, int> { { 1, 0 } });
        Assert.AreEqual(dash, zeroSample.Rows[0].PingLabel);
        Assert.AreNotEqual("0 ms", zeroSample.Rows[0].PingLabel);
    }

    [Test]
    public void Net_binding_formats_stub_ping_for_online_rows_only()
    {
        var list = new ServerListMsg
        {
            LastServerId = 10,
            Servers = new[]
            {
                new GameServerEntryNet
                {
                    ServerId = 10,
                    Name = "Alpha",
                    Status = "online",
                    Traffic = "busy",
                    Type = "normal",
                },
                new GameServerEntryNet
                {
                    ServerId = 11,
                    Name = "Bravo",
                    Status = "offline",
                    Traffic = "unknown",
                    Type = "normal",
                },
            },
        };

        ServerSelectListPresentation ui = ServerSelectNetBinding.FromServerList(
            list,
            new Dictionary<int, int> { { 10, 85 } });

        Assert.AreEqual(2, ui.Rows.Count);
        Assert.AreEqual("85 ms", ui.Rows[0].PingLabel);
        Assert.AreEqual("light", ui.Rows[0].PingToneClass);
        Assert.AreEqual(ServerSelectPresentation.PingUnavailableLabel, ui.Rows[1].PingLabel);
        Assert.IsFalse(ui.Rows[1].Selectable);
        Assert.AreEqual("Busy", ui.Rows[0].TrafficLabel);
    }

    [Test]
    public void Binder_renders_stub_net_rows_with_ping_column()
    {
        VisualTreeAsset rowAsset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/ServerSelectRow");
        var container = new VisualElement();
        var list = new ServerListMsg
        {
            LastServerId = 1,
            Servers = new[]
            {
                new GameServerEntryNet
                {
                    ServerId = 1,
                    Name = "Preview",
                    Status = "online",
                    Traffic = "good",
                    Type = "normal",
                },
            },
        };

        ServerSelectListPresentation model = ServerSelectNetBinding.FromServerList(
            list,
            new Dictionary<int, int> { { 1, 120 } });

        List<VisualElement> rows = ServerSelectUiBinder.BindRows(container, rowAsset, model, _ => { });
        Assert.AreEqual(1, rows.Count);
        Assert.AreEqual("120 ms", rows[0].Q<Label>("Ping").text);
        Assert.AreEqual("Preview", rows[0].Q<Label>("ServerName").text);
    }

    [Test]
    public void Uxml_server_select_buttons_match_dialog_native_pattern()
    {
        VisualElement shell = BuildLaidOutServerSelectShell();
        try
        {
            foreach (string name in new[] { "QualityButton", "ConfirmButton", "CancelButton" })
            {
                Button button = shell.Q<Button>(name);
                Assert.IsNotNull(button, name);
                Assert.IsTrue(button.ClassListContains("il-native-btn-sm"), name + " must use il-native-btn-sm");
                Assert.IsFalse(button.ClassListContains("l2-button"), name + " must not use legacy l2-button");
                Label label = button.Q<Label>("ButtonLabel");
                Assert.IsNotNull(label, name + " ButtonLabel");
                Assert.IsTrue(label.ClassListContains("il-native-btn-label"));
                Assert.IsFalse(label.ClassListContains("button-label"));
            }
        }
        finally
        {
            TearDownMeasureHost(shell);
        }
    }

    [Test]
    public void Uxml_declares_info_message_label()
    {
        VisualElement shell = BuildLaidOutServerSelectShell();
        try
        {
            Assert.IsNotNull(shell.Q<Label>("InfoMessage"));
            Assert.IsNotNull(shell.Q<Label>("InfoTitle"));
        }
        finally
        {
            TearDownMeasureHost(shell);
        }
    }

    [Test]
    public void Uss_button_positions_match_catalog()
    {
        string uss = ReadStyleSheetText();
        AssertCssPx(uss, ".il-native-server-select-btn-quality", "left", ServerSelectCatalog.QualityButtonLeftPx);
        AssertCssPx(uss, ".il-native-server-select-btn-confirm", "left", ServerSelectCatalog.ConfirmButtonLeftPx);
        AssertCssPx(uss, ".il-native-server-select-btn-cancel", "left", ServerSelectCatalog.CancelButtonLeftPx);
        AssertCssPx(uss, ".il-native-server-select-buttons", "top", ServerSelectCatalog.ButtonBarTopPx);
        AssertCssPx(uss, ".il-native-server-select-list-title", "height", ServerSelectCatalog.ChromeTitleBandHeightPx);
        AssertCssContains(uss, ".il-native-server-select-info-message", "white-space: normal");
    }

    [Test]
    public void Layout_list_title_visible_without_overlapping_headers_or_rows()
    {
        VisualElement shell = BuildLaidOutServerSelectShell();
        try
        {
            Label listTitle = shell.Q<Label>("ListTitle");
            VisualElement listChrome = shell.Q("ListChrome");
            VisualElement columnHeader = shell.Q("ColumnHeader");
            VisualElement serverScroll = shell.Q("ServerScroll");
            Assert.IsNotNull(listTitle);
            Assert.IsNotNull(listChrome);
            Assert.AreSame(listChrome, listTitle.parent, "ListTitle must live inside ListChrome");
            Assert.IsNotNull(shell.Q("ListChromeBack"), "native chrome back plate");
            Assert.IsNotNull(shell.Q("InfoBack"), "native info back plate");
            Assert.AreEqual(PickingMode.Ignore, listTitle.pickingMode);

            VisualTreeAsset rowAsset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/ServerSelectRow");
            var list = new ServerListMsg
            {
                LastServerId = 1,
                Servers = new[]
                {
                    new GameServerEntryNet
                    {
                        ServerId = 1,
                        Name = "Alpha",
                        Status = "online",
                        Traffic = "good",
                        Type = "normal",
                    },
                },
            };
            ServerSelectListPresentation model = ServerSelectNetBinding.FromServerList(list, new Dictionary<int, int> { { 1, 42 } });
            VisualElement container = shell.Q("ServerContainer");
            ServerSelectUiBinder.BindRows(container, rowAsset, model, _ => { });
            ForceLayout(shell);

            Rect titleRect = listTitle.worldBound;
            Rect headerRect = columnHeader.worldBound;
            Rect scrollRect = serverScroll.worldBound;
            Assert.Greater(titleRect.width, 1f, "ListTitle width");
            Assert.Greater(titleRect.height, 1f, "ListTitle height");
            Assert.IsFalse(RectsOverlap(titleRect, headerRect), "ListTitle must not overlap column headers");
            Assert.IsFalse(RectsOverlap(titleRect, scrollRect), "ListTitle must not overlap server list");
            Assert.LessOrEqual(titleRect.yMax, headerRect.yMin + 0.5f, "ListTitle must sit above column header band");
        }
        finally
        {
            TearDownMeasureHost(shell);
        }
    }

    [Test]
    public void Layout_button_captions_centered_on_button_face()
    {
        VisualElement shell = BuildLaidOutServerSelectShell();
        try
        {
            foreach (string name in new[] { "QualityButton", "ConfirmButton", "CancelButton" })
            {
                Button button = shell.Q<Button>(name);
                Label label = button.Q<Label>("ButtonLabel");
                AssertCenteredWithinOnePx(button.worldBound, label.worldBound, name);
            }
        }
        finally
        {
            TearDownMeasureHost(shell);
        }
    }

    [Test]
    public void ClearNetStatusMessage_keeps_info_title_and_clears_info_message()
    {
        VisualElement shell = BuildLaidOutServerSelectShell();
        GameObject host = null;
        try
        {
            ServerSelectUiBinder.ApplyChromeLabels(shell);
            Label infoTitle = shell.Q<Label>("InfoTitle");
            Label infoMessage = shell.Q<Label>("InfoMessage");
            host = new GameObject("ServerSelectNativeUiEditModeTests");
            ServerSelectWindow window = host.AddComponent<ServerSelectWindow>();
            SetPrivate(window, "_netStatusLabel", infoMessage);

            window.ShowNetStatusMessage("Login connection lost.");
            Assert.AreEqual(L10n.Get(ServerSelectCatalog.InfoTitleKey), infoTitle.text);
            Assert.AreEqual("Login connection lost.", infoMessage.text);

            window.ClearNetStatusMessage();
            Assert.AreEqual(L10n.Get(ServerSelectCatalog.InfoTitleKey), infoTitle.text);
            Assert.AreEqual(string.Empty, infoMessage.text);
        }
        finally
        {
            if (host != null)
                Object.DestroyImmediate(host);
            TearDownMeasureHost(shell);
        }
    }

    static IPanel s_measurePanel;
    static PanelSettings s_measureOwner;

    static VisualElement BuildLaidOutServerSelectShell()
    {
        StyleSheet sheet = Resources.Load<StyleSheet>("Data/UI/_Elements/L2StyleSheet");
        Assert.IsNotNull(sheet, "L2StyleSheet.uss");
        VisualTreeAsset windowAsset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/ServerSelectWindow");
        Assert.IsNotNull(windowAsset, "ServerSelectWindow.uxml");

        TemplateContainer tree = windowAsset.Instantiate();
        VisualElement shell = tree.Q("NCLoginServerWnd");
        Assert.IsNotNull(shell, "NCLoginServerWnd");
        tree.style.position = Position.Absolute;
        tree.style.left = 0;
        tree.style.top = 0;
        tree.styleSheets.Add(sheet);

        DisposeMeasurePanel();
        System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        Assert.IsNotNull(panelType, "UI Toolkit Panel type not found");
        MethodInfo createEditorPanel = panelType.GetMethod(
            "CreateEditorPanel",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(createEditorPanel, "Panel.CreateEditorPanel");
        s_measureOwner = ScriptableObject.CreateInstance<PanelSettings>();
        s_measurePanel = (IPanel)createEditorPanel.Invoke(null, new object[] { s_measureOwner });
        VisualElement panelRoot = s_measurePanel.visualTree;
        panelRoot.style.width = 640;
        panelRoot.style.height = 720;
        panelRoot.styleSheets.Add(sheet);
        panelRoot.Add(tree);
        ForceLayout(shell);
        return shell;
    }

    static void TearDownMeasureHost(VisualElement shell)
    {
        shell?.parent?.RemoveFromHierarchy();
        DisposeMeasurePanel();
    }

    static void DisposeMeasurePanel()
    {
        (s_measurePanel as System.IDisposable)?.Dispose();
        s_measurePanel = null;
        if (s_measureOwner != null)
        {
            Object.DestroyImmediate(s_measureOwner);
            s_measureOwner = null;
        }
    }

    static void ForceLayout(VisualElement root)
    {
        IPanel panel = root.panel;
        Assert.IsNotNull(panel, "element must be attached to a panel for layout");
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo applyStyles = panel.GetType().GetMethod("ApplyStyles", flags);
        MethodInfo validateLayout = panel.GetType().GetMethod("ValidateLayout", flags);
        Assert.IsNotNull(applyStyles, "ApplyStyles");
        Assert.IsNotNull(validateLayout, "ValidateLayout");
        applyStyles.Invoke(panel, null);
        validateLayout.Invoke(panel, null);
    }

    static bool RectsOverlap(Rect a, Rect b, float tolerance = 0.5f)
    {
        return a.xMax > b.xMin + tolerance
            && b.xMax > a.xMin + tolerance
            && a.yMax > b.yMin + tolerance
            && b.yMax > a.yMin + tolerance;
    }

    static void AssertCenteredWithinOnePx(Rect buttonRect, Rect labelRect, string who)
    {
        Assert.Greater(buttonRect.width, 1f, who + " button width");
        Assert.Greater(labelRect.width, 1f, who + " label width");
        Vector2 buttonCenter = buttonRect.center;
        Vector2 labelCenter = labelRect.center;
        Assert.AreEqual(buttonCenter.x, labelCenter.x, 1f, who + " caption horizontal center");
        Assert.AreEqual(buttonCenter.y, labelCenter.y, 1f, who + " caption vertical center");
    }

    static string ReadStyleSheetText() =>
        File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Data/UI/_Elements/L2StyleSheet.uss"));

    static void SetPrivate(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "field " + name + " on " + target.GetType().Name);
        field.SetValue(target, value);
    }

    static void AssertCssPx(string uss, string selector, string property, float expectedPx)
    {
        Match block = Regex.Match(
            uss,
            Regex.Escape(selector) + @"\s*\{([^}]*)\}",
            RegexOptions.Singleline);
        Assert.IsTrue(block.Success, "Missing USS rule for " + selector);

        Match prop = Regex.Match(
            block.Groups[1].Value,
            @"(?:^|[\s;])" + Regex.Escape(property) + @"\s*:\s*([0-9.]+)px\s*;");
        Assert.IsTrue(prop.Success, "Missing " + property + " in " + selector);

        float actual = float.Parse(prop.Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.AreEqual(expectedPx, actual, 0.01f, selector + " " + property);
    }

    static void AssertCssContains(string uss, string selector, string snippet)
    {
        Match block = Regex.Match(
            uss,
            Regex.Escape(selector) + @"\s*\{([^}]*)\}",
            RegexOptions.Singleline);
        Assert.IsTrue(block.Success, "Missing USS rule for " + selector);
        StringAssert.Contains(snippet, block.Groups[1].Value.Replace("\r\n", "\n"));
    }

    static void AssertCssBackgroundSize(string uss, string selector, float widthPx, float heightPx)
    {
        Match block = Regex.Match(
            uss,
            Regex.Escape(selector) + @"\s*\{([^}]*)\}",
            RegexOptions.Singleline);
        Assert.IsTrue(block.Success, "Missing USS rule for " + selector);

        string expected = string.Format(
            CultureInfo.InvariantCulture,
            "background-size: {0}px {1}px",
            widthPx,
            heightPx);
        StringAssert.Contains(expected, block.Groups[1].Value.Replace("\r\n", "\n"));
    }
}