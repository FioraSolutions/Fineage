using System.Collections.Generic;
using System.Globalization;
using System.IO;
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

        Texture2D listBack = Resources.Load<Texture2D>(ServerSelectCatalog.ListBackTexturePath);
        Assert.IsNotNull(listBack, ServerSelectCatalog.ListBackTexturePath);

        Texture2D infoBack = Resources.Load<Texture2D>(ServerSelectCatalog.InfoBackTexturePath);
        Assert.IsNotNull(infoBack, ServerSelectCatalog.InfoBackTexturePath);
        Assert.AreEqual((int)ServerSelectCatalog.InfoPanelWidthPx, infoBack.width, "Info panel back width (1:1, no stretch)");
        Assert.AreEqual((int)ServerSelectCatalog.InfoPanelHeightPx, infoBack.height, "Info panel back height (1:1, no stretch)");

        AssertCssContains(
            uss,
            ".il-native-server-select-info",
            "background-image: resource('Data/UI/Windows/MISC_DF_SERVERINFO_BACK')");
        AssertCssBackgroundSize(
            uss,
            ".il-native-server-select-info",
            ServerSelectCatalog.InfoPanelWidthPx,
            ServerSelectCatalog.InfoPanelHeightPx);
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