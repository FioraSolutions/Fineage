using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VContainer;

public partial class ArmorgrpTable
{
    private static ArmorgrpTable _instance;

    [Obsolete("Use [Inject] ArmorgrpTable or TablePacketServices.ArmorGrps instead")]
    public static ArmorgrpTable Instance {
        get {
            if (_instance == null && App.HasContainer) {
                try {
                    _instance = App.Resolve<ArmorgrpTable>();
                } catch (Exception ex) {
                    MetaTableBootstrapLog.LogDiResolveFailed(nameof(ArmorgrpTable), ex);
                }
            }

            if (_instance == null) {
                MetaTableBootstrapLog.LogEmptyInstanceFallback(nameof(ArmorgrpTable));
                _instance = new ArmorgrpTable();
            }

            return _instance;
        }
    }


    private Dictionary<int, Armorgrp> _armorgrps;
    public Dictionary<int, Armorgrp> ArmorGrps { get { return _armorgrps; } }

    private int indexIcon = 13;
    private int indexWeight = 19;
    private int indexBody = 23;
    private int indexCrystal = 327;
    private int indexPdef = 329;
    private int indexMdef = 330;
    private int indexMpBouns = 331;
    // Interlude armor_type: 0 none, 1 light, 2 heavy, 3 magic.
    private int indexArmorType = 326;
    // [agent 1] item_sound[0..3]; item_sound_cnt is column 317.
    private int indexItemSound = 318;
    private const int ItemSoundColumns = 4;
    private const int ItemIconColumns = 5;

    bool IsIndexValid<T>(T[] array, int index)
    {
        return index >= 0 && index < array.Length;
    }
}
