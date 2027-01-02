using System;
using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;

public static partial class NetGearSession
{
    static void WarnBlocked(string reason)
    {
        if (_lastBlock == reason)
            return;
        _lastBlock = reason;
        UnityEngine.Debug.Log("[Net] inventory apply blocked by: " + reason);
    }

    static void OverlayUserInfo(PlayerInfoInterlude info, NetUserInfo user)
    {
        if (info.Identity == null || info.Appearance == null || info.Stats == null)
            return;

        int previousClass = info.Identity.PlayerClass;
        bool templateChanged = previousClass != user.ClassId;
        info.Identity.PlayerClass = user.ClassId;
        // Prefer race from UserInfo (server). Never invent via incomplete class→race maps
        // that historically fell through to DarkElf for 3rd professions (e.g. Archmage=94).
        if (user.Race >= 0 && user.Race <= (int)CharacterRace.Dwarf)
            info.Appearance.Race = user.Race;
        if (user.Sex == 0 || user.Sex == 1)
            info.Appearance.Sex = user.Sex;
        bool mage = CharacterClassParser.IsMage(user.ClassId);
        info.Appearance.BaseClass = mage ? (int)BaseClass.MMagic : (int)BaseClass.Fighter;
        if (!string.IsNullOrEmpty(user.Name))
            info.Identity.Name = user.Name;
        // Live speed only. Copying it into BaseRunSpeed made current/authored stay 1
        // after Dash, so the clip no longer matched the buffed move (#1852).
        PawnMoveSpeed.Apply(info.Stats, user.RunSpeed, user.WalkSpeed, templateChanged);

        info.Appearance.Running = user.Running;
        info.Identity.IsRunning = user.Running;
        if (user.HasClan)
            info.Identity.ClanId = user.ClanId;
        if (user.HasSocial)
        {
            info.Identity.ClanCrestId = user.ClanCrestId;
            info.Identity.AllyCrestId = user.AllyCrestId;
            NetClanBook.Shared.SetLocalClanPrivileges(user.ClanPrivileges);
            L2InterludeCrestRegistry.EnsureRequested(user.ClanCrestId, user.AllyCrestId);
            PlayerEntity playerEntity = DomainPacketServices.LocalPlayer;
            if (playerEntity != null && info.Identity != null && playerEntity.Identity != null
                && playerEntity.Identity.Id == info.Identity.Id)
            {
                Gear gear = playerEntity.GetComponent<Gear>();
                gear?.RefreshPledgeShieldCrestBindings();
            }
        }
        if (user.HasPaperdoll)
            ApplyUserPaperdoll(info.Appearance, user.Paperdoll);

        if (user.HasVitals)
        {
            if (user.Level > 0)
                info.Stats.Level = user.Level;
            if (user.MaxHp > 0)
                info.Stats.MaxHp = user.MaxHp;
            if (user.MaxMp > 0)
                info.Stats.MaxMp = user.MaxMp;
            if (user.MaxCp > 0)
                info.Stats.MaxCp = user.MaxCp;
            info.Stats.Exp = user.Exp;
            info.Stats.Sp = user.Sp;
            if (info.Status != null)
            {
                if (user.MaxHp > 0 || user.CurHp > 0)
                    info.Status.SetHp(user.CurHp);
                if (user.MaxMp > 0 || user.CurMp > 0)
                    info.Status.SetMp(user.CurMp);
                info.Status.Cp = user.CurCp;
                PlayerResourceCaps.ReconcilePlayerVitals(info.Stats, info.Status);
            }
        }

        if (user.HasStats)
        {
            info.Stats.Str = user.Str;
            info.Stats.Dex = user.Dex;
            info.Stats.Con = user.Con;
            info.Stats.Int = user.Int;
            info.Stats.Wit = user.Wit;
            info.Stats.Men = user.Men;
            info.Stats.PAtk = user.PAtk;
            info.Stats.MAtk = user.MAtk;
            info.Stats.PDef = user.PDef;
            info.Stats.MDef = user.MDef;
            info.Stats.PAtkSpd = user.PAtkSpd;
            if (user.PAtkSpd > 0)
                info.Stats.BasePAtkSpeed = user.PAtkSpd;
            info.Stats.MAtkSpd = user.MAtkSpd;
            info.Stats.PAccuracy = user.Accuracy;
            info.Stats.PEvasion = user.Evasion;
            info.Stats.PCritical = user.CritRate;
            info.Stats.MaxExp = LevelServer.GetExp(info.Stats.Level + 1);
        }

        // Weight travels on UserInfo with the combat sheet; apply whenever we have a Stats bag.
        info.Stats.CurrWeight = user.CurrWeight;
        info.Stats.MaxWeight = user.MaxWeight;
        info.Stats.Karma = user.Karma;
        if (user.HasRecommendations)
        {
            info.Stats.RecomLeft = user.RecomLeft;
            info.Stats.RecomHave = user.RecomHave;
        }
        if (info.Status != null)
            info.Status.PvpFlag = user.PvpFlag;

        PlayerPawnCollisionApply.Ensure(info.Appearance, user.ClassId, user.Sex);
    }
}
