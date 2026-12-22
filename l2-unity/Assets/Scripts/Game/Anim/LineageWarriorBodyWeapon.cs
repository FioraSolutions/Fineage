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
        Weapon equipped = EquippedWeapon(gear);
        if (equipped == null || string.IsNullOrEmpty(body))
            return token;
        return BodyToken(body, equipped.Id, equipped.Weapongrp);
    }

    /// <summary>
    /// The weapon the pawn holds for its stance: right hand, else left-hand weapon (bow, dual off-hand), else shield.
    /// Null for no gear or bare hands.
    /// </summary>
    public static Weapon EquippedWeapon(Gear gear)
    {
        if (gear == null)
            return null;
        return gear.EquippedRightHandWeapon != null ? gear.EquippedRightHandWeapon
            : gear.EquippedLeftHandWeapon != null ? gear.EquippedLeftHandWeapon
            : gear.EquippedLeftHandShield;
    }

    /// <summary>
    /// Pawn.WeaponType index into LineageWarrior.int locomotion / attack slots
    /// (WaitAnimName, Atk01AnimName, …). Interlude shield rows carry weapongrp handness 0, but a pawn wearing only a
    /// shield uses <c>WT_1HS</c> (1), same as sword+shield — see skill-weapon-conditions.tsv (SHIELD/lhand → 1HS).
    /// </summary>
    public static int PawnWeaponIndex(Weapongrp weapongrp)
    {
        if (weapongrp == null)
            throw new ArgumentNullException(nameof(weapongrp));
        // Starter fists share weapon_type 0 but use handness 3 (WaitAnimName[3] = Dual); only lhand shields use handness 0.
        if (weapongrp.Handness == 0 && weapongrp.WeaponType == WeaponType.shield)
            return 1;
        return weapongrp.Handness;
    }

    /// <summary>
    /// Body stance token of player body <paramref name="body"/> holding weapon item <paramref name="itemId"/>:
    /// weapon part of LineageWarrior.int WaitAnimName[<see cref="PawnWeaponIndex"/>] (see <see cref="Token"/>).
    /// </summary>
    public static string BodyToken(string body, int itemId, Weapongrp weapongrp)
    {
        if (!LineageWarriorAnimAlias.IsPlayerBody(body))
            throw new InvalidOperationException(
                "[LineageWarrior] '" + body + "' is not a LineageWarrior.int player body: weapon item " + itemId + " has no body stance token");
        if (weapongrp == null)
            throw new InvalidOperationException(
                "[LineageWarrior] body " + body + ": equipped weapon item " + itemId +
                " has no weapongrp row (Weapongrp_interlude.txt): its body weapon token cannot be resolved");
        int handness = PawnWeaponIndex(weapongrp);
        if (!LineageWarriorAnimAlias.TryGetSlot(body, "WaitAnimName", handness, out string sequence))
            throw new InvalidOperationException(
                "[LineageWarrior] body " + body + ": LineageWarrior.int has no WaitAnimName[" + handness +
                "] for equipped weapon item " + itemId + " (" + LineageWarriorAnimAlias.RelativePath + ")");
        string[] parts = sequence.Split('_');
        if (parts.Length != 3)
            throw new InvalidOperationException(
                "[LineageWarrior] body " + body + ": WaitAnimName[" + handness + "] names '" + sequence + "', not <slot>_<weapon>_<body>");
        return LineageWarriorAnimAlias.CanonicalWeaponToken(parts[1]);
    }

    /// <summary>weapongrp handness of DUALFIST weapons (75 items, all weapon_type 5).</summary>
    public const int DualfistHandness = 7;

    /// <summary>
    /// SpAtk skill-phase weapon suffix for weapon item <paramref name="itemId"/>: handness 7 (DUALFIST) uses the
    /// LineageWarrior.int index-7 token "dualfist"; any other handness keeps the pawn's body/normal-attack token
    /// <paramref name="bodyToken"/> (Lineage2Elbera docs/character-pipeline.md 7.4).
    /// </summary>
    public static string SpAtkToken(string bodyToken, int itemId, Weapongrp weapongrp)
    {
        if (weapongrp == null)
            throw new InvalidOperationException(
                "[SkillAnimation] equipped weapon item " + itemId +
                " has no weapongrp row (Weapongrp_interlude.txt): its SpAtk weapon suffix cannot be resolved");
        return weapongrp.Handness == DualfistHandness ? "dualfist" : bodyToken;
    }
}
