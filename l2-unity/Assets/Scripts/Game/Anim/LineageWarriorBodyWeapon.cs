using System;

/// <summary>
/// Body stance / basic-attack weapon token of a player pawn from LineageWarrior.int (#2331).
/// Lives in Assembly-CSharp because it reads Gear and the RaceClipTable profiles.
/// </summary>
public static class LineageWarriorBodyWeapon
{
    /// <summary>
    /// The .int body section of an animator/override controller name ("MOrc", "MOrc (Override)"): the RaceClipTable
    /// profile of that name. Null when the name is not a player body.
    /// </summary>
    public static string BodyOf(string controllerName)
    {
        if (string.IsNullOrEmpty(controllerName))
            return null;
        SkillAnimationDatabase.RaceClipProfile profile = SkillAnimationDatabase.ResolveRaceProfile(controllerName);
        return profile != null && LineageWarriorAnimAlias.IsPlayerBody(profile.Race) ? profile.Race : null;
    }

    /// <summary>
    /// Body stance / basic attack token = weapon part of LineageWarrior.int WaitAnimName[handness] of the equipped
    /// weapon. Retail indexes the pawn slots by CurWeaponType = weapongrp handness (Pawn.uc:30-41 WeaponType,
    /// Pawn.uc:291-318 SpAtkNNAnimName[8]); on all 14 bodies Wait/AtkWait/Walk/Run/Atk01-03AnimName give
    /// [0] Hand, [1] 1HS, [2] 2HS, [3] Dual, [4] Pole, [5] Bow, [7] Hand (LineageWarriorAnimAlias.tsv).
    /// The gear token cannot stand for it: weapongrp weapon_type 0 is parsed as shield
    /// (WeaponTypeParser.FromInterlude case 0), so the starter fists 244-252 (weapon_type 0, handness 3, bodypart 7)
    /// get gear token "hand" while LineageWarrior.int [3] is *_Dual_*; handness 7 (DUALFIST) is "dual" in gear
    /// and *_Hand_* in the .int (#2331). Gear without a weapon object (bare hands) keeps its token.
    /// Handness 6 (WT_THROW, Pawn.uc:30-41): Weapongrp_interlude.txt has 4 rows, 2507 Lizardspear, 4028 Giant Cannon,
    /// 5127 Dailaon Knife, 6917 Monster Only (Poison Sting). In Mobius CT0 Interlude they appear only as NPC
    /// <equipment rhand> (stats/npcs/*.xml), never in a drop, spoil or buylist, so a player pawn cannot wear them.
    /// LineageWarrior.int has no WaitAnimName[6] on any body: an equipped one throws naming body, item and slot.
    /// </summary>
    public static string Token(string controllerName, Gear gear, string token)
    {
        string body = BodyOf(controllerName);
        if (gear == null)
            return token;
        Weapon equipped = gear.EquippedRightHandWeapon != null ? gear.EquippedRightHandWeapon
            : gear.EquippedLeftHandWeapon != null ? gear.EquippedLeftHandWeapon
            : gear.EquippedLeftHandShield;
        if (equipped == null || string.IsNullOrEmpty(body) || !LineageWarriorAnimAlias.IsPlayerBody(body))
            return token;
        if (equipped.Weapongrp == null)
            throw new InvalidOperationException(
                "[LineageWarrior] body " + body + ": equipped weapon item " + equipped.Id +
                " has no weapongrp row (Weapongrp_interlude.txt): its body weapon token cannot be resolved");
        int handness = equipped.Weapongrp.Handness;
        if (!LineageWarriorAnimAlias.TryGetSlot(body, "WaitAnimName", handness, out string sequence))
            throw new InvalidOperationException(
                "[LineageWarrior] body " + body + ": LineageWarrior.int has no WaitAnimName[" + handness +
                "] for equipped weapon item " + equipped.Id + " (" + LineageWarriorAnimAlias.RelativePath + ")");
        string[] parts = sequence.Split('_');
        if (parts.Length != 3)
            throw new InvalidOperationException(
                "[LineageWarrior] body " + body + ": WaitAnimName[" + handness + "] names '" + sequence + "', not <slot>_<weapon>_<body>");
        string stance = parts[1].ToLowerInvariant();
        if (!LineageWarriorAnimAlias.TryWeaponIndex(stance, out int _))
            throw new InvalidOperationException(
                "[LineageWarrior] body " + body + ": WaitAnimName[" + handness + "] names '" + sequence + "' with unknown weapon '" + parts[1] + "'");
        return stance;
    }

}
