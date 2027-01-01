using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class NetNpcWindows
{
    public static void ApplyWarehouseDepositList(NetWarehouseDepositList list) => ShowDeposit(list);

    public static void ApplyWarehouseWithdrawList(NetWarehouseWithdrawList list) => ShowWithdraw(list);

    static void ShowDeposit(NetWarehouseDepositList list)
    {
        NetNpcSession.OpenShop(list.NpcObjectId, 0);
        if (list.NpcObjectId > 0)
            NpcDialogClientFacing.OnDialogOpened(list.NpcObjectId);
        OpenDealer(
            ProductType.WHDepositList,
            BagProducts(list.Items),
            true,
            0,
            list.Adena,
            WarehouseTitleSysstring(1),
            list.FeePerLine);
    }

    static void ShowWithdraw(NetWarehouseWithdrawList list)
    {
        NetNpcSession.OpenShop(list.NpcObjectId, 0);
        if (list.NpcObjectId > 0)
            NpcDialogClientFacing.OnDialogOpened(list.NpcObjectId);
        _balance.Weight = list.CurrentWeight;
        _balance.MaxWeight = list.MaxWeight;
        _hasBalance = true;
        OpenDealer(
            ProductType.WHWithdrawList,
            BagProducts(list.Items),
            true,
            0,
            _hasBalance ? _balance.Adena : 0,
            WarehouseTitleSysstring(1));
    }

    static int WarehouseTitleSysstring(int category)
    {
        return category switch
        {
            1 => DealerWindowCatalog.SysstringPrivateWarehouseTitle,
            2 => DealerWindowCatalog.SysstringClanWarehouseTitle,
            3 => DealerWindowCatalog.SysstringCastleWarehouseTitle,
            4 => DealerWindowCatalog.SysstringFreightWarehouseTitle,
            _ => DealerWindowCatalog.SysstringPrivateWarehouseTitle,
        };
    }

}
