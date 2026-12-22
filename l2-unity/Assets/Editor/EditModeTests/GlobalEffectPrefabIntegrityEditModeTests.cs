using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class GlobalEffectPrefabIntegrityEditModeTests
{
    const string DatabasePath = EffectDatabase.GlobalEffectDatabasePath;

    [Test]
    public void Every_non_weapon_shot_row_resolves_prefab_without_missing_script()
    {
        EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(DatabasePath);
        Assert.NotNull(database, "GlobalEffect database at " + DatabasePath);
        Assert.NotNull(database.effects, "effects list");

        string fullYamlPath = Path.GetFullPath(DatabasePath);

        for (int i = 0; i < database.effects.Count; i++)
        {
            EffectDatabase.EffectData row = database.effects[i];
            if (row == null || row.useWeaponShot)
            {
                continue;
            }

            Assert.NotNull(row.prefab,
                "GlobalEffect id=" + row.id + " comment=" + row.comment +
                " prefab root is null database=" + DatabasePath);

            string prefabPath = AssetDatabase.GetAssetPath(row.prefab);
            Assert.IsFalse(string.IsNullOrEmpty(prefabPath),
                "GlobalEffect id=" + row.id + " prefab root has no asset path database=" + DatabasePath);

            BaseEffect playable = EffectPrefabRoot.RequireSingleBaseEffect(row.prefab, row.id, prefabPath);
            Assert.NotNull(playable);

            int missingScripts = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(row.prefab);
            Assert.AreEqual(0, missingScripts,
                "GlobalEffect id=" + row.id + " prefab path=" + prefabPath +
                " has missing script(s) database=" + fullYamlPath);
        }
    }
}