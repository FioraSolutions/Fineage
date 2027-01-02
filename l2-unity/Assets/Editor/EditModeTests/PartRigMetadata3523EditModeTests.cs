using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #3523 — LineageAccessory headgear / hat meshes without Bip01* bones must be indexed as
/// <see cref="PartRigClass.IndependentAttachedSkeleton"/> with explicit head attachment metadata.
/// </summary>
public sealed class PartRigMetadata3523EditModeTests
{
    [TearDown]
    public void TearDown()
    {
        PartRigMetadata.ClearTestOverride();
        PartRigMetadata.ResetCache();
    }

    [TestCase("MFighter_pledge_cap2_m001_a")]
    [TestCase("MFighter_partymask_m000_a")]
    [TestCase("MFighter_santas_cap_m002_a")]
    [TestCase("MFighter_cat_ear_m000_a")]
    [TestCase("MFighter_crown_m001_a")]
    public void Real_metadata_indexes_accessory_meshes_as_independent_head_attachments(string meshKey)
    {
        PartRigMetadata.ClearTestOverride();
        PartRigMetadata.ResetCache();

        Assert.IsTrue(PartRigMetadata.TryGetPart(meshKey, out PartRigEntry entry), meshKey + " missing from part_rig_metadata.json");
        Assert.AreEqual(PartRigClass.IndependentAttachedSkeleton, entry.RigClass);
        Assert.AreEqual(PartAttachmentTarget.Head, entry.AttachmentTarget);
        Assert.AreEqual("Bip01_head", entry.attachParentBone);
        Assert.IsFalse(entry.rootWeightedToHead);
        Assert.IsNotNull(entry.attachPos);
        Assert.AreEqual(3, entry.attachPos.Length);
        Assert.IsNotNull(entry.attachRot);
        Assert.AreEqual(4, entry.attachRot.Length);
    }

    [Test]
    public void SkinnedMeshSync_binds_real_pledge_cap_under_Bip01_head_without_error()
    {
        PartRigMetadata.ClearTestOverride();
        PartRigMetadata.ResetCache();

        const string animPath = "Assets/Resources/Data/Animations/Fighter/MFighter/MFighter_anim_player.prefab";
        const string capPath = "Assets/Resources/Data/Animations/LineageAccessory/MFighter_pledge_cap2_m001_a.prefab";

        var animPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(animPath);
        var capPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(capPath);
        Assert.IsNotNull(animPrefab, "missing " + animPath);
        Assert.IsNotNull(capPrefab, "missing " + capPath);

        var rigRoot = new GameObject("rig_3523_pledge_cap");
        try
        {
            var anim = Object.Instantiate(animPrefab, rigRoot.transform);
            anim.name = "MFighter_anim";
            var sync = anim.GetComponentInChildren<SkinnedMeshSync>(true);
            Assert.IsNotNull(sync);
            sync.CaptureAnimRestPose();

            var cap = Object.Instantiate(capPrefab, rigRoot.transform);
            cap.name = "MFighter_pledge_cap2_m001_a";

            Transform head = FindBone(sync.transform, "Bip01_head");
            Assert.IsNotNull(head, "anim skeleton must have Bip01_head");

            var smr = cap.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(smr, "pledge cap prefab must include SkinnedMeshRenderer");

            Assert.DoesNotThrow(() => sync.SyncMesh());

            bool hasBip = false;
            foreach (Transform b in smr.bones)
            {
                if (b != null && b.name.StartsWith("Bip01", System.StringComparison.OrdinalIgnoreCase))
                    hasBip = true;
            }
            Assert.IsFalse(hasBip, "accessory mesh must not bind to Bip01* source bones");

            Assert.IsTrue(
                PartRigMetadata.TryGetPart("MFighter_pledge_cap2_m001_a", out PartRigEntry meta),
                "metadata must be loaded for pledge cap");

            Transform chainRoot = smr.rootBone;
            Assert.IsNotNull(chainRoot);
            Assert.AreSame(head, chainRoot.parent, "independent accessory root proxy must parent under Bip01_head");
            AssertVector3Near(meta.AttachPosition, chainRoot.localPosition, 1e-3f, "chain root localPosition vs metadata attachPos");
            Assert.Less(Quaternion.Angle(meta.AttachRotation, chainRoot.localRotation), 0.15f, "chain root localRotation vs metadata attachRot");
        }
        finally
        {
            Object.DestroyImmediate(rigRoot);
        }
    }

    static void AssertVector3Near(Vector3 expected, Vector3 actual, float tol, string label)
    {
        Assert.LessOrEqual(
            Vector3.Distance(expected, actual),
            tol,
            label + ": expected " + expected.ToString("F4") + " got " + actual.ToString("F4"));
    }

    static Transform FindBone(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.Replace(' ', '_').Equals(name, System.StringComparison.OrdinalIgnoreCase))
                return t;
        }
        return null;
    }
}