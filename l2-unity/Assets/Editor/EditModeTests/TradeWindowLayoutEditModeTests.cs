using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>TradeWnd</c> and the shared <c>DialogBox</c> request dialog: the extracted xdat trees plus the
/// controls the <c>.uc</c> scripts drive. A missing control or texture here means an exchanged item, the load
/// counter, the confirm button or the trade request itself cannot be drawn.
/// </summary>
/// <remarks>
/// These are layout/asset assertions only: the window classes live in Assembly-CSharp and this assembly cannot
/// reference them, so the behaviour (offer merge, weight delta, confirm fade) is exercised by the runtime build
/// and the playtest, and the retail geometry is pinned here.
/// </remarks>
public sealed class TradeWindowLayoutEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
    }

    [Test]
    public void TradeWnd_resolves_the_retail_rect()
    {
        bool ok = InterludeWindowLayout.TryWindowSize("TradeWnd", out float width, out float height);
        Assert.IsTrue(
            ok,
            "TradeWnd is missing from WindowLayouts.json (regenerate with tools/ui-extract/compile_window_layout.py)");
        Assert.AreEqual(256f, width);
        Assert.AreEqual(471f, height);

        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "TradeWnd"));
        // The xdat tree is the content host: when the window carries a title strip it is wrapped in
        // InterludeWindowBody, so the extracted root is the body, not a child named "TradeWnd".
        VisualElement root = host.Q(InterludeWindowTitleChrome.BodyName) ?? host;
        Assert.IsNotNull(root, "TradeWnd root");
        Assert.IsNotNull(root.Q("InventoryList"), "TradeWnd content under the title strip");
    }

    [Test]
    public void TradeWnd_plate_is_the_retail_trade_back_at_the_window_width()
    {
        AssertControl("TradeWnd", "BackTexture", 0f, 20f, 256f, 471f);
        Assert.IsTrue(InterludeWindowLayout.IsFullTextureStretch("TradeWnd", "BackTexture"),
            "Trade_Back is authored as a Stretch TextureCtrl, not a crop");

        Texture2D plate = Load("Data/UI/Trade/Interlude/Trade_Interlude_Trade_Back");
        Assert.AreEqual(256, plate.width, "Trade_Back is 256 px wide in the UTX");
    }

    [Test]
    public void TradeWnd_has_the_three_item_windows()
    {
        // InventoryList 6×4, MyList 6×3, OtherList 6×3: the retail 24 / 18 / 18 cells.
        AssertControl("TradeWnd", "InventoryList", 9f, 35f, 239f, 139f);
        AssertControl("TradeWnd", "MyList", 9f, 202f, 239f, 108f);
        AssertControl("TradeWnd", "OtherList", 9f, 329f, 239f, 108f);
    }

    [Test]
    public void TradeWnd_item_windows_stamp_cells_at_the_xdat_pitch()
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "TradeWnd"));

        AssertCellGrid(host, "InventoryList", 24);
        AssertCellGrid(host, "MyList", 18);
        AssertCellGrid(host, "OtherList", 18);
    }

    [Test]
    public void TradeWnd_cells_use_the_32px_icon_with_5px_x_and_3px_y_gaps()
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "TradeWnd"));

        VisualElement list = host.Q("InventoryList");
        Assert.IsNotNull(list, "InventoryList host");

        VisualElement cell0 = list.Q(InterludeItemGrid.CellName(0));
        VisualElement cell1 = list.Q(InterludeItemGrid.CellName(1));
        VisualElement cell6 = list.Q(InterludeItemGrid.CellName(6));
        Assert.IsNotNull(cell0, "il-cell-0");
        Assert.IsNotNull(cell1, "il-cell-1");
        Assert.IsNotNull(cell6, "il-cell-6");

        Assert.AreEqual(32f, cell0.style.width.value.value, 0.01f);
        Assert.AreEqual(32f, cell0.style.height.value.value, 0.01f);
        // 6 columns: cell 1 is one icon + gap to the right, cell 6 is one icon + gap down.
        Assert.AreEqual(37f, cell1.style.left.value.value, 0.01f, "column pitch is 32 + 5");
        Assert.AreEqual(35f, cell6.style.top.value.value, 0.01f, "row pitch is 32 + 3");
    }

    [Test]
    public void TradeWnd_move_button_and_weight_counter_sit_between_the_lists()
    {
        AssertControl("TradeWnd", "MoveButton", 140f, 181f, 15f, 15f);
        AssertControl("TradeWnd", "InvenWeight", 180f, 182f, 70f, 12f);
        Assert.IsNotNull(Load("Data/UI/Trade/Interlude/Trade_Interlude_DownButton"),
            "MoveButton face is the retail down arrow");
    }

    [Test]
    public void TradeWnd_names_and_buttons_match_the_retail_rects()
    {
        AssertControl("TradeWnd", "TradeNameTextConst", 11f, 184f, 100f, 19f);
        AssertControl("TradeWnd", "TargetName", 11f, 313f, 100f, 19f);
        AssertControl("TradeWnd", "OKButton", 51f, 442f, 76f, 23f);
        AssertControl("TradeWnd", "CancelButton", 131f, 442f, 76f, 23f);
    }

    [Test]
    public void TradeWnd_buttons_use_the_interlude_btn1_face()
    {
        // DialogBox.uc SetButtonName(1337, 1342) labels these two; the face itself is btn1_normal.
        Assert.IsNotNull(Load("Data/UI/Login/Interlude/btn1_normal"));
    }

    [Test]
    public void DialogBox_resolves_to_the_narrow_body_over_the_full_calculate_plate()
    {
        bool ok = InterludeWindowLayout.TryWindowSize("DialogBox", out float width, out float height);
        Assert.IsTrue(ok, "DialogBox is missing from WindowLayouts.json");
        Assert.AreEqual(434f, width, "the xdat window is 306 body + 128 number pad");
        Assert.AreEqual(128f, height);

        AssertControl("DialogBox", "DialogBody", 0f, 0f, 306f, 128f);
        AssertControl("DialogBox", "BackTexture", 0f, 0f, 434f, 128f);
        Assert.IsNotNull(Load("Data/UI/Dialog/Interlude/Dialog_Interlude_calculate12_back"));
    }

    [Test]
    public void DialogBox_places_the_message_progress_and_buttons()
    {
        AssertControl("DialogBox", "DialogText", 41f, 9f, 258f, 50f);
        // Progress is CENTER/CENTER in the 306×128 body: its own 222×6 centres on the body, not the origin.
        AssertControl("DialogBox", "DialogProgress", 42f, 61f, 222f, 6f);
        AssertControl("DialogBox", "OKButton", 75f, 100f, 76f, 23f);
        AssertControl("DialogBox", "CancelButton", 155f, 100f, 76f, 23f);
        AssertControl("DialogBox", "CenterOKButton", 115f, 100f, 76f, 23f);
    }

    [Test]
    public void DialogBox_progress_bar_uses_the_minibar_pair()
    {
        Assert.IsNotNull(Load("Data/UI/Dialog/Interlude/Dialog_Interlude_minibar_time1"),
            "the style 7 fill");
    }

    [Test]
    public void DialogBox_number_pad_is_the_retail_128px_block()
    {
        AssertControl("DialogBox", "NumberPad", 306f, 0f, 128f, 128f);
        AssertControl("DialogBox", "num1", 7f, 7f, 28f, 28f);
        // 3×3 digit block, 29 px pitch (28 + 1), then the bottom row under num7.
        AssertControl("DialogBox", "num9", 65f, 65f, 28f, 28f);
        AssertControl("DialogBox", "num0", 7f, 94f, 28f, 28f);
        AssertControl("DialogBox", "numAll", 36f, 94f, 57f, 28f);
        // numBS sits right of the block and stacks above numC; both are 28×57.
        AssertControl("DialogBox", "numBS", 94f, 7f, 28f, 57f);
        AssertControl("DialogBox", "numC", 94f, 65f, 28f, 57f);
        Assert.IsNotNull(Load("Data/UI/Dialog/Interlude/Dialog_Interlude_calculate1_back"));
        Assert.IsNotNull(Load("Data/UI/Dialog/Interlude/Dialog_Interlude_calculate1_all"));
    }

    [Test]
    public void Dialog_and_trade_hosts_carry_no_authored_children()
    {
        // The entire tree comes from WindowLayouts.json; an authored child would fight the placement pass.
        VisualElement trade = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(trade, "TradeWnd"));
        // TradeWnd has an xdat title, so the placement pass wraps the tree in InterludeWindowBody under the
        // FrameBack strip. Everything on the host besides that wrapper is chrome the title pass owns.
        VisualElement tradeBody = trade.Q(InterludeWindowTitleChrome.BodyName);
        Assert.IsNotNull(tradeBody, "TradeWnd must host the xdat tree under its title chrome");
        Assert.IsNotNull(tradeBody.Q("InventoryList"), "TradeWnd lists under the title strip");
        // The body carries the xdat root's direct children and nothing else: each one is stamped by the
        // placement pass (il-xdat), so an authored child would show up as an unstamped sibling.
        Assert.AreEqual(10, tradeBody.childCount, "TradeWnd body must carry exactly the xdat root children");
        for (int i = 0; i < tradeBody.childCount; i++)
        {
            VisualElement child = tradeBody[i];
            Assert.IsTrue(
                child.ClassListContains("il-xdat"),
                "TradeWnd body carries an authored child: " + child.name);
        }
        for (int i = 0; i < trade.childCount; i++)
        {
            VisualElement child = trade[i];
            Assert.IsTrue(
                child == tradeBody
                || child.name == InterludeWindowTitleChrome.TitleBarName
                || child.name == InterludeWindowTitleChrome.ChromeFillName
                || child.name == InterludeWindowTitleChrome.FooterFillName,
                "TradeWnd host carries an authored child: " + child.name);
        }

        // DialogBox has no xdat title, so it stays a bare xdat root on the host: the host itself is the root
        // and its three direct xdat children (BackTexture, DialogBody, NumberPad) hang under it.
        VisualElement dialog = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(dialog, "DialogBox"));
        Assert.IsNotNull(dialog.Q("DialogBody"), "DialogBox body");
        Assert.IsNotNull(dialog.Q("NumberPad"), "DialogBox number pad");
    }

    static void AssertCellGrid(VisualElement host, string listName, int expectedCells)
    {
        VisualElement list = host.Q(listName);
        Assert.IsNotNull(list, listName);

        int cells = 0;
        while (list.Q(InterludeItemGrid.CellName(cells)) != null)
            cells++;

        Assert.AreEqual(expectedCells, cells, listName + " cell count");
        Assert.IsNull(list.Q(InterludeItemGrid.CellName(expectedCells)),
            listName + " must stop at the authored rows × columns");
    }

    static void AssertControl(string window, string name, float left, float top, float width, float height)
    {
        bool ok = InterludeWindowLayout.TryControlRect(
            window, name, out float x, out float y, out float w, out float h);
        Assert.IsTrue(ok, window + "." + name + " is not in the extracted layout");
        Assert.AreEqual(left, x, 0.01f, window + "." + name + " left");
        Assert.AreEqual(top, y, 0.01f, window + "." + name + " top");
        Assert.AreEqual(width, w, 0.01f, window + "." + name + " width");
        Assert.AreEqual(height, h, 0.01f, window + "." + name + " height");
    }

    static Texture2D Load(string resourcePath)
    {
        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        Assert.IsNotNull(texture, "missing texture " + resourcePath);
        return texture;
    }
}
