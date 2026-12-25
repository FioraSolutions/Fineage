using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class WeapongrpTable
{
    // Interlude weapongrp columns.
    const int InterludeId = 1;
    const int InterludeDropType = 2;
    const int InterludeDropAnimType = 3;
    const int InterludeDropRadius = 4;
    const int InterludeDropHeight = 5;
    const int InterludeDropMesh1 = 7;
    const int InterludeDropTex1 = 10;
    const int InterludeIcon = 13;
    const int InterludeWeight = 19;
    const int InterludeMaterial = 20;
    const int InterludeCrystallizable = 21;
    const int InterludeBodyPart = 23;
    const int InterludeHandness = 24;
    const int InterludeMesh0 = 26;
    const int InterludeMesh1 = 27;
    const int InterludeTex0 = 29;
    const int InterludeTex1 = 30;
    const int InterludeItemSoundCount = 32;
    const int InterludeItemSound = 33;
    const int InterludeDropSound = 37;
    const int InterludeEquipSound = 38;
    const int InterludePAtk = 41;
    const int InterludeMAtk = 42;
    const int InterludeWeaponType = 43;
    const int InterludeCrystalType = 44;
    const int InterludeCritical = 45;
    const int InterludeShieldPdef = 48;
    const int InterludeShieldRate = 49;
    const int InterludePAtkSpeed = 50;
    const int InterludeMpConsume = 51;
    const int InterludeSoulshot = 52;
    const int InterludeSpiritshot = 53;

    /// <summary>item_sound[0..3] — the client keeps at most four hit sounds per weapon.</summary>
    const int ItemSoundColumns = 4;

    public void ReadWeaponInterlude()
    {
        _weaponGrps = new Dictionary<int, Weapongrp>();
        string dataPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Weapongrp_interlude.txt");
        if (!File.Exists(dataPath))
        {
            MetaTableBootstrapLog.LogMissingDatFile(nameof(WeapongrpTable), dataPath);
            return;
        }

        string[] header = null;
        string line;
        int index = 0;
        using (StreamReader reader = new StreamReader(dataPath))
        {
            while ((line = reader.ReadLine()) != null)
            {
                if (index == 0)
                {
                    header = line.Split('\t');
                    index++;
                    continue;
                }
                index++;

                string[] ids = line.Split('\t');
                if (!IsIndexValid(ids, InterludeId) || !int.TryParse(ids[InterludeId], out int id))
                    continue;

                Weapongrp grp = new Weapongrp();
                ApplyInterludeRow(grp, ids, id);

                if (!TablePacketServices.Items.ShouldLoadItem(id))
                    continue;

                _weaponGrps.TryAdd(id, grp);
            }
        }
    }

    /// <summary>Every field an Interlude weapongrp row carries.</summary>
    void ApplyInterludeRow(Weapongrp grp, string[] ids, int id)
    {
        grp.ObjectId = id;

        int handness = TryReadInt(ids, InterludeHandness, out int handValue) ? handValue : 0;
        int crystalType = TryReadInt(ids, InterludeCrystalType, out int crystalValue) ? crystalValue : 0;

        grp.DropModel = ReadCell(ids, InterludeDropMesh1);
        grp.DropTexture = ReadCell(ids, InterludeDropTex1);
        ApplyOtherIcons(grp, ids);

        WeapongrpHandMeshes.ApplyInterludeMeshes(grp,
            ReadCell(ids, InterludeMesh0), ReadCell(ids, InterludeMesh1),
            ReadCell(ids, InterludeTex0), ReadCell(ids, InterludeTex1));
        grp.Handness = handness;

        grp.Material = InterludeItemMaterial.FromCode(TryReadInt(ids, InterludeMaterial, out int material) ? material : -1, nameof(WeapongrpTable), id);
        if (TryReadInt(ids, InterludeCrystallizable, out int crystallizable))
            grp.Crystallizable = crystallizable != 0;

        string icon = ReadCell(ids, InterludeIcon);
        if (!string.IsNullOrEmpty(icon))
            grp.Icon = DatUtils.CleanupString(icon);
        if (TryReadInt(ids, InterludeWeight, out int weight))
            grp.Weight = weight;

        int bodyPartCode = TryReadInt(ids, InterludeBodyPart, out int bodyPartValue) ? bodyPartValue : handness;
        grp.BodyPart = BodyPartFromInterlude(bodyPartCode);
        grp.Grade = GradeFromInterlude(crystalType);

        int weaponTypeCode = TryReadInt(ids, InterludeWeaponType, out int typeValue) ? typeValue : 0;
        WeaponType fromTable = WeaponTypeParser.FromInterlude(handness, weaponTypeCode);
        grp.WeaponType = WeaponClassifier.GetType(fromTable, grp, handness);

        if (TryReadInt(ids, InterludePAtk, out int patk))
            grp.PAtk = patk;
        if (TryReadInt(ids, InterludeMAtk, out int matk))
            grp.Matk = matk;
        if (TryReadInt(ids, InterludeCritical, out int crit))
            grp.CriticalRate = crit;
        if (TryReadInt(ids, InterludeShieldPdef, out int shieldPdef))
            grp.ShieldPdef = shieldPdef;
        if (TryReadInt(ids, InterludeShieldRate, out int shieldRate))
            grp.ShieldRate = shieldRate;
        if (TryReadInt(ids, InterludePAtkSpeed, out int atkSpeed))
            grp.PAtkSpeed = atkSpeed;
        if (TryReadInt(ids, InterludeMpConsume, out int mpConsume))
            grp.MpConsume = mpConsume;
        if (TryReadInt(ids, InterludeSoulshot, out int soulshot))
            grp.Soulshot = (byte)soulshot;
        if (TryReadInt(ids, InterludeSpiritshot, out int spiritshot))
            grp.Spiritshot = (byte)spiritshot;

        grp.ItemSounds = ReadItemSounds(ids);
        string dropSound = ReadCell(ids, InterludeDropSound);
        if (!string.IsNullOrEmpty(dropSound))
            grp.DropSound = DatUtils.CleanupString(dropSound);
        string equipSound = ReadCell(ids, InterludeEquipSound);
        if (!string.IsNullOrEmpty(equipSound))
            grp.EquipSound = DatUtils.CleanupString(equipSound);

        if (TryReadInt(ids, InterludeDropType, out int dropType))
            grp.DropType = dropType;
        if (TryReadInt(ids, InterludeDropAnimType, out int dropAnim))
            grp.DropAnimType = dropAnim;
        if (TryReadInt(ids, InterludeDropRadius, out int dropRadius))
            grp.DropRadius = dropRadius;
        if (TryReadInt(ids, InterludeDropHeight, out int dropHeight))
            grp.DropHeight = dropHeight;

        if (ids.Length > EnchantGlow.InterludeOffsetBX + 2)
        {
            EnchantGlow.TryParseInterludeRow(ids, out EnchantGlowPlacement right, out EnchantGlowPlacement left);
            grp.EnchantedRight = right;
            grp.EnchantedLeft = left;
        }

        if (WeaponGlowSpec.TryParseInterludeRow(ids, out WeaponGlowSpec glowSpec))
            grp.GlowSpec = glowSpec;

        if (WeaponHeroEffect.TryParseInterludeRow(ids, out bool isHero, out WeaponHeroHandEffect heroRight, out WeaponHeroHandEffect heroLeft))
        {
            grp.IsHeroWeapon = isHero;
            grp.HeroEffectRight = heroRight;
            grp.HeroEffectLeft = heroLeft;
        }
        else if (ids.Length > WeaponHeroEffect.InterludeIsHero &&
                 int.TryParse(ReadCell(ids, WeaponHeroEffect.InterludeIsHero), out int heroFlag) && heroFlag > 0)
        {
            grp.IsHeroWeapon = true;
        }
    }

    static string[] ReadItemSounds(string[] ids)
    {
        var sounds = new List<string>(ItemSoundColumns);
        for (int i = 0; i < ItemSoundColumns; i++)
        {
            string token = ReadCell(ids, InterludeItemSound + i);
            if (!string.IsNullOrEmpty(token))
                sounds.Add(DatUtils.CleanupString(token));
        }
        return sounds.Count > 0 ? sounds.ToArray() : null;
    }

    static void ApplyOtherIcons(Weapongrp grp, string[] ids)
    {
        var icons = new List<string>(ItemSoundColumns);
        for (int i = 0; i < ItemSoundColumns; i++)
        {
            string value = ReadCell(ids, InterludeIcon + i);
            if (!string.IsNullOrEmpty(value))
                icons.Add(DatUtils.CleanupString(value));
        }
        if (icons.Count > 1)
            grp.SetOtherIcon(icons.ToArray());
    }

    static string ReadCell(string[] ids, int index)
    {
        if (ids == null || index < 0 || index >= ids.Length)
            return null;
        string value = ids[index];
        if (string.IsNullOrWhiteSpace(value))
            return null;
        return value.Trim();
    }

    static bool TryReadInt(string[] ids, int index, out int value)
    {
        value = 0;
        string cell = ReadCell(ids, index);
        return !string.IsNullOrEmpty(cell) && int.TryParse(cell, out value);
    }

    bool IsIndexValid<T>(T[] array, int index)
    {
        return index >= 0 && index < array.Length;
    }

    /// <summary>
    /// Interlude packed handness used as body: 0 shield, 1 right hand, else two-hand.
    /// </summary>
    static ItemSlot BodyPartFromInterlude(int bodyPartCode)
    {
        switch (bodyPartCode)
        {
            case 0:
                return ItemSlot.lhand_shield;
            case 1:
                return ItemSlot.rhand;
            default:
                return ItemSlot.lrhand;
        }
    }

    /// <summary>Interlude packed crystal_type: 0 none, 1 D … 5 S.</summary>
    static ItemGrade GradeFromInterlude(int crystalType)
    {
        switch (crystalType)
        {
            case 1:
                return ItemGrade.d;
            case 2:
                return ItemGrade.c;
            case 3:
                return ItemGrade.b;
            case 4:
                return ItemGrade.a;
            case 5:
                return ItemGrade.s;
            default:
                return ItemGrade.none;
        }
    }
}
