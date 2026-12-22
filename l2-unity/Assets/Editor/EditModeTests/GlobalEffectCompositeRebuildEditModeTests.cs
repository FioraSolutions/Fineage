using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class GlobalEffectCompositeRebuildEditModeTests
{
    const int ItTeleportSkillId = 1395;
    const string EffectFolder = "Assets/Resources/Data/Effects/it_teleport_v1";
    const string EffectName = "it_teleport_v1";

    [Test]
    public void Rebuilding_it_teleport_composite_keeps_global_effect_prefab_root_reference()
    {
        EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(
            EffectDatabase.GlobalEffectDatabasePath);
        Assert.NotNull(database);

        EffectDatabase.EffectData rowBefore = null;
        for (int i = 0; i < database.effects.Count; i++)
        {
            if (database.effects[i] != null && database.effects[i].id == ItTeleportSkillId)
            {
                rowBefore = database.effects[i];
                break;
            }
        }

        Assert.NotNull(rowBefore, "GlobalEffect row " + ItTeleportSkillId);
        Assert.NotNull(rowBefore.prefab, "prefab root before rebuild");

        string pathBefore = AssetDatabase.GetAssetPath(rowBefore.prefab);
        int instanceIdBefore = rowBefore.prefab.GetInstanceID();

        L2EffectGeneratorFolderBuilder.BuildResult result =
            L2EffectGeneratorFolderBuilder.CreateFromFolder(EffectFolder, EffectName, ItTeleportSkillId, true);
        for (int i = 0; i < result.LogLines.Count; i++)
        {
            Debug.Log("[L2EffectGenerator] " + result.LogLines[i]);
        }

        Assert.IsTrue(result.Success, result.ErrorMessage);

        database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabase.GlobalEffectDatabasePath);
        EffectDatabase.EffectData rowAfter = null;
        for (int i = 0; i < database.effects.Count; i++)
        {
            if (database.effects[i] != null && database.effects[i].id == ItTeleportSkillId)
            {
                rowAfter = database.effects[i];
                break;
            }
        }

        Assert.NotNull(rowAfter);
        Assert.NotNull(rowAfter.prefab, "prefab root after rebuild");

        string pathAfter = AssetDatabase.GetAssetPath(rowAfter.prefab);
        Assert.AreEqual(pathBefore, pathAfter, "GlobalEffect must keep the same prefab asset path after composite regen");
        Assert.AreEqual(instanceIdBefore, rowAfter.prefab.GetInstanceID(),
            "GlobalEffect must keep the same prefab asset reference after composite regen");

        EffectPrefabRoot.RequireSingleBaseEffect(rowAfter.prefab, ItTeleportSkillId, pathAfter);
    }
}