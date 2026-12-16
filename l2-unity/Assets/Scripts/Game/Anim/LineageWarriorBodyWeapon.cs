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

    public static string Token(string controllerName, Gear gear, string token)
    {
        string body = BodyOf(controllerName);
        return token; // RED-PROOF ONLY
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
        if (equipped.Weapongrp.Handness != LineageWarriorAnimAlias.WeaponDualFist)
            return token;
        if (!LineageWarriorAnimAlias.TryGetSlot(body, "WaitAnimName", LineageWarriorAnimAlias.WeaponDualFist, out string sequence))
            throw new InvalidOperationException(
                "[LineageWarrior] body " + body + ": LineageWarrior.int has no WaitAnimName[7] (" + LineageWarriorAnimAlias.RelativePath + ")");
        string[] parts = sequence.Split('_');
        if (parts.Length != 3)
            throw new InvalidOperationException(
                "[LineageWarrior] body " + body + ": WaitAnimName[7] names '" + sequence + "', not <slot>_<weapon>_<body>");
        string stance = parts[1].ToLowerInvariant();
        if (!LineageWarriorAnimAlias.TryWeaponIndex(stance, out int _))
            throw new InvalidOperationException(
                "[LineageWarrior] body " + body + ": WaitAnimName[7] names '" + sequence + "' with unknown weapon '" + parts[1] + "'");
        return stance;
    }

}
