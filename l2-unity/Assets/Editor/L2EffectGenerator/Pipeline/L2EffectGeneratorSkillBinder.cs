#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class L2EffectGeneratorSkillBinder
{
    public const string EffectDatabaseAssetPath = EffectDatabase.GlobalEffectDatabasePath;

    public static bool TryBindComposite(
        int skillId,
        string compositePrefabPath,
        out string logLine,
        out string errorMessage)
    {
        logLine = null;
        errorMessage = null;

        if (skillId <= 0)
        {
            logLine = "skill bind skipped (no skill visual id)";
            return true;
        }

        if (string.IsNullOrWhiteSpace(compositePrefabPath))
        {
            errorMessage = "Composite prefab path is empty.";
            return false;
        }

        GameObject prefabRoot;
        try
        {
            prefabRoot = RequirePrefabRootAsset(compositePrefabPath, skillId);
        }
        catch (Exception exception)
        {
            errorMessage = exception.Message;
            return false;
        }

        EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabaseAssetPath);
        if (database == null || database.effects == null)
        {
            errorMessage = "Effect database not found: " + EffectDatabaseAssetPath;
            return false;
        }

        int refreshedSiblings = 0;
        string compositeName = prefabRoot.name;
        bool isBowVariant =
            compositeName.EndsWith("_bow_composite", StringComparison.OrdinalIgnoreCase) ||
            compositePrefabPath.IndexOf("/soul_N_bow/", StringComparison.OrdinalIgnoreCase) >= 0;
        if (isBowVariant)
        {
            logLine = "bow composite stays in weapon_shot.int, GlobalEffect.prefab unchanged: " +
                      compositePrefabPath;
            return true;
        }

        bool foundId = false;
        for (int i = 0; i < database.effects.Count; i++)
        {
            EffectDatabase.EffectData data = database.effects[i];
            if (data == null)
            {
                continue;
            }

            bool sameId = data.id == skillId;
            bool sameCompositeName = data.prefab != null &&
                string.Equals(data.prefab.name, compositeName, StringComparison.OrdinalIgnoreCase);
            if (sameId)
            {
                data.prefab = prefabRoot;
                if (string.IsNullOrWhiteSpace(data.comment))
                {
                    data.comment = PathFileName(compositePrefabPath);
                }

                foundId = true;
                continue;
            }

            if (sameCompositeName)
            {
                data.prefab = prefabRoot;
                refreshedSiblings++;
            }
        }

        if (!foundId)
        {
            EffectSettings settings = AssetDatabase.LoadAssetAtPath<EffectSettings>(
                "Assets/Scripts/Database/Effects/Data/Settings/Effect1177.asset");
            var row = new EffectDatabase.EffectData
            {
                id = skillId,
                prefab = prefabRoot,
                useWeaponShot = false,
                spiritShot = false,
                comment = PathFileName(compositePrefabPath),
                settings = settings,
                ignoreFlightTimeForCast = false
            };
            database.effects.Add(row);
            logLine = "created GlobalEffect row skill " + skillId +
                      " prefab root -> " + compositePrefabPath +
                      (refreshedSiblings > 0
                          ? " (refreshed " + refreshedSiblings + " sibling row(s))"
                          : string.Empty);
        }
        else
        {
            logLine = "updated GlobalEffect row skill " + skillId +
                      " prefab root -> " + compositePrefabPath +
                      (refreshedSiblings > 0
                          ? " (refreshed " + refreshedSiblings + " sibling row(s))"
                          : string.Empty);
        }

        EditorUtility.SetDirty(database);
        AssetDatabase.SaveAssets();
        return true;
    }

    public static bool TryBindAliases(
        int[] skillIds,
        string compositePrefabPath,
        out string logLine,
        out string errorMessage)
    {
        logLine = null;
        errorMessage = null;
        if (skillIds == null || skillIds.Length == 0)
        {
            logLine = "alias bind skipped (no skill ids)";
            return true;
        }

        int ok = 0;
        for (int i = 0; i < skillIds.Length; i++)
        {
            if (!TryBindComposite(skillIds[i], compositePrefabPath, out string oneLog, out string oneErr))
            {
                errorMessage = oneErr;
                return false;
            }

            ok++;
            if (!string.IsNullOrEmpty(oneLog))
            {
                Debug.Log("[L2EffectGenerator] " + oneLog);
            }
        }

        logLine = "alias-bound " + ok + " skill id(s) -> " + compositePrefabPath;
        return true;
    }

    public const int EnterEventIdBase = 991000;
    public const string EnterEventSettingsPath =
        "Assets/Scripts/Database/Effects/Data/Settings/EnterEvent.asset";

    public static bool TryEnsureEnterEvent(
        string effectClass,
        string compositePrefabPath,
        out string logLine,
        out string errorMessage)
    {
        logLine = null;
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(effectClass))
        {
            errorMessage = "Enter event effect class is empty.";
            return false;
        }

        GameObject prefabRoot;
        try
        {
            prefabRoot = RequirePrefabRootAsset(compositePrefabPath, EnterEventIdBase);
        }
        catch (Exception exception)
        {
            errorMessage = exception.Message;
            return false;
        }

        EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabaseAssetPath);
        if (database == null || database.effects == null)
        {
            errorMessage = "Effect database not found: " + EffectDatabaseAssetPath;
            return false;
        }

        EffectSettings settings = AssetDatabase.LoadAssetAtPath<EffectSettings>(EnterEventSettingsPath);
        string comment = EnterEventTable.EffectCommentPrefix + effectClass;
        EffectDatabase.EffectData row = null;
        int nextId = EnterEventIdBase + 1;
        for (int i = 0; i < database.effects.Count; i++)
        {
            EffectDatabase.EffectData data = database.effects[i];
            if (data == null)
                continue;
            if (data.id >= EnterEventIdBase && data.id < EnterEventIdBase + 1000 && data.id >= nextId)
                nextId = data.id + 1;
            if (string.Equals(data.comment, comment, StringComparison.Ordinal))
                row = data;
        }

        if (row == null)
        {
            row = new EffectDatabase.EffectData();
            row.id = nextId;
            row.comment = comment;
            database.effects.Add(row);
        }

        row.prefab = prefabRoot;
        row.useWeaponShot = false;
        row.spiritShot = false;
        row.ignoreFlightTimeForCast = true;
        if (settings != null)
            row.settings = settings;

        EditorUtility.SetDirty(database);
        AssetDatabase.SaveAssets();
        logLine = "EnterEventgrp row id=" + row.id + " " + comment + " -> " + compositePrefabPath;
        return true;
    }

    static GameObject RequirePrefabRootAsset(string compositePrefabPath, int globalEffectRowId)
    {
        string normalized = compositePrefabPath.Replace('\\', '/').Trim();
        GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(normalized);
        if (prefabRoot == null)
        {
            throw new InvalidOperationException(
                "[L2EffectGenerator] composite prefab root not found globalEffectRowId=" +
                globalEffectRowId + " path=" + normalized);
        }

        EffectPrefabRoot.RequireSingleBaseEffect(prefabRoot, globalEffectRowId, normalized);
        return prefabRoot;
    }

    private static string PathFileName(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
        {
            return string.Empty;
        }

        int slash = Math.Max(assetPath.LastIndexOf('/'), assetPath.LastIndexOf('\\'));
        return slash >= 0 ? assetPath.Substring(slash + 1) : assetPath;
    }
}
#endif