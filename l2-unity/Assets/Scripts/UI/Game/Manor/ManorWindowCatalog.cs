using System.Collections.Generic;

/// <summary>Shared Interlude sysstring ids for manor seed/crop windows.</summary>
public static class ManorWindowCatalog
{
    public const int SysstringPossessionTitle = 935;
    public const int SysstringCropSaleTitle = 1152;

    public const int SysstringSeedPurchase = 1119;
    public const int SysstringCropSale = 1152;

    public const int SysstringSeedName = 1120;
    public const int SysstringCropName = 1124;
    public const int SysstringForSale = 503;
    public const int SysstringPrice = 142;
    public const int SysstringSeedPrice = 1132;
    public const int SysstringCropPrice = 1133;
    public const int SysstringReward = 1127;
    public const int SysstringReward1 = 1134;
    public const int SysstringReward2 = 1135;
    public const int SysstringLevel = 88;

    public const string UiKeyInStock = "ui.manor.in_stock";

    public enum ManorColumnHeaderKind
    {
        Sysstring,
        UiKey,
    }

    public readonly struct ManorColumnHeader
    {
        public readonly ManorColumnHeaderKind Kind;
        public readonly int SysstringId;
        public readonly string UiKey;

        public ManorColumnHeader(int sysstringId)
        {
            Kind = ManorColumnHeaderKind.Sysstring;
            SysstringId = sysstringId;
            UiKey = null;
        }

        public ManorColumnHeader(string uiKey)
        {
            Kind = ManorColumnHeaderKind.UiKey;
            SysstringId = 0;
            UiKey = uiKey;
        }
    }

    public static readonly ManorColumnHeader[] ColumnSetSeedStock =
    {
        new ManorColumnHeader(SysstringSeedName),
        new ManorColumnHeader(UiKeyInStock),
        new ManorColumnHeader(SysstringForSale),
        new ManorColumnHeader(SysstringPrice),
    };

    public static readonly ManorColumnHeader[] ColumnSetCropStock =
    {
        new ManorColumnHeader(SysstringCropName),
        new ManorColumnHeader(UiKeyInStock),
        new ManorColumnHeader(SysstringForSale),
        new ManorColumnHeader(SysstringPrice),
        new ManorColumnHeader(SysstringReward),
    };

    public static readonly ManorColumnHeader[] ColumnSetCropBasic =
    {
        new ManorColumnHeader(SysstringCropName),
        new ManorColumnHeader(SysstringLevel),
        new ManorColumnHeader(SysstringSeedPrice),
        new ManorColumnHeader(SysstringCropPrice),
        new ManorColumnHeader(SysstringReward1),
        new ManorColumnHeader(SysstringReward2),
    };

    public static string ResolveColumnHeader(ManorColumnHeader header)
    {
        if (header.Kind == ManorColumnHeaderKind.UiKey)
        {
            string text = L10n.Get(header.UiKey);
            return text == header.UiKey ? string.Empty : text;
        }

        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            UnityEngine.Debug.LogError(
                "[ManorWindow] TablePacketServices.SysStrings is not loaded for column sysstring "
                + header.SysstringId
                + ".");
            return string.Empty;
        }

        string sys = table.Get(header.SysstringId);
        if (string.IsNullOrEmpty(sys) || sys.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            UnityEngine.Debug.LogError("[ManorWindow] missing sysstring id=" + header.SysstringId + " for table header.");
            return string.Empty;
        }

        return sys;
    }

    public static List<TableColumn> BuildSeedStockColumns() =>
        new List<TableColumn>
        {
            new TableColumn(false, ResolveColumnHeader(ColumnSetSeedStock[0]), 0, new List<string>(), 13, 200),
            new TableColumn(true, ResolveColumnHeader(ColumnSetSeedStock[1]), 0, new List<string>()),
            new TableColumn(true, ResolveColumnHeader(ColumnSetSeedStock[2]), 0, new List<string>()),
            new TableColumn(true, ResolveColumnHeader(ColumnSetSeedStock[3]), 0, new List<string>()),
        };

    public static List<TableColumn> BuildCropStockColumns() =>
        new List<TableColumn>
        {
            new TableColumn(false, ResolveColumnHeader(ColumnSetCropStock[0]), 0, new List<string>(), 13, 200),
            new TableColumn(true, ResolveColumnHeader(ColumnSetCropStock[1]), 0, new List<string>()),
            new TableColumn(true, ResolveColumnHeader(ColumnSetCropStock[2]), 0, new List<string>()),
            new TableColumn(true, ResolveColumnHeader(ColumnSetCropStock[3]), 0, new List<string>()),
            new TableColumn(true, ResolveColumnHeader(ColumnSetCropStock[4]), 0, new List<string>()),
        };

    public static List<TableColumn> BuildCropBasicColumns() =>
        new List<TableColumn>
        {
            new TableColumn(false, ResolveColumnHeader(ColumnSetCropBasic[0]), 0, new List<string>(), 13, 200),
            new TableColumn(true, ResolveColumnHeader(ColumnSetCropBasic[1]), 0, new List<string>()),
            new TableColumn(true, ResolveColumnHeader(ColumnSetCropBasic[2]), 0, new List<string>()),
            new TableColumn(true, ResolveColumnHeader(ColumnSetCropBasic[3]), 0, new List<string>()),
            new TableColumn(true, ResolveColumnHeader(ColumnSetCropBasic[4]), 0, new List<string>()),
            new TableColumn(true, ResolveColumnHeader(ColumnSetCropBasic[5]), 0, new List<string>()),
        };
}