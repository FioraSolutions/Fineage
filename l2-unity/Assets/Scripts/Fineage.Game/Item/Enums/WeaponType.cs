public enum WeaponType : byte {
    none, //shield
    hand,
    sword,
    bigword,
    blunt,
    bigblunt,
    bow,
    arrow,
    dagger,
    fist,
    dual,
    dualfist,
    pole,
    shield,
    staff,
    mbook
}

public enum WeaponMaterial : byte
{
    None, //shield
    Wood,
    Bone
}

// hands: 244 Elven fighter fists

public class WeaponMaterialTypeParser
{
    public static WeaponMaterial Parce(string materils)
    {
        switch (materils)
        {
            case "wood":
                return WeaponMaterial.Wood;
            case "bone":
                return WeaponMaterial.Bone;
            default:
                return WeaponMaterial.None;
        }
    }
}
public class WeaponTypeParser {
    public static string GetWeaponAnim(WeaponType weaponType) {
        switch (weaponType) {
            case WeaponType.none:
                return "1HS";
            case WeaponType.hand:
                return "hand";
            case WeaponType.sword:
            case WeaponType.blunt:
            case WeaponType.dagger:
                return "1HS";
            case WeaponType.bigword:
            case WeaponType.bigblunt:
                return "2HS";
            case WeaponType.fist:
            case WeaponType.dual:
            case WeaponType.dualfist:
                // Interlude fists and dual swords share the two-contact swing.
                return "dual";
            case WeaponType.pole:
            case WeaponType.staff:
                return "pole";
            case WeaponType.bow:
                return "bow";
            case WeaponType.mbook:
                // Interlude has no book swing set. Books attack with the one-hand clip.
                return "1HS";
            case WeaponType.shield:
                // Shield-only uses WT_1HS stance (weapongrp handness 0 is not WT_HAND on the pawn).
                return "1HS";
            default:
                return "hand";
        }
    }

    /// <summary>
    /// Weapon suffix of a SpAtk skill phase (SpAtkNN_&lt;suffix&gt;_&lt;body&gt;).
    ///
    /// Fists (WeaponType.fist / dualfist) swing the normal attack with the dual takes (GetWeaponAnim: fist,
    /// dualfist -&gt; "dual"), but the retail SpAtk sequences of a fist weapon are the Hand takes. Evidence:
    /// Orc.ukx name table (original client, ~/Projects/Fineage-ref-extracted/packages/names/animations/Orc.ukx.names.txt):
    /// it has no SpAtk*_Dual_* at all; SpAtk01/03 exist as _1HS/_2HS/_Pole/_Hand, SpAtk02 as _1HS/_Bow, and
    /// SpAtk06..SpAtk26 only as _Hand_ (M/F Orc). The same set is in docs/interlude-ref/sounds/anim-sequences.tsv and is
    /// imported 1:1 into Assets/Resources/Data/Animations/Orc (ao_SpAtk06..26_Hand_[MF]Orc).
    /// Every Orc skill of the #2289 matrix that failed on "dual" (17, 29, 35, 54, 81, 95, 120, 280, 281, 284, 346)
    /// requires DUALFIST in Mobius CT0 e4b90cdf, e.g. skill 17 Force Burst 00000-00099.xml:1200,
    /// skill 29 Iron Punch 00000-00099.xml:2000, skill 346 Raging Force 00300-00399.xml:2362
    /// (docs/interlude-ref/skills/skill-weapon-conditions.tsv).
    /// Every other weapon keeps its normal-attack suffix.
    /// The retail key is weapongrp handness, not weapon_type (Lineage2Elbera docs/character-pipeline.md 7.3-7.4):
    /// handness 7 (DUALFIST, 75 items) -> Hand stance, and no package ships a _DualFist_ suffix; handness 3 (DUAL)
    /// -> dual, including the FIST starter items (244 Elven Fighter Fist ... 252), which stay dual.
    /// AnimationManager.GetSpAtkEquipAnimName applies this rule by the equipped weapon's handness.
    /// </summary>
    public static string GetSpAtkWeaponAnim(WeaponType weaponType) => GetWeaponAnim(weaponType);

    /// <summary>
    /// Interlude weapongrp columns: handness (grip) and weapon_type (kind).
    /// 0 shield, 1 sword, 2 blunt, 3 dagger, 4 pole, 5 fist, 6 bow, 7 book, 8 dual.
    /// Handness 2 is two-hand, 4 is pole/staff, 5 is bow, 7 is fists.
    /// </summary>
    public static WeaponType FromInterlude(int handness, int weaponType)
    {
        switch (weaponType)
        {
            case 0:
                return WeaponType.shield;
            case 1:
                return handness == 2 ? WeaponType.bigword : WeaponType.sword;
            case 2:
                if (handness == 2)
                    return WeaponType.bigblunt;
                if (handness == 4)
                    return WeaponType.staff;
                return WeaponType.blunt;
            case 3:
                return WeaponType.dagger;
            case 4:
                return WeaponType.pole;
            case 5:
                return handness == 7 ? WeaponType.dualfist : WeaponType.fist;
            case 6:
                return WeaponType.bow;
            case 7:
                return WeaponType.mbook;
            case 8:
                return WeaponType.dual;
            case 10:
                return WeaponType.pole;
            default:
                return ParseByHandness(handness);
        }
    }

    public static WeaponType Parse(string type) {
        switch (type) {
            case "sword":
                return WeaponType.sword;
            case "twohandsword":
                return WeaponType.bigword;
            case "blunt":
                return WeaponType.blunt;
            case "twohandblunt":
                return WeaponType.bigblunt;
            case "dagger":
            case "buster":
                return WeaponType.dagger;
            case "bow":
                return WeaponType.bow;
            case "pole":
                return WeaponType.pole;
            case "staff":
                return WeaponType.staff;
            case "fist":
                // Shields in Classic weapongrp often use fist + handness 0;
                // WeaponClassifier promotes those to shield.
                return WeaponType.fist;
            case "dual":
                return WeaponType.dual;
            case "dualfist":
                return WeaponType.dualfist;
            case "arrow":
                return WeaponType.arrow;
            default:
                return WeaponType.hand;
        }
    }

    public static string WeaponTypeName(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.sword: // For 2H sword check at handness
                return "Sword";
            case WeaponType.blunt:
                return "Blunt";
            case WeaponType.pole:
                return "Pole";
            case WeaponType.dagger:
                return "Dagger";
            case WeaponType.dual:
                return "Dual Sword";
            case WeaponType.bow:
                return "Bow";
            case WeaponType.hand: // shield or hand check at handness
                return "Hand";
            case WeaponType.fist:
                return "Fist";
            case WeaponType.staff:
                return "Staff";
            case WeaponType.mbook:
                return "Magic book";
            default:
                return "None";
        }
    }


    public static int WeaponRange(WeaponType weaponType)
    {
        switch (weaponType)
        {
            case WeaponType.none:
                return  40;
            case WeaponType.sword:
                return 40;
            case WeaponType.blunt:
                return 40;
            case WeaponType.dagger:
                return 40;
            case WeaponType.bow:
                return 500;
            case WeaponType.pole:
                // L2J Mobius CT0 dist/game/data/stats/items: every POLE weapon (103 items, e.g. id 15
                // 00000-00099.xml:322) has attack_range 80. Was 66 here with no source.
                return 80;
            case WeaponType.fist:
                return 40;
            case WeaponType.dualfist:
                return 40;
            case WeaponType.bigword:
                return 40;
            default:
                return 40;
        }
    }

        public static WeaponType ParseByHandness(int handness) {
        switch (handness) {
            case 0:
                return WeaponType.none;
            case 1:
                return WeaponType.sword;
            case 2:
                return WeaponType.bigword;
            case 3:
                // Interlude dual swords are handness 3, weapon_type 8.
                return WeaponType.dual;
            case 4:
                return WeaponType.pole;
            case 5:
                return WeaponType.bow;
            case 6: // special
                return WeaponType.hand;
            case 7:
                return WeaponType.dualfist;
            case 8: // arbalet
                return WeaponType.hand;
            case 9: // rapier
                return WeaponType.hand;
            case 10: // dualdagger
                return WeaponType.hand;
            case 12: 
                return WeaponType.dagger;
            case 14: //staff
                return WeaponType.pole;
            default:
                return WeaponType.hand;

        }
    }
}
