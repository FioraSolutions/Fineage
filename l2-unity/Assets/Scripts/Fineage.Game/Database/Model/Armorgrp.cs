using System.Collections.Generic;
using UnityEngine;
using System;

[System.Serializable]
public class Armorgrp : Abstractgrp {
   
    [SerializeField] private int _mpBonus;
    private int _pDef;
    private int _mDef;
    [SerializeField] private ItemSlot _bodypart;
    [SerializeField] private string[] _model;
    [SerializeField] private List<List<string>> _allModels;
    [SerializeField] private string[] _texture;
    private List<List<string>> _allTextures;
    private ArmorType armorType;
    private string[] _itemSounds;
    
    public int PDef{ get { return _pDef; } set { _pDef = value; } }
    public int MDef { get { return _mDef; } set { _mDef = value; } }
    public int MpBonus { get { return _mpBonus; } set { _mpBonus = value; } }

    /// <summary>
    /// [agent 1] armorgrp item_sound[0..3] (Armorgrp_interlude.txt cols 318..321, e.g. armor 21 =
    /// MonSound.Hit_normal_3, Hit_normal_12, Hit_wood_1, Hit_Shell_1). The sound the wearer plays when it is hit
    /// (Pawn.uc:3235 GetDefenseItemSound).
    /// </summary>
    public string[] ItemSounds { get { return _itemSounds; } set { _itemSounds = value; } }

    public ArmorType ArmorType { get { return armorType; } set { armorType = value; } }
   

    public ItemSlot BodyPart { get { return _bodypart; } set { _bodypart = value; } }
    public string[] FirstModel { get { return _model; } set { _model = value; } }
    public List<List<string>> AllModels { get { return _allModels; } set { _allModels = value; } }
    public List<List<string>> AllTextures { get { return _allTextures; } set { _allTextures = value; } }
    public string[] FirstTexture { get { return _texture; } set { _texture = value; } }
}
