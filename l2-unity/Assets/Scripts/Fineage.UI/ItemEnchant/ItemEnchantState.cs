using System;
using System.Collections.Generic;

public enum ItemEnchantPhase
{
    Closed = 0,
    Selecting = 1,
    Rolling = 2,
    ResultSuccess = 3,
    ResultFail = 4
}

public enum ItemEnchantOutcome
{
    Close = 0,
    Success = 1,
    Fail = 2
}

/// <summary>
/// Interlude ItemEnchantWnd session state machine and pure rules (Interface.u ItemEnchantWnd.uc,
/// sysstring-e.dat 1220/1221/140/141, systemmsg-e.dat 62-65/1517).
/// </summary>
public sealed class ItemEnchantSessionState
{
    public const int SysStringTitle = 1220;
    public const int SysStringChooseTarget = 1221;
    public const int SysStringOk = 140;
    public const int SysStringCancel = 141;

    public const string SuccessSoundToken = "ItemSound3.sys_enchant_success";
    public const string FailSoundToken = "ItemSound3.sys_enchant_failed";

    public ItemEnchantPhase Phase { get; private set; }
    public int ScrollObjectId { get; private set; }
    public string ScrollName { get; private set; }
    public int SelectedObjectId { get; private set; }
    public int SelectedIndex { get; private set; }
    public bool PendingCloseFromServer { get; set; }

    public ItemEnchantSessionState()
    {
        ScrollName = "";
        SelectedIndex = -1;
    }

    public bool IsOpen
    {
        get { return Phase != ItemEnchantPhase.Closed; }
    }

    public bool IsAnimatingOrRolling
    {
        get
        {
            return Phase == ItemEnchantPhase.Rolling
                || Phase == ItemEnchantPhase.ResultSuccess
                || Phase == ItemEnchantPhase.ResultFail;
        }
    }

    public bool CanSelect
    {
        get { return Phase == ItemEnchantPhase.Selecting; }
    }

    public void Open(int scrollObjectId, string scrollName)
    {
        ScrollObjectId = scrollObjectId;
        ScrollName = scrollName ?? "";
        SelectedObjectId = 0;
        SelectedIndex = -1;
        PendingCloseFromServer = false;
        Phase = ItemEnchantPhase.Selecting;
    }

    public bool Select(int slotIndex, int targetObjectId)
    {
        if (Phase != ItemEnchantPhase.Selecting)
            return false;
        if (targetObjectId <= 0 || targetObjectId == ScrollObjectId)
            return false;
        SelectedIndex = slotIndex;
        SelectedObjectId = targetObjectId;
        return true;
    }

    public void ClearSelection()
    {
        SelectedIndex = -1;
        SelectedObjectId = 0;
    }

    public bool TryBeginRoll(out int targetObjectId)
    {
        targetObjectId = 0;
        if (Phase != ItemEnchantPhase.Selecting)
            return false;
        if (SelectedObjectId <= 0 || SelectedObjectId == ScrollObjectId)
            return false;
        targetObjectId = SelectedObjectId;
        Phase = ItemEnchantPhase.Rolling;
        return true;
    }

    public ItemEnchantPhase ApplyOutcome(ItemEnchantOutcome outcome, bool closeAfterAnim)
    {
        if (outcome == ItemEnchantOutcome.Close)
        {
            Close();
            return Phase;
        }

        PendingCloseFromServer = closeAfterAnim;
        Phase = outcome == ItemEnchantOutcome.Success
            ? ItemEnchantPhase.ResultSuccess
            : ItemEnchantPhase.ResultFail;
        return Phase;
    }

    public void CompleteAnimation()
    {
        if (PendingCloseFromServer)
        {
            Close();
            return;
        }

        if (Phase == ItemEnchantPhase.ResultSuccess || Phase == ItemEnchantPhase.ResultFail)
        {
            SelectedIndex = -1;
            SelectedObjectId = 0;
            Phase = ItemEnchantPhase.Selecting;
        }
    }

    public void Close()
    {
        Phase = ItemEnchantPhase.Closed;
        ScrollObjectId = 0;
        ScrollName = "";
        SelectedObjectId = 0;
        SelectedIndex = -1;
        PendingCloseFromServer = false;
    }

    /// <summary>
    /// ItemEnchantWnd.uc HandleEnchantShow: GetSystemString(1220) + "(" + scrollName + ")".
    /// </summary>
    public static string FormatWindowTitle(string sysTitle, string scrollName)
    {
        string prefix = string.IsNullOrEmpty(sysTitle) ? "Item Enchant" : sysTitle;
        if (string.IsNullOrEmpty(scrollName))
            return prefix;
        return prefix + "(" + scrollName + ")";
    }

    public static string FormatSuccessMessage(int enchantLevel)
    {
        return enchantLevel > 0
            ? "Success! The Item is now +" + enchantLevel
            : "Success!";
    }

    public static string FormatFailMessage(int crystalCount)
    {
        return crystalCount > 0
            ? "Failed! You have obtained " + crystalCount + " crystal(s)."
            : "Failed!";
    }

    public static string SoundTokenForResult(bool isSuccess)
    {
        return isSuccess ? SuccessSoundToken : FailSoundToken;
    }

    /// <summary>
    /// Interlude Crystal item IDs for failed enchant crystallization (D=1458, C=1459, B=1460, A=1461, S=1462).
    /// </summary>
    public static int CrystalItemIdForGrade(ItemGrade grade)
    {
        switch (grade)
        {
            case ItemGrade.d: return 1458;
            case ItemGrade.c: return 1459;
            case ItemGrade.b: return 1460;
            case ItemGrade.a: return 1461;
            case ItemGrade.s: return 1462;
            default: return 0;
        }
    }

    /// <summary>
    /// Interlude etcitemgrp stores <c>grade</c> 0 on enchant scrolls. Normal and blessed scrolls encode grade in
    /// the icon suffix (<c>_i01</c> D … <c>_i05</c> S); crystal scrolls reuse <c>_i01</c> for every grade, so
    /// resolution must use <paramref name="itemId"/> first.
    /// </summary>
    public static ItemGrade ResolveEnchantScrollGrade(int itemId, ItemGrade itemGrpGrade, string enchantScrollIcon)
    {
        if (TryGetInterludeEnchantScrollGrade(itemId, out ItemGrade tableGrade))
            return tableGrade;
        if (itemGrpGrade != ItemGrade.none)
            return itemGrpGrade;
        return GradeFromEnchantScrollIcon(enchantScrollIcon);
    }

    /// <summary>Interlude enchant scroll item IDs (normal, blessed, crystal weapon + armor).</summary>
    static readonly Dictionary<int, ItemGrade> InterludeEnchantScrollGrades = BuildInterludeEnchantScrollGrades();

    static Dictionary<int, ItemGrade> BuildInterludeEnchantScrollGrades()
    {
        var map = new Dictionary<int, ItemGrade>();
        void AddPair(int weaponId, int armorId, ItemGrade grade)
        {
            map[weaponId] = grade;
            map[armorId] = grade;
        }

        // Normal (729–730 A … 959–960 S)
        AddPair(729, 730, ItemGrade.a);
        AddPair(947, 948, ItemGrade.b);
        AddPair(951, 952, ItemGrade.c);
        AddPair(955, 956, ItemGrade.d);
        AddPair(959, 960, ItemGrade.s);
        // Crystal (731–732 A … 961–962 S) — all use icon _i01 in etcitemgrp
        AddPair(731, 732, ItemGrade.a);
        AddPair(949, 950, ItemGrade.b);
        AddPair(953, 954, ItemGrade.c);
        AddPair(957, 958, ItemGrade.d);
        AddPair(961, 962, ItemGrade.s);
        // Blessed (6569–6578 S/A/B/C/D weapon + armor)
        AddPair(6569, 6570, ItemGrade.a);
        AddPair(6571, 6572, ItemGrade.b);
        AddPair(6573, 6574, ItemGrade.c);
        AddPair(6575, 6576, ItemGrade.d);
        AddPair(6577, 6578, ItemGrade.s);
        return map;
    }

    /// <summary>True for known Interlude enchant scroll item IDs.</summary>
    public static bool TryGetInterludeEnchantScrollGrade(int itemId, out ItemGrade grade)
    {
        return InterludeEnchantScrollGrades.TryGetValue(itemId, out grade);
    }

    /// <summary>Maps <c>icon.etc_scroll_of_enchant_*_i0N</c> (and armor equivalents) to scroll tier.</summary>
    public static ItemGrade GradeFromEnchantScrollIcon(string icon)
    {
        if (string.IsNullOrEmpty(icon))
            return ItemGrade.none;

        int idx = icon.LastIndexOf("_i0", StringComparison.Ordinal);
        if (idx < 0 || icon.Length <= idx + 3)
            return ItemGrade.none;

        switch (icon[idx + 3])
        {
            case '1': return ItemGrade.d;
            case '2': return ItemGrade.c;
            case '3': return ItemGrade.b;
            case '4': return ItemGrade.a;
            case '5': return ItemGrade.s;
            default: return ItemGrade.none;
        }
    }

    /// <summary>
    /// Matches Interlude scroll eligibility for populating ItemEnchantWnd.ItemWnd:
    /// weapon scrolls match Weapon of same grade; armor scrolls match ShieldArmor or Jewel of same grade.
    /// </summary>
    public static bool IsScrollEligibleForItem(
        string scrollEtcType,
        ItemGrade scrollGrade,
        ItemCategory itemCategory,
        ItemGrade itemGrade,
        int scrollObjectId,
        int itemObjectId)
    {
        if (itemObjectId <= 0 || itemObjectId == scrollObjectId)
            return false;
        if (string.IsNullOrEmpty(scrollEtcType))
            return false;
        if (scrollGrade != ItemGrade.none && itemGrade != scrollGrade)
            return false;

        if (scrollEtcType.EndsWith("_enchant_wp", StringComparison.Ordinal))
            return itemCategory == ItemCategory.Weapon;
        if (scrollEtcType.EndsWith("_enchant_am", StringComparison.Ordinal)
            || scrollEtcType.EndsWith("_enchant_ag", StringComparison.Ordinal))
            return itemCategory == ItemCategory.ShieldArmor || itemCategory == ItemCategory.Jewel;

        return false;
    }
}
