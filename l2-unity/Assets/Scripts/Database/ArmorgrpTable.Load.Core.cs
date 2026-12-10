using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class ArmorgrpTable
{
    public static void Bind(ArmorgrpTable table) {
        if (table != null)
            _instance = table;
    }

    public static void Unbind() => _instance = null;

    public void Initialize() {
        // Interlude is the only armorgrp source: it carries identity, armor type and the per-race
        // model/texture slots. The Classic table used to seed the dictionary and supply armor_type
        // plus the race meshes; both are columns here (see ApplyInterludeIdentity).
        ReadArmorInterlude();
    }
}
