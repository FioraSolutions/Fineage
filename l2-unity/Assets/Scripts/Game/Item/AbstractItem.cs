using UnityEngine;
using System;

[System.Serializable]
public class AbstractItem
{
    [SerializeField] protected int _id;
    [SerializeField] protected string _icon;
    [SerializeField] protected ItemName _itemName;
    [SerializeField] protected Abstractgrp _itemgrp;

    public int Id { get { return _id; } }
    public string Icon { get { return _icon; } }
    public ItemName ItemName { get { return _itemName; } }
    /// <summary>
    /// Interlude keeps item stats in the server item templates, not in the client tables, so the
    /// client never carries a stat block with an item.
    /// </summary>
    public Abstractgrp Itemgrp { get { return _itemgrp; } }

    public AbstractItem(int id, ItemName itemName, Abstractgrp itemgrp, string icon)
    {
        _id = id;
        _itemName = itemName;
        _icon = icon;
        _itemgrp = itemgrp;
    }
}
