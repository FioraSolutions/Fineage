using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Refs #2982 PR1: regen must not corrupt launch-backed composites (skill 35 whole-tree parity).</summary>
public sealed class L2EffectGeneratorCompositeRebake2982EditModeTests
{
    const int SkillVisualId = 35;
    const string EffectName = "m_u000_c_v35";
    const string SourceRoot = "Assets/Resources/Data/Effects/m_u000_c_v35";
    const string ScratchRoot = "Assets/Editor/EditModeTests/_scratch2982/m_u000_c_v35";

    [TearDown]
    public void TearDown()
    {
        TearDownScratchPath(ScratchRoot);
        TearDownScratchPath("Assets/Editor/EditModeTests/_scratch2982/bl_berserker_spirit_v1062");
        TearDownScratchPath("Assets/Editor/EditModeTests/_scratch2982/m_u003_a_v1090");
    }

    [Test]
    public void Rebake_skill_35_in_scratch_matches_committed_whole_tree()
    {
        AssertRebakeMatchesCommitted(SourceRoot, ScratchRoot, EffectName, SkillVisualId);
    }

    [Test]
    public void Rebake_berserker_1062_in_scratch_matches_committed_whole_tree()
    {
        const string root = "Assets/Resources/Data/Effects/bl_berserker_spirit_v1062";
        const string scratch = "Assets/Editor/EditModeTests/_scratch2982/bl_berserker_spirit_v1062";
        AssertRebakeMatchesCommitted(root, scratch, "bl_berserker_spirit_v1062", 1062);
    }

    [Test]
    public void Rebake_vampiric_1090_in_scratch_matches_committed_whole_tree()
    {
        const string root = "Assets/Resources/Data/Effects/m_u003_a_v1090";
        const string scratch = "Assets/Editor/EditModeTests/_scratch2982/m_u003_a_v1090";
        AssertRebakeMatchesCommitted(root, scratch, "m_u003_a_v1090", 1090);
    }

    void AssertRebakeMatchesCommitted(string sourceRoot, string scratchRoot, string effectName, int skillVisualId)
    {
        TearDownScratchPath(scratchRoot);
        CopyEffectTree(sourceRoot, scratchRoot);
        AssetDatabase.Refresh();

        string expected = SnapshotEffectTree(sourceRoot);

        L2EffectGeneratorFolderBuilder.BuildResult result =
            L2EffectGeneratorFolderBuilder.CreateFromFolder(
                scratchRoot,
                effectName,
                skillVisualId,
                bindToGlobalEffect: false);
        for (int i = 0; i < result.LogLines.Count; i++)
        {
            Debug.Log("[L2EffectGenerator] " + result.LogLines[i]);
        }

        Assert.IsTrue(result.Success, result.ErrorMessage);
        string actual = SnapshotEffectTree(scratchRoot);
        Assert.AreEqual(
            expected,
            actual,
            "Rebake must match committed prefabs (composite parts, timing, emitters, sorting).");
    }

    static void TearDownScratchPath(string scratchRoot)
    {
        if (!AssetDatabase.IsValidFolder(scratchRoot))
        {
            return;
        }

        FileUtil.DeleteFileOrDirectory(scratchRoot);
        FileUtil.DeleteFileOrDirectory(scratchRoot + ".meta");
        string parent = Path.GetDirectoryName(scratchRoot)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(parent))
        {
            FileUtil.DeleteFileOrDirectory(parent + ".meta");
        }

        AssetDatabase.Refresh();
    }

    static void CopyEffectTree(string sourceRoot, string destRoot)
    {
        if (!AssetDatabase.IsValidFolder(sourceRoot))
        {
            Assert.Fail("Missing source effect folder: " + sourceRoot);
        }

        string parent = Path.GetDirectoryName(destRoot)?.Replace('\\', '/');
        string leaf = Path.GetFileName(destRoot);
        if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(leaf))
        {
            Assert.Fail("Invalid scratch path: " + destRoot);
        }

        if (!AssetDatabase.IsValidFolder(parent))
        {
            string grand = Path.GetDirectoryName(parent)?.Replace('\\', '/');
            string parentLeaf = Path.GetFileName(parent);
            if (!AssetDatabase.IsValidFolder(grand))
            {
                AssetDatabase.CreateFolder(
                    Path.GetDirectoryName(grand)?.Replace('\\', '/'),
                    Path.GetFileName(grand));
            }

            AssetDatabase.CreateFolder(grand, parentLeaf);
        }

        if (!AssetDatabase.CopyAsset(sourceRoot, destRoot))
        {
            Assert.Fail("AssetDatabase.CopyAsset failed: " + sourceRoot + " -> " + destRoot);
        }
    }

    static string SnapshotEffectTree(string assetRoot)
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { assetRoot });
        System.Array.Sort(guids, (a, b) =>
            string.CompareOrdinal(AssetDatabase.GUIDToAssetPath(a), AssetDatabase.GUIDToAssetPath(b)));

        var lines = new List<string>(guids.Length * 8);
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                continue;
            }

            lines.Add("prefab\t" + path);
            CompositeEffectV2 composite = prefab.GetComponent<CompositeEffectV2>();
            if (composite != null)
            {
                AppendCompositeSnapshot(lines, composite);
            }

            ParticleGroupV2[] groups = prefab.GetComponentsInChildren<ParticleGroupV2>(true);
            System.Array.Sort(groups, (a, b) => string.CompareOrdinal(a.name, b.name));
            for (int g = 0; g < groups.Length; g++)
            {
                AppendParticleGroupSnapshot(lines, groups[g]);
            }

            Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
            System.Array.Sort(renderers, (a, b) => string.CompareOrdinal(a.name, b.name));
            for (int ri = 0; ri < renderers.Length; ri++)
            {
                Renderer renderer = renderers[ri];
                if (renderer == null)
                {
                    continue;
                }

                lines.Add("  renderer_sort\t" + renderer.name + "\t" + renderer.sortingOrder);
            }
        }

        return string.Join("\n", lines);
    }

    static void AppendCompositeSnapshot(List<string> lines, CompositeEffectV2 composite)
    {
        SerializedObject so = new SerializedObject(composite);
        SerializedProperty parts = so.FindProperty("_v2Parts");
        if (parts == null || !parts.isArray)
        {
            lines.Add("  composite\t(no _v2Parts)");
            return;
        }

        lines.Add("  composite\tparts=" + parts.arraySize);
        for (int i = 0; i < parts.arraySize; i++)
        {
            SerializedProperty elem = parts.GetArrayElementAtIndex(i);
            lines.Add("    part\t" + i + "\t" + elem.managedReferenceFullTypename);
            AppendSerializedPropertyTree(lines, elem, "      ");
            SerializedProperty prefab = elem.FindPropertyRelative("prefab");
            if (prefab != null)
            {
                string prefabPath = prefab.objectReferenceValue != null
                    ? AssetDatabase.GetAssetPath(prefab.objectReferenceValue)
                    : "(null)";
                int leaf = prefabPath.LastIndexOf('/');
                string rel = leaf >= 0 ? prefabPath.Substring(leaf + 1) : prefabPath;
                lines.Add("      prefab_leaf\t" + rel);
            }
        }
    }

    static void AppendParticleGroupSnapshot(List<string> lines, ParticleGroupV2 group)
    {
        SerializedObject so = new SerializedObject(group);
        lines.Add("  emitter\t" + group.name);
        AppendField(lines, so, "_startDelay");
        AppendField(lines, so, "_countPerSecond");
        AppendField(lines, so, "_maxCount");
        AppendField(lines, so, "_automaticInitialSpawning");
        AppendField(lines, so, "_duration");
        AppendField(lines, so, "_hasFixedDuration");
        AppendField(lines, so, "_respawnDeadParticles");
        AppendField(lines, so, "_stretchParticleLifeToWindow");
        AppendField(lines, so, "_hostOwnedEmission");
    }

    static void AppendField(List<string> lines, SerializedObject so, string propertyName)
    {
        SerializedProperty prop = so.FindProperty(propertyName);
        if (prop == null)
        {
            return;
        }

        lines.Add("    " + propertyName + "\t" + SerializedPropertyValue(prop));
    }

    static void AppendSerializedPropertyTree(List<string> lines, SerializedProperty prop, string indent)
    {
        SerializedProperty iterator = prop.Copy();
        SerializedProperty end = iterator.GetEndProperty();
        if (iterator.NextVisible(true))
        {
            do
            {
                if (SerializedProperty.EqualContents(iterator, end))
                {
                    break;
                }

                if (iterator.name == "prefab")
                {
                    continue;
                }

                if (iterator.propertyType == SerializedPropertyType.ObjectReference)
                {
                    continue;
                }

                lines.Add(indent + iterator.propertyPath + "\t" + SerializedPropertyValue(iterator));
            }
            while (iterator.NextVisible(false));
        }
    }

    static string SerializedPropertyValue(SerializedProperty prop)
    {
        switch (prop.propertyType)
        {
            case SerializedPropertyType.Integer:
                return prop.intValue.ToString();
            case SerializedPropertyType.Boolean:
                return prop.boolValue ? "1" : "0";
            case SerializedPropertyType.Float:
                return prop.floatValue.ToString("R");
            case SerializedPropertyType.String:
                return prop.stringValue ?? string.Empty;
            case SerializedPropertyType.Enum:
                return prop.enumValueIndex.ToString();
            default:
                return prop.propertyType.ToString();
        }
    }
}