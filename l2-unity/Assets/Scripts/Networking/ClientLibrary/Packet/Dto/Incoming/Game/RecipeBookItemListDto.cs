using System.Collections.Generic;

public class RecipeBookItemListDto : IWireDto
{
    private int _isDwarven;
    private int _maxMp;
    private int _maxBookSlots;
    private List<ItemInstance> _listItemInstance;
    private List<RecipeInstance> _listRecipes;

    // Getters
    public int IsDwarven => _isDwarven;
    /// <summary>Legacy retail wire field (max book slots on the tab, not MP).</summary>
    public int MaxMp => _maxMp;
    public int MaxBookSlots => _maxBookSlots > 0 ? _maxBookSlots : _maxMp;
    public List<RecipeInstance> ListRecipes => _listRecipes;
    public List<ItemInstance> ListItemInstance => _listItemInstance;

    public RecipeBookItemListDto()
    {
        _listItemInstance = new List<ItemInstance>();
        _listRecipes = new List<RecipeInstance>();
    }

    public void SetBookTab(int isDwarven, int maxBookSlots = 0)
    {
        _isDwarven = isDwarven;
        _maxBookSlots = maxBookSlots;
        _maxMp = maxBookSlots;
    }
    public void ReadFrom(PacketReader reader)
    {

        _isDwarven = reader.ReadI();
        _maxMp = reader.ReadI();
        int size = reader.ReadI();

        for(int i = 0; i < size; i++)
        {
            int recipeId = reader.ReadI();
            int position = reader.ReadI();

            RecipeData data = TablePacketServices.Recipes.GetRecipeData(recipeId);

            if(data != null)
            {
                var recipe = new RecipeInstance(data, position);
                _listItemInstance.Add(recipe.GetItemInstance());
                _listRecipes.Add(recipe);
            }

        }
    }
}

public class RecipeInstance :ItemInstance
{
    private RecipeData _data;
    private int _position;
    private ItemInstance _recipeInstance;
    public RecipeInstance(RecipeData data , int position): 
        base(-1, data.ItemId, ItemLocation.Void, position, 1, ItemCategory.Item, false, ItemSlot.none, 0, -1)
    {
        _data = data;
        _position = position;
        _recipeInstance = new ItemInstance(-1, data.RecipeId, ItemLocation.Void, position, 1, ItemCategory.Item, false, ItemSlot.none, 0, -1);
    }

    public ItemInstance GetRecipeItemInstance()
    {
        return _recipeInstance;
    }

    public ItemInstance GetItemInstance()
    {
        return this;
    }

    public new int GetPosition()
    {
        return _position;
    }

    public int GetIDMK()
    {
        return _data.IDMk;
    }
}
