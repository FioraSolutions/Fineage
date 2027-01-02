using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static L2Slot;
using VContainer;

public partial class RecipeBookWindow : L2PopupWindow
{

    private VisualTreeAsset _tabTemplate;
    private VisualTreeAsset _tabHeaderTemplate;
    private VisualElement _inventoryTabView;
    private Label _sizelabel;
    private static RecipeBookWindow _instance;
    private RecipeBookItemListDto _packet;
    [Obsolete("Use [Inject] / PacketServices instead")]
    public static RecipeBookWindow Instance { get { return _instance; } }
    private ICreatorTradeTab _creatorWindow;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            _creatorWindow = new CreatorTradingWindows();
            WireCraftPacketServices();
        }
        else
        {
            Destroy(this);
        }
    }

    private void Start()
    {
        WireCraftPacketServices();
    }

    private void WireCraftPacketServices()
    {
        CraftPacketServices.Bind(recipeBook: this);
    }

    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset(RecipeBookWindowCatalog.UxmlResource);
        _creatorWindow.LoadAsset(LoadAsset);
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);

        _creatorWindow.InitTradeTabs(new string[] { "ALL" });
        _creatorWindow.CreateTradeTabs(GetElementById("InventoryTabView") , SlotType.Recipe , true);

        _sizelabel = (Label)GetElementById("sizeLabel");
        Button trashBtn = (Button)GetElementById("TrashBtn");
        trashBtn.AddManipulator(new ButtonClickSoundManipulator(trashBtn));
        var trashTooltip = new TooltipManipulator(trashBtn, string.Empty);
        trashBtn.AddManipulator(trashTooltip);
        RegisterRecipeBookTrashTooltip(trashTooltip);
        L2Slot trashSlot = new L2Slot(trashBtn, 100, SlotType.Trash);

        OnCenterScreen(_root);

        yield return new WaitForEndOfFrame();
    }

    public void AddData(RecipeBookItemListDto packet)
    {
        if(packet.ListRecipes != null)
        {

            if (_packet != null) _creatorWindow.ClearSlots(_packet.ListItemInstance);

            _packet = packet;
            _creatorWindow.AddData(packet.ListItemInstance);
            UpdateSizeLabel(_sizelabel, packet);
        }
    }


    public void EventDoubleClick(VisualElement slotElement)
    {
        string[] ids = ToolTipsUtils.GetUniquePosition(slotElement);
        int position = Int32.Parse(ids[0]);
        int type = Int32.Parse(ids[1]);
        SlotType slot = ToolTipsUtils.DetectedClickPanel(type);

        if(SlotType.Recipe == slot)
        {
            int recipeId = GetRecipeIdByPosition(position);
            SendRequestOpenCraftWindow(recipeId);
        }
    }


    private void SendRequestOpenCraftWindow(int recipeId)
    {
        NetCraftLocalPreview.OpenForRecipe(recipeId);
    }

    private void UpdateSizeLabel(Label sizeLabel, RecipeBookItemListDto packet)
    {
        if (sizeLabel == null || packet == null)
            return;

        int count = packet.ListItemInstance.Count;
        int max = packet.MaxBookSlots;
        sizeLabel.text = max > 0 ? "(" + count + "/" + max + ")" : "(" + count + "/?)";
    }

    public int GetRecipeIdByPosition(int position)
    {
        return _packet.ListRecipes.FirstOrDefault(x => x.GetPosition() == position + 1)?.GetIDMK() ?? 0;
    }


    public ItemInstance GetRecipeInstanceByPosition(int position)
    {
        return   _packet.ListRecipes.FirstOrDefault(x => x.GetPosition() == position + 1)?.GetRecipeItemInstance();
    }
}
