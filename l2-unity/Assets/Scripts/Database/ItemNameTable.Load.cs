using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class ItemNameTable
{
    public static void Bind(ItemNameTable table) {
        if (table != null)
            _instance = table;
    }

    public static void Unbind() => _instance = null;

    public void Initialize() {
        // Interlude itemname is the only source. The Classic file used to seed the dictionary,
        // but its extra columns (default_action, trade/drop/destruct/sell) are read nowhere in
        // the client, and the zone is authoritative for them.
        ReadItemNameInterlude();
    }

    public ItemName GetItemName(int id) {
        ItemName itemName;
        _itemNames.TryGetValue(id, out itemName);
        return itemName;
    }
}
