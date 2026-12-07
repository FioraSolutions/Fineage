using System;
using System.Collections.Generic;
using UnityEngine;

public partial class ArmorgrpTable
{
    public Armorgrp GetArmor(int armor)
    {
        if (_armorgrps != null && _armorgrps.ContainsKey(armor)) return _armorgrps[armor];
        return null;
    }
}
