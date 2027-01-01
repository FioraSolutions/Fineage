using System;
using UnityEngine;

/// <summary>Self-craft recipe book UX (destroy confirm aligns with RecipeBookWnd.uc <c>DeleteItem</c>).</summary>
public static class CraftRecipeBookUi
{
    /// <summary><c>systemmsg-e.dat</c> 74 — "Do you wish to destroy your $s1?"</summary>
    public const int SystemMsgDestroyRecipe = 74;

    public static string FormatDestroyMessage(string itemDisplayName)
    {
        string name = string.IsNullOrEmpty(itemDisplayName) ? "?" : itemDisplayName;
        return InterludeSystemMsgFormat.Format(SystemMsgDestroyRecipe, name, "");
    }

    public static string ResolveRecipeDestroyDisplayName(ItemInstance recipeScrollInstance, int recipeIdMk)
    {
        if (recipeScrollInstance != null)
        {
            ItemName scrollName = TablePacketServices.ItemNames.GetItemName(recipeScrollInstance.ItemId);
            if (scrollName != null && !string.IsNullOrEmpty(scrollName.DisplayName))
                return scrollName.DisplayName;
        }

        RecipeData data = TablePacketServices.Recipes.GetRecipeData(recipeIdMk);
        if (data != null)
        {
            ItemName product = TablePacketServices.ItemNames.GetItemName(data.ItemId);
            if (product != null && !string.IsNullOrEmpty(product.DisplayName))
                return product.DisplayName;
        }

        Debug.LogError(
            "[Craft] Recipe destroy confirm: missing item name for recipe id_mk="
            + recipeIdMk
            + " scrollItemId="
            + (recipeScrollInstance != null ? recipeScrollInstance.ItemId : 0));
        return "recipe:" + recipeIdMk;
    }

    /// <summary>Style 4 (<c>DialogShow(4)</c>) before <c>RequestRecipeBookDestroy</c>.</summary>
    public static bool ConfirmDestroy(int recipeIdMk, string itemDisplayName)
    {
        if (recipeIdMk <= 0)
        {
            Debug.LogError("[Craft] Recipe destroy confirm: invalid recipe id_mk=" + recipeIdMk);
            return false;
        }

        DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
        string message = FormatDestroyMessage(itemDisplayName);
        bool asked = dialog.ShowConfirmText(
            DialogBoxIds.RecipeBookDestroy,
            message,
            OnDestroyOk,
            OnDestroyCancel);

        if (!asked)
        {
            Debug.LogWarning(
                "[Craft] Recipe destroy confirm not shown for id_mk="
                + recipeIdMk
                + ": DialogBox is busy.");
            return false;
        }

        _pendingDestroyRecipeId = recipeIdMk;
        return true;
    }

    static int _pendingDestroyRecipeId;

    static void OnDestroyOk(int id, string _)
    {
        if (id != DialogBoxIds.RecipeBookDestroy)
            return;

        int recipeId = _pendingDestroyRecipeId;
        _pendingDestroyRecipeId = 0;
        if (recipeId <= 0)
            return;

        ZoneCommands.Send(new RequestRecipeBookDestroyCommand(recipeId));
    }

    static void OnDestroyCancel(int id)
    {
        if (id != DialogBoxIds.RecipeBookDestroy)
            return;

        _pendingDestroyRecipeId = 0;
    }
}