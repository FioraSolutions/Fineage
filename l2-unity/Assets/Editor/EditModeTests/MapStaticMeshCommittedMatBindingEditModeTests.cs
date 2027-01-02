using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2842: committed canonical materials must replace FBX URP Lit forks even when slots are non-null;
/// map-actor <c>Skins[]</c> overrides win over the props default.
/// </summary>
public sealed class MapStaticMeshCommittedMatBindingEditModeTests
{
    const string TreeLeafShader = "L2/World/TreeLeafModulate2X";
    const string MotherTreeMeshRef = "oren_tree_s.Elf_Colors.oren_elf_worldtree1";
    const string MotherTreeFbx =
        "Assets/Resources/Data/StaticMeshes/Oren_tree_S/oren_elf_worldtree1.fbx";
    const string MotherTreeCanonicalLeaf =
        "Assets/Resources/Data/Textures/oren_tree_t/Materials/oren_elf_worldtree1_leaf_1.mat";
    const string MotherTreeUrpForkLeaf =
        "Assets/Resources/Data/StaticMeshes/Oren_tree_S/Materials/oren_elf_worldtree1_leaf_1.mat";

    const string SpeakingTreeMeshRef = "speaking_tree_s.splandtree1";
    const string SpeakingTreeFbx =
        "Assets/Resources/Data/StaticMeshes/speaking_tree_s/splandtree1.fbx";
    const string SpeakingTreeDefaultLeafUe = "speaking_tree_t.tree.msleaf1_1";
    const string SpeakingTreeCanonicalLeaf =
        "Assets/Resources/Data/Textures/speaking_tree_t/Materials/msleaf1_1.mat";

    [Test]
    public void Canonical_TreeLeafModulate2X_replaces_UrpLit_fork_when_all_slots_are_non_null()
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(MotherTreeFbx);
        Assert.IsNotNull(fbx, MotherTreeFbx);
        var urpFork = AssetDatabase.LoadAssetAtPath<Material>(MotherTreeUrpForkLeaf);
        Assert.IsNotNull(urpFork, MotherTreeUrpForkLeaf);
        Assert.IsTrue(L2StaticMeshCommittedMatBinding.IsStaticMeshesPackageUrpLitFork(urpFork));

        GameObject instance = Object.Instantiate(fbx);
        try
        {
            var renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
            Assert.IsNotEmpty(renderers);
            foreach (MeshRenderer mr in renderers)
            {
                Material[] slots = mr.sharedMaterials;
                Assert.IsNotEmpty(slots);
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = urpFork;
                mr.sharedMaterials = slots;
            }

            L2StaticMeshActorMaterialSlots.AssignMissingSlots(instance, MotherTreeFbx, MotherTreeMeshRef);

            Material canonical = AssetDatabase.LoadAssetAtPath<Material>(MotherTreeCanonicalLeaf);
            Assert.IsNotNull(canonical);
            Assert.AreEqual(TreeLeafShader, canonical.shader.name);
            bool foundLeaf = false;
            foreach (MeshRenderer mr in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                foreach (Material m in mr.sharedMaterials)
                {
                    if (m != canonical)
                        continue;
                    foundLeaf = true;
                    Assert.AreEqual(TreeLeafShader, m.shader.name);
                }
            }
            Assert.IsTrue(foundLeaf, "Mother Tree leaf slot must bind canonical TreeLeafModulate2X material.");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Actor_skin_override_is_preserved_not_replaced_by_props_default()
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(SpeakingTreeFbx);
        Assert.IsNotNull(fbx, SpeakingTreeFbx);
        var urpFork = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Resources/Data/StaticMeshes/speaking_tree_s/Materials/msleaf1_1.mat");
        if (urpFork == null || !L2StaticMeshCommittedMatBinding.IsStaticMeshesPackageUrpLitFork(urpFork))
            urpFork = AssetDatabase.LoadAssetAtPath<Material>(MotherTreeUrpForkLeaf);
        Assert.IsNotNull(urpFork);
        Assert.IsTrue(L2StaticMeshCommittedMatBinding.IsStaticMeshesPackageUrpLitFork(urpFork));

        Material overrideLeaf = AssetDatabase.LoadAssetAtPath<Material>(MotherTreeCanonicalLeaf);
        Assert.IsNotNull(overrideLeaf);

        GameObject instance = Object.Instantiate(fbx);
        try
        {
            foreach (MeshRenderer mr in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] slots = mr.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = urpFork;
                mr.sharedMaterials = slots;
            }

            var overrides = new Dictionary<int, string>
            {
                { 2, "oren_tree_t.oren_elf_worldtree1_leaf_1" },
            };
            L2StaticMeshActorMaterialSlots.AssignMissingSlots(
                instance,
                SpeakingTreeFbx,
                SpeakingTreeMeshRef,
                overrides);

            foreach (MeshRenderer mr in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] slots = mr.sharedMaterials;
                Assert.GreaterOrEqual(slots.Length, 3);
                Assert.AreSame(overrideLeaf, slots[2], "Actor Skins(2) override must not be replaced by props default.");
                Assert.AreNotSame(
                    AssetDatabase.LoadAssetAtPath<Material>(SpeakingTreeCanonicalLeaf),
                    slots[2],
                    "Props-default msleaf1_1 must not win over explicit Skins override.");
            }
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Mother_tree_props_resolve_under_StaticMesh_and_point_at_tree_leaf_role()
    {
        string props = L2StaticMeshActorMaterialSlots.ResolvePropsPath(MotherTreeFbx, MotherTreeMeshRef);
        Assert.IsTrue(props.Replace('\\', '/').Contains("/Oren_tree_S/StaticMesh/oren_elf_worldtree1.props.txt"),
            "props path: " + props);
        var refs = L2StaticMeshActorMaterialSlots.ParseMaterialRefs(File.ReadAllText(props));
        Assert.AreEqual(2, refs.Count);
        Material committed = L2StaticMeshCommittedMatBinding.LoadCommittedMaterial(refs[1]);
        Assert.IsNotNull(committed);
        Assert.AreEqual(MotherTreeCanonicalLeaf, AssetDatabase.GetAssetPath(committed).Replace('\\', '/'));
        Assert.AreEqual(TreeLeafShader, committed.shader.name);
        L2StaticMeshCommittedMatBinding.RequireTreeLeafShader(committed, MotherTreeMeshRef, 1, refs[1]);
    }

    [Test]
    public void Mother_tree_urp_lit_fork_upgrades_to_TreeLeaf_via_runtime_rebuild_hierarchy()
    {
        var urpFork = AssetDatabase.LoadAssetAtPath<Material>(MotherTreeUrpForkLeaf);
        Assert.IsNotNull(urpFork);
        Assert.IsTrue(L2StaticMeshCommittedMatBinding.IsStaticMeshesPackageUrpLitFork(urpFork));

        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(MotherTreeFbx);
        GameObject instance = Object.Instantiate(fbx);
        var host = new GameObject("Ue2MaterialRuntimeHost");
        var runtime = host.AddComponent<L2Ue2MaterialRuntime>();
        try
        {
            foreach (MeshRenderer mr in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] slots = mr.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = urpFork;
                mr.sharedMaterials = slots;
            }

            runtime.RebuildHierarchy(instance);

            bool foundLeaf = false;
            foreach (MeshRenderer mr in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                foreach (Material m in mr.sharedMaterials)
                {
                    if (m == null || m.shader == null)
                        continue;
                    if (!string.Equals(m.name, "oren_elf_worldtree1_leaf_1", System.StringComparison.Ordinal))
                        continue;
                    foundLeaf = true;
                    Assert.AreEqual(TreeLeafShader, m.shader.name);
                    Assert.AreEqual(5f, m.GetFloat("_SrcBlend"), 1e-5f);
                    Assert.AreEqual(10f, m.GetFloat("_DstBlend"), 1e-5f);
                }
            }
            Assert.IsTrue(foundLeaf, "Mother Tree renderer must expose a rebuilt leaf material instance");
        }
        finally
        {
            Object.DestroyImmediate(instance);
            Object.DestroyImmediate(host);
        }
    }
}