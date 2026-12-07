using System.Collections.Generic;
using System.IO;
using UnityEngine;
using System;

[System.Serializable]
public class Armor : AbstractItem {
    [SerializeField] private Armorgrp _armorgrp;

    public Armorgrp Armorgrp { get { return _armorgrp; } }

    public Armor(int id, ItemName itemName, Armorgrp armorgrp) : base(id, itemName, armorgrp, armorgrp.Icon) {
        _armorgrp = armorgrp;
    }
}
