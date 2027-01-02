using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Unit & real-asset integration tests for the unified bind-space <see cref="SkinnedMeshSync"/> pipeline:
/// <list type="bullet">
/// <item><c>IndependentAttachedSkeleton</c> (FElf <c>hair01..13</c>) under a posed anim prefab + multi-influence <c>BoneWeight</c> skinning.</item>
/// <item>Root-<c>Bip01</c>-weighted face/hair proxy under <c>Bip01_head</c> (zero mesh clone / <c>isReadable: 0</c> safe).</item>
/// <item><c>SharedBodySkeleton</c> per-bone bind rebase (<c>MDarkElf_m000_u</c> tilted head and Orc/Shaman bind-delta math).</item>
/// <item>P1.1/P1.2/P1.3/P1.5/P1.7 strict guards (parent mismatch, missing metadata, shear matrix, strict rootWeightedToHead).</item>
/// <item>P2 proxy ownership cleanup on renderer destroy / hairstyle swap.</item>
/// <item>Real-asset metadata & FBX verification for <c>MOrc_m000_f</c>, <c>FElf_m000_m00_bh</c>, <c>MDarkElf_m000_u</c>.</item>
/// </list>
/// </summary>
public class SkinnedMeshSyncRigPipelineEditModeTests
{
    [TearDown]
    public void TearDown()
    {
        PartRigMetadata.ClearTestOverride();
        PartRigMetadata.ResetCache();
    }

    [Test]
    public void Independent_hair_chain_ignores_posed_head_skins_weighted_vertices_and_prunes_proxies_on_swap()
    {
        // Simulate FElf_anim_user.prefab saved in a posed frame (~37 deg head tilt + 17 cm shift).
        var rigRoot = new GameObject("rig_felf_posed");
        try
        {
            var anim = new GameObject("FElf_anim");
            anim.transform.SetParent(rigRoot.transform, false);
            var sync = anim.AddComponent<SkinnedMeshSync>();

            var bip01 = CreateBone("Bip01", anim.transform, Vector3.zero, Quaternion.identity);
            var head = CreateBone(
                "Bip01_head",
                bip01,
                new Vector3(0.0198f, 0.7053f, -0.1627f),
                Quaternion.Euler(37f, -12f, 8f));
            sync.CaptureAnimRestPose();

            Vector3 expectedAttachPos = new Vector3(0.001f, -0.002f, 0.003f);
            Quaternion expectedAttachRot = Quaternion.Euler(2f, -3f, 1f);
            PartRigMetadata.SetTestOverride(new Dictionary<string, PartRigEntry>
            {
                ["FElf_m000_m00_bh"] = new PartRigEntry
                {
                    mesh = "FElf_m000_m00_bh",
                    rigClass = nameof(PartRigClass.IndependentAttachedSkeleton),
                    attachmentTarget = nameof(PartAttachmentTarget.Head),
                    attachParentBone = "Bip01_head",
                    attachPos = new[] { expectedAttachPos.x, expectedAttachPos.y, expectedAttachPos.z },
                    attachRot = new[] { expectedAttachRot.x, expectedAttachRot.y, expectedAttachRot.z, expectedAttachRot.w },
                },
            });

            var partObj = new GameObject("FElf_m000_m00_bh");
            partObj.transform.SetParent(rigRoot.transform, false);
            var hair01 = CreateBone("hair01", partObj.transform, new Vector3(0f, 0.7389f, 0.0036f), Quaternion.identity);
            Vector3 childOffset = new Vector3(0f, -0.08f, -0.05f);
            Quaternion childRot = Quaternion.Euler(15f, 0f, 0f);
            var hair02 = CreateBone("hair02", hair01, childOffset, childRot);

            var smr = partObj.AddComponent<SkinnedMeshRenderer>();
            Vector3[] verts =
            {
                hair01.position + new Vector3(0f, 0.02f, -0.03f), // 100% hair01
                hair02.position + new Vector3(0f, -0.04f, -0.02f), // 100% hair02
                Vector3.Lerp(hair01.position, hair02.position, 0.5f), // 60% hair01 + 40% hair02
            };
            BoneWeight[] weights =
            {
                new BoneWeight { boneIndex0 = 0, weight0 = 1f },
                new BoneWeight { boneIndex0 = 1, weight0 = 1f },
                new BoneWeight { boneIndex0 = 0, weight0 = 0.6f, boneIndex1 = 1, weight1 = 0.4f },
            };
            Mesh mesh = CreateWeightedTwoBoneMesh(hair01, hair02, partObj.transform, verts, weights);
            smr.sharedMesh = mesh;
            smr.bones = new[] { hair01, hair02 };
            smr.rootBone = hair01;

            sync.SyncMesh();

            Assert.AreSame(mesh, smr.sharedMesh, "isReadable:0 safety: SyncMesh must never clone sharedMesh");
            Assert.IsNotNull(smr.rootBone);
            Assert.AreEqual(2, smr.bones.Length);

            Transform mappedHair01 = smr.bones[0];
            Transform mappedHair02 = smr.bones[1];
            Assert.AreSame(head, mappedHair01.parent, "hair01 must parent directly under Bip01_head");
            Assert.AreSame(mappedHair01, mappedHair02.parent, "hair02 must parent under hair01");

            AssertVector3Near(expectedAttachPos, mappedHair01.localPosition, 1e-4f, "hair01 localPosition");
            Assert.Less(Quaternion.Angle(expectedAttachRot, mappedHair01.localRotation), 0.05f, "hair01 localRotation");
            AssertVector3Near(childOffset, mappedHair02.localPosition, 1e-4f, "hair02 localPosition from bindposes");
            Assert.Less(Quaternion.Angle(childRot, mappedHair02.localRotation), 0.05f, "hair02 localRotation from bindposes");

            // Move/rotate head and verify multi-influence weighted skinning matches exact head-relative bind offset.
            head.localPosition = new Vector3(0.15f, 1.35f, -0.08f);
            head.localRotation = Quaternion.Euler(-22f, 55f, 12f);

            Vector3 expectedV0 = mappedHair01.TransformPoint(new Vector3(0f, 0.02f, -0.03f));
            Vector3 actualV0 = EvaluateSkinnedVertexWorld(smr, 0);
            AssertVector3Near(expectedV0, actualV0, 1e-4f, "single-influence hair01 vertex");

            Vector3 actualV2 = EvaluateSkinnedVertexWorld(smr, 2);
            Matrix4x4 m0 = mappedHair01.localToWorldMatrix * mesh.bindposes[0];
            Matrix4x4 m1 = mappedHair02.localToWorldMatrix * mesh.bindposes[1];
            Vector3 expectedV2 = 0.6f * m0.MultiplyPoint3x4(verts[2]) + 0.4f * m1.MultiplyPoint3x4(verts[2]);
            AssertVector3Near(expectedV2, actualV2, 1e-4f, "multi-influence hair01+hair02 vertex");

            // Idempotency: second SyncMesh keeps exact same bindings.
            sync.SyncMesh();
            Assert.AreSame(mappedHair01, smr.bones[0]);
            Assert.AreSame(mappedHair02, smr.bones[1]);

            // P2 proxy cleanup: destroying the hair renderer and syncing prunes orphaned __chain_ proxies.
            UnityEngine.Object.DestroyImmediate(partObj);
            sync.SyncMesh();
            Assert.AreEqual(0, head.childCount, "Orphaned __chain_ proxy must be destroyed when hairstyle is removed");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(rigRoot);
        }
    }

    [Test]
    public void Root_weighted_face_binds_bip01_via_head_proxy_and_skins_rigidly_under_head_motion()
    {
        var rigRoot = new GameObject("rig_root_weighted");
        try
        {
            var anim = new GameObject("MOrc_anim");
            anim.transform.SetParent(rigRoot.transform, false);
            var sync = anim.AddComponent<SkinnedMeshSync>();

            var animBip01 = CreateBone("Bip01", anim.transform, Vector3.zero, Quaternion.identity);
            var animHead = CreateBone("Bip01_head", animBip01, new Vector3(0f, 1.50f, 0.02f), Quaternion.identity);
            sync.CaptureAnimRestPose();

            PartRigMetadata.SetTestOverride(new Dictionary<string, PartRigEntry>
            {
                ["MOrc_m000_f"] = new PartRigEntry
                {
                    mesh = "MOrc_m000_f",
                    rigClass = nameof(PartRigClass.SharedBodySkeleton),
                    attachmentTarget = nameof(PartAttachmentTarget.None),
                    rootWeightedToHead = true,
                },
            });

            var partObj = new GameObject("MOrc_m000_f");
            partObj.transform.SetParent(rigRoot.transform, false);
            var partBip01 = CreateBone("Bip01", partObj.transform, Vector3.zero, Quaternion.identity);
            var partHead = CreateBone("Bip01_head", partBip01, new Vector3(0f, 1.50f, 0.02f), Quaternion.identity);

            var smr = partObj.AddComponent<SkinnedMeshRenderer>();
            Vector3 noseBind = new Vector3(0f, 1.55f, 0.12f);
            Vector3[] verts = { noseBind, new Vector3(0.04f, 1.52f, 0.10f), new Vector3(-0.04f, 1.52f, 0.10f) };
            BoneWeight[] weights =
            {
                new BoneWeight { boneIndex0 = 0, weight0 = 1f },
                new BoneWeight { boneIndex0 = 0, weight0 = 1f },
                new BoneWeight { boneIndex0 = 0, weight0 = 1f },
            };
            Mesh mesh = CreateWeightedTwoBoneMesh(partBip01, partHead, partObj.transform, verts, weights);
            smr.sharedMesh = mesh;
            smr.bones = new[] { partBip01, partHead };
            smr.rootBone = partBip01;

            sync.SyncMesh();

            Assert.AreSame(mesh, smr.sharedMesh, "Must not clone sharedMesh (isReadable: 0 compatibility)");
            Transform proxy = smr.bones[0];
            Assert.AreSame(animHead, proxy.parent, "Root-weighted Bip01 slot must bind to child proxy under Bip01_head");
            Assert.AreSame(animHead, smr.bones[1], "Bip01_head slot must bind to anim Bip01_head");
            Assert.AreSame(animHead, smr.rootBone);

            Vector3 expectedLocalInHead = new Vector3(0f, 0.05f, 0.10f);
            animHead.localPosition = new Vector3(0.3f, 1.40f, -0.2f);
            animHead.localRotation = Quaternion.Euler(25f, 40f, -10f);

            Vector3 skinnedWorld = EvaluateSkinnedVertexWorld(smr, 0);
            Vector3 expectedWorld = animHead.TransformPoint(expectedLocalInHead);
            AssertVector3Near(expectedWorld, skinnedWorld, 1e-4f, "Skinned nose vertex must follow Bip01_head rigidly");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(rigRoot);
        }
    }

    [TestCase("MDarkElf_m000_u", 0.182772f, 0.05488f, -0.094202f, 27.4f)]
    [TestCase("MOrc_m000_m00_ah", 0f, 0.0414f, 0f, 0f)]
    [TestCase("FOrc_m000_m00_ah", 0f, 0.0460f, 0f, 0f)]
    [TestCase("MShaman_m000_m00_ah", 0f, 0.0479f, 0f, 0f)]
    public void Shared_skeleton_bone_rebase_applies_exact_proxy_transform_without_mutating_mesh(
        string partName,
        float dx,
        float dy,
        float dz,
        float tiltDeg)
    {
        var rigRoot = new GameObject("rig_rebase_" + partName);
        try
        {
            var anim = new GameObject("Actor_anim");
            anim.transform.SetParent(rigRoot.transform, false);
            var sync = anim.AddComponent<SkinnedMeshSync>();

            var animBip01 = CreateBone("Bip01", anim.transform, Vector3.zero, Quaternion.identity);
            var animHead = CreateBone("Bip01_head", animBip01, new Vector3(0f, 1.50f, 0f), Quaternion.identity);
            sync.CaptureAnimRestPose();

            Vector3 rebasePos = new Vector3(dx, dy, dz);
            Quaternion rebaseRot = Quaternion.Euler(tiltDeg, 0f, 0f);
            PartRigMetadata.SetTestOverride(new Dictionary<string, PartRigEntry>
            {
                [partName] = new PartRigEntry
                {
                    mesh = partName,
                    rigClass = nameof(PartRigClass.SharedBodySkeleton),
                    attachmentTarget = nameof(PartAttachmentTarget.None),
                    rebases = new[]
                    {
                        new PartBoneRebaseEntry
                        {
                            bone = "Bip01_head",
                            pos = new[] { rebasePos.x, rebasePos.y, rebasePos.z },
                            rot = new[] { rebaseRot.x, rebaseRot.y, rebaseRot.z, rebaseRot.w },
                        },
                    },
                },
            });

            var partObj = new GameObject(partName);
            partObj.transform.SetParent(rigRoot.transform, false);
            var partBip01 = CreateBone("Bip01", partObj.transform, Vector3.zero, Quaternion.identity);
            var partHead = CreateBone("Bip01_head", partBip01, new Vector3(0f, 1.50f, 0f) + rebasePos, rebaseRot);

            var smr = partObj.AddComponent<SkinnedMeshRenderer>();
            Vector3 probe = new Vector3(0.05f, 1.58f, 0.07f);
            Vector3[] verts = { probe, Vector3.up, Vector3.right };
            BoneWeight[] weights =
            {
                new BoneWeight { boneIndex0 = 1, weight0 = 1f },
                new BoneWeight { boneIndex0 = 0, weight0 = 1f },
                new BoneWeight { boneIndex0 = 0, weight0 = 1f },
            };
            Mesh mesh = CreateWeightedTwoBoneMesh(partBip01, partHead, partObj.transform, verts, weights);
            smr.sharedMesh = mesh;
            smr.bones = new[] { partBip01, partHead };
            smr.rootBone = partBip01;

            sync.SyncMesh();

            Assert.AreSame(mesh, smr.sharedMesh);
            Assert.AreSame(animBip01, smr.bones[0]);
            Transform headProxy = smr.bones[1];
            Assert.AreSame(animHead, headProxy.parent, "Rebased bone must be a child proxy under anim.Bip01_head");
            AssertVector3Near(rebasePos, headProxy.localPosition, 1e-4f, "rebase localPosition");
            Assert.Less(Quaternion.Angle(rebaseRot, headProxy.localRotation), 0.05f, "rebase localRotation");

            // At bind pose, weighted skinning must leave probe vertex exact.
            AssertVector3Near(probe, EvaluateSkinnedVertexWorld(smr, 0), 1e-4f, "Bind pose vertex must stay exact");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(rigRoot);
        }
    }

    [Test]
    public void Strict_guards_throw_on_mismatched_parent_missing_independent_metadata_and_sheared_bindpose()
    {
        var rigRoot = new GameObject("rig_strict_guards");
        try
        {
            var anim = new GameObject("Strict_anim");
            anim.transform.SetParent(rigRoot.transform, false);
            var sync = anim.AddComponent<SkinnedMeshSync>();

            var animBip01 = CreateBone("Bip01", anim.transform, Vector3.zero, Quaternion.identity);
            var animNeck = CreateBone("Bip01_Neck", animBip01, new Vector3(0f, 1.35f, 0f), Quaternion.identity);
            CreateBone("Bip01_head", animNeck, new Vector3(0f, 0.15f, 0f), Quaternion.identity);
            CreateBone("Bip01_Pelvis", animBip01, new Vector3(0f, 0.9f, 0f), Quaternion.identity);
            sync.CaptureAnimRestPose();

            PartRigMetadata.SetTestOverride(new Dictionary<string, PartRigEntry>());

            // 1. P1.5: Independent mesh (zero Bip01*) without metadata must throw.
            var indObj = new GameObject("Unknown_m000_bh");
            indObj.transform.SetParent(rigRoot.transform, false);
            var h01 = CreateBone("hair01", indObj.transform, Vector3.zero, Quaternion.identity);
            var indSmr = indObj.AddComponent<SkinnedMeshRenderer>();
            indSmr.sharedMesh = CreateWeightedTwoBoneMesh(h01, h01, indObj.transform, new[] { Vector3.zero, Vector3.up, Vector3.right },
                new[] { new BoneWeight { boneIndex0 = 0, weight0 = 1f }, new BoneWeight { boneIndex0 = 0, weight0 = 1f }, new BoneWeight { boneIndex0 = 0, weight0 = 1f } });
            indSmr.bones = new[] { h01 };
            Assert.Throws<InvalidOperationException>(() => sync.SyncMesh(), "Independent rig without metadata must throw");
            UnityEngine.Object.DestroyImmediate(indObj);

            // 2. P1.3: rootWeightedToHead part missing Bip01_head in its own bones[] must throw.
            PartRigMetadata.SetTestOverride(new Dictionary<string, PartRigEntry>
            {
                ["Broken_m000_f"] = new PartRigEntry
                {
                    mesh = "Broken_m000_f",
                    rigClass = nameof(PartRigClass.SharedBodySkeleton),
                    attachmentTarget = nameof(PartAttachmentTarget.None),
                    rootWeightedToHead = true,
                },
            });
            var rwObj = new GameObject("Broken_m000_f");
            rwObj.transform.SetParent(rigRoot.transform, false);
            var pBip = CreateBone("Bip01", rwObj.transform, Vector3.zero, Quaternion.identity);
            var rwSmr = rwObj.AddComponent<SkinnedMeshRenderer>();
            rwSmr.sharedMesh = CreateWeightedTwoBoneMesh(pBip, pBip, rwObj.transform, new[] { Vector3.zero, Vector3.up, Vector3.right },
                new[] { new BoneWeight { boneIndex0 = 0, weight0 = 1f }, new BoneWeight { boneIndex0 = 0, weight0 = 1f }, new BoneWeight { boneIndex0 = 0, weight0 = 1f } });
            rwSmr.bones = new[] { pBip };
            Assert.Throws<InvalidOperationException>(() => sync.SyncMesh(), "rootWeightedToHead missing Bip01_head must throw");
            UnityEngine.Object.DestroyImmediate(rwObj);

            // 3. P1.7: Sheared bindpose matrix must throw on decomposition (never silently identity).
            PartRigMetadata.SetTestOverride(new Dictionary<string, PartRigEntry>
            {
                ["Sheared_m000_f"] = new PartRigEntry
                {
                    mesh = "Sheared_m000_f",
                    rigClass = nameof(PartRigClass.SharedBodySkeleton),
                    attachmentTarget = nameof(PartAttachmentTarget.None),
                    rootWeightedToHead = true,
                },
            });
            var shObj = new GameObject("Sheared_m000_f");
            shObj.transform.SetParent(rigRoot.transform, false);
            var sBip = CreateBone("Bip01", shObj.transform, Vector3.zero, Quaternion.identity);
            var sNeck = CreateBone("Bip01_Neck", sBip, new Vector3(0f, 1.35f, 0f), Quaternion.identity);
            var sHead = CreateBone("Bip01_head", sNeck, new Vector3(0f, 0.15f, 0f), Quaternion.identity);
            var shSmr = shObj.AddComponent<SkinnedMeshRenderer>();
            var shMesh = new Mesh
            {
                vertices = new[] { Vector3.zero, Vector3.up, Vector3.right },
                triangles = new[] { 0, 1, 2 },
                boneWeights = new[] { new BoneWeight { boneIndex0 = 0, weight0 = 1f }, new BoneWeight { boneIndex0 = 0, weight0 = 1f }, new BoneWeight { boneIndex0 = 0, weight0 = 1f } },
            };
            Matrix4x4 sheared = Matrix4x4.identity;
            sheared.m01 = 0.35f; // non-orthogonal shear
            shMesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity, sheared };
            shSmr.sharedMesh = shMesh;
            shSmr.bones = new[] { sBip, sNeck, sHead };
            Assert.Throws<InvalidOperationException>(() => sync.SyncMesh(), "Sheared relative bind matrix must throw");
            UnityEngine.Object.DestroyImmediate(shObj);

            // 4. P1.2: Bone with matching name (Bip01_head) but disagreeing parent (Bip01_Pelvis vs Bip01_Neck)
            // must NOT match the master skeleton bone silently.
            var mmObj = new GameObject("Mismatch_m000_u");
            mmObj.transform.SetParent(rigRoot.transform, false);
            var mBip = CreateBone("Bip01", mmObj.transform, Vector3.zero, Quaternion.identity);
            var mPelvis = CreateBone("Bip01_Pelvis", mBip, new Vector3(0f, 0.9f, 0f), Quaternion.identity);
            var mWrongHead = CreateBone("Bip01_head", mPelvis, new Vector3(0f, 0.6f, 0f), Quaternion.identity);
            var mmSmr = mmObj.AddComponent<SkinnedMeshRenderer>();
            mmSmr.sharedMesh = CreateWeightedTwoBoneMesh(mBip, mWrongHead, mmObj.transform,
                new[] { Vector3.zero, Vector3.up, Vector3.right },
                new[] { new BoneWeight { boneIndex0 = 0, weight0 = 1f }, new BoneWeight { boneIndex0 = 1, weight0 = 1f }, new BoneWeight { boneIndex0 = 1, weight0 = 1f } });
            mmSmr.bones = new[] { mBip, mWrongHead };
            mmSmr.rootBone = mBip;
            sync.SyncMesh();
            // Because mWrongHead's parent is Bip01_Pelvis (not Bip01_Neck), it must NOT bind to anim.Bip01_head under Bip01_Neck.
            Assert.AreNotSame(animNeck.Find("Bip01_head"), mmSmr.bones[1],
                "P1.2: bone with mismatched parent must never silently bind to candidate under different parent");
            UnityEngine.Object.DestroyImmediate(mmObj);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(rigRoot);
        }
    }

    [Test]
    public void Pruned_proxy_is_detached_and_same_frame_re_equip_creates_fresh_proxy()
    {
        var rigRoot = new GameObject("rig_proxy_retire");
        try
        {
            var anim = new GameObject("FElf_anim");
            anim.transform.SetParent(rigRoot.transform, false);
            var sync = anim.AddComponent<SkinnedMeshSync>();
            var bip01 = CreateBone("Bip01", anim.transform, Vector3.zero, Quaternion.identity);
            var head = CreateBone("Bip01_head", bip01, new Vector3(0f, 0.7389f, 0f), Quaternion.identity);
            sync.CaptureAnimRestPose();

            PartRigMetadata.SetTestOverride(new Dictionary<string, PartRigEntry>
            {
                ["FElf_m000_m00_bh"] = new PartRigEntry
                {
                    mesh = "FElf_m000_m00_bh",
                    rigClass = nameof(PartRigClass.IndependentAttachedSkeleton),
                    attachmentTarget = nameof(PartAttachmentTarget.Head),
                    attachParentBone = "Bip01_head",
                    attachPos = new[] { 0f, 0f, 0f },
                    attachRot = new[] { 0f, 0f, 0f, 1f },
                },
            });

            SkinnedMeshRenderer first = CreateIndependentHair(rigRoot.transform, "FElf_m000_m00_bh");
            sync.SyncMesh();
            Transform firstProxy = first.bones[0];
            Assert.AreSame(head, firstProxy.parent);

            // Hairstyle swap: old renderer removed, prune retires its chain proxy.
            UnityEngine.Object.DestroyImmediate(first.gameObject);
            sync.SyncMesh();

            Assert.IsTrue(firstProxy != null, "retired proxy must stay alive until the next SyncMesh flush");
            Assert.IsNull(firstProxy.parent, "retired proxy must be detached from Bip01_head immediately");
            StringAssert.StartsWith("__destroyed_", firstProxy.name, "retired proxy must be renamed");
            Assert.AreEqual(0, head.childCount, "no retired proxy may remain under Bip01_head");

            // Same-frame re-equip of the same part requests the same proxy name under the same donor.
            SkinnedMeshRenderer second = CreateIndependentHair(rigRoot.transform, "FElf_m000_m00_bh");
            sync.SyncMesh();
            Transform secondProxy = second.bones[0];

            Assert.IsTrue(firstProxy == null, "retired proxy must be destroyed by the next SyncMesh flush");
            Assert.IsTrue(secondProxy != null);
            Assert.IsFalse(ReferenceEquals(firstProxy, secondProxy), "re-equip must not reuse the doomed proxy");
            Assert.AreSame(head, secondProxy.parent);
            Assert.AreEqual("__chain_FElf_m000_m00_bh_hair01", secondProxy.name);
            Assert.AreSame(secondProxy, second.bones[1].parent);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(rigRoot);
        }
    }

    [Test]
    public void Duplicate_named_bone_with_mismatched_parent_is_not_bound_to_wrong_parent()
    {
        var rigRoot = new GameObject("rig_dup_parent");
        try
        {
            var anim = new GameObject("Glove_anim");
            anim.transform.SetParent(rigRoot.transform, false);
            var sync = anim.AddComponent<SkinnedMeshSync>();
            var animBip = CreateBone("Bip01", anim.transform, Vector3.zero, Quaternion.identity);
            var animPelvis = CreateBone("Bip01_Pelvis", animBip, new Vector3(0f, 0.9f, 0f), Quaternion.identity);
            var animLFinger0 = CreateBone("Bip01_L_Finger0", animPelvis, new Vector3(0.2f, 0f, 0f), Quaternion.identity);
            var animLFinger01 = CreateBone("Bip01_L_Finger01", animLFinger0, new Vector3(0.03f, 0f, 0f), Quaternion.identity);
            sync.CaptureAnimRestPose();
            PartRigMetadata.SetTestOverride(new Dictionary<string, PartRigEntry>());

            // Blender duplicate name whose parent is Bip01_Pelvis, while master Bip01_L_Finger01 is under Bip01_L_Finger0.
            var part = new GameObject("Glove_m000_g");
            part.transform.SetParent(rigRoot.transform, false);
            var pBip = CreateBone("Bip01", part.transform, Vector3.zero, Quaternion.identity);
            var pPelvis = CreateBone("Bip01_Pelvis", pBip, new Vector3(0f, 0.9f, 0f), Quaternion.identity);
            var pDup = CreateBone("Bip01_L_Finger01.001", pPelvis, new Vector3(0.2f, 0.03f, 0f), Quaternion.identity);
            var smr = part.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = CreateWeightedTwoBoneMesh(pBip, pDup, part.transform,
                new[] { Vector3.zero, Vector3.up, Vector3.right },
                new[] { new BoneWeight { boneIndex0 = 0, weight0 = 1f }, new BoneWeight { boneIndex0 = 1, weight0 = 1f }, new BoneWeight { boneIndex0 = 1, weight0 = 1f } });
            smr.bones = new[] { pBip, pDup };
            smr.rootBone = pBip;

            sync.SyncMesh();

            Assert.AreNotSame(animLFinger01, smr.bones[1],
                "duplicate-name candidate with disagreeing parent must never bind to the master bone");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(rigRoot);
        }
    }

    [Test]
    public void Duplicate_named_thumb_with_matching_parent_still_binds_to_mirrored_bone()
    {
        var rigRoot = new GameObject("rig_dup_ok");
        try
        {
            var anim = new GameObject("Glove_anim");
            anim.transform.SetParent(rigRoot.transform, false);
            var sync = anim.AddComponent<SkinnedMeshSync>();
            var animBip = CreateBone("Bip01", anim.transform, Vector3.zero, Quaternion.identity);
            var animRFinger0 = CreateBone("Bip01_R_Finger0", animBip, new Vector3(-0.2f, 0f, 0f), Quaternion.identity);
            var animRFinger01 = CreateBone("Bip01_R_Finger01", animRFinger0, new Vector3(-0.03f, 0f, 0f), Quaternion.identity);
            sync.CaptureAnimRestPose();
            PartRigMetadata.SetTestOverride(new Dictionary<string, PartRigEntry>());

            var part = new GameObject("Glove_m000_g");
            part.transform.SetParent(rigRoot.transform, false);
            var pBip = CreateBone("Bip01", part.transform, Vector3.zero, Quaternion.identity);
            var pRFinger0 = CreateBone("Bip01_R_Finger0", pBip, new Vector3(-0.2f, 0f, 0f), Quaternion.identity);
            var pDup = CreateBone("Bip01_L_Finger01.001", pRFinger0, new Vector3(-0.03f, 0f, 0f), Quaternion.identity);
            var smr = part.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = CreateWeightedTwoBoneMesh(pBip, pDup, part.transform,
                new[] { Vector3.zero, Vector3.up, Vector3.right },
                new[] { new BoneWeight { boneIndex0 = 0, weight0 = 1f }, new BoneWeight { boneIndex0 = 1, weight0 = 1f }, new BoneWeight { boneIndex0 = 1, weight0 = 1f } });
            smr.bones = new[] { pBip, pDup };
            smr.rootBone = pBip;

            sync.SyncMesh();

            Assert.AreSame(animRFinger01, smr.bones[1], "right-hand thumb duplicate must still resolve to Bip01_R_Finger01");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(rigRoot);
        }
    }

    static SkinnedMeshRenderer CreateIndependentHair(Transform parent, string name)
    {
        var partObj = new GameObject(name);
        partObj.transform.SetParent(parent, false);
        var hair01 = CreateBone("hair01", partObj.transform, new Vector3(0f, 0.7389f, 0.0036f), Quaternion.identity);
        var hair02 = CreateBone("hair02", hair01, new Vector3(0f, -0.08f, -0.05f), Quaternion.identity);
        var smr = partObj.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = CreateWeightedTwoBoneMesh(hair01, hair02, partObj.transform,
            new[] { Vector3.zero, Vector3.up, Vector3.right },
            new[] { new BoneWeight { boneIndex0 = 0, weight0 = 1f }, new BoneWeight { boneIndex0 = 1, weight0 = 1f }, new BoneWeight { boneIndex0 = 0, weight0 = 0.5f, boneIndex1 = 1, weight1 = 0.5f } });
        smr.bones = new[] { hair01, hair02 };
        smr.rootBone = hair01;
        return smr;
    }

    [Test]
    public void Real_asset_part_rig_metadata_contains_verified_golden_entries()
    {
        PartRigMetadata.ClearTestOverride();
        PartRigMetadata.ResetCache();

        Assert.IsTrue(PartRigMetadata.TryGetPart("MOrc_m000_f", out PartRigEntry morcFace), "MOrc_m000_f missing");
        Assert.AreEqual(PartRigClass.SharedBodySkeleton, morcFace.RigClass);
        Assert.AreEqual(PartAttachmentTarget.None, morcFace.AttachmentTarget);
        Assert.IsTrue(morcFace.rootWeightedToHead, "MOrc_m000_f must be rootWeightedToHead");

        Assert.IsTrue(PartRigMetadata.TryGetPart("FElf_m000_m00_bh", out PartRigEntry felfBh), "FElf_m000_m00_bh missing");
        Assert.AreEqual(PartRigClass.IndependentAttachedSkeleton, felfBh.RigClass);
        Assert.AreEqual(PartAttachmentTarget.Head, felfBh.AttachmentTarget);
        Assert.AreEqual("Bip01_head", felfBh.attachParentBone);
        Assert.Less(felfBh.AttachPosition.magnitude, 0.005f, "FElf_m000_m00_bh Hair01 bind offset from Bip01_head is ~0");

        Assert.IsTrue(PartRigMetadata.TryGetPart("MDarkElf_m000_u", out PartRigEntry mdeU), "MDarkElf_m000_u missing");
        Assert.AreEqual(PartRigClass.SharedBodySkeleton, mdeU.RigClass);
        Assert.IsTrue(mdeU.TryGetBoneRebase("Bip01_head", out PartBoneRebaseEntry headRebase), "MDarkElf_m000_u must have Bip01_head rebase");
        // Golden assertion verified against UModel glTF (0.000000m / 0.0001 deg):
        AssertVector3Near(new Vector3(0.182772f, 0.05488f, -0.094202f), headRebase.Position, 1e-3f, "MDarkElf_m000_u Bip01_head rebase pos");

        Assert.IsTrue(PartRigMetadata.TryGetPart("MFighter_pledge_cap2_m001_a", out PartRigEntry pledgeCap), "MFighter_pledge_cap2_m001_a missing");
        Assert.AreEqual(PartRigClass.IndependentAttachedSkeleton, pledgeCap.RigClass);
        Assert.AreEqual(PartAttachmentTarget.Head, pledgeCap.AttachmentTarget);
        Assert.AreEqual("Bip01_head", pledgeCap.attachParentBone);
        Assert.Greater(pledgeCap.AttachPosition.magnitude, 0.01f, "pledge cap attach offset must be non-trivial in head local space");
    }

    static Vector3 EvaluateSkinnedVertexWorld(SkinnedMeshRenderer smr, int vertexIndex)
    {
        Mesh mesh = smr.sharedMesh;
        Vector3 v = mesh.vertices[vertexIndex];
        BoneWeight bw = mesh.boneWeights[vertexIndex];
        Matrix4x4[] poses = mesh.bindposes;
        Transform[] bones = smr.bones;

        Vector3 acc = Vector3.zero;
        if (bw.weight0 > 0f)
            acc += bw.weight0 * (bones[bw.boneIndex0].localToWorldMatrix * poses[bw.boneIndex0]).MultiplyPoint3x4(v);
        if (bw.weight1 > 0f)
            acc += bw.weight1 * (bones[bw.boneIndex1].localToWorldMatrix * poses[bw.boneIndex1]).MultiplyPoint3x4(v);
        if (bw.weight2 > 0f)
            acc += bw.weight2 * (bones[bw.boneIndex2].localToWorldMatrix * poses[bw.boneIndex2]).MultiplyPoint3x4(v);
        if (bw.weight3 > 0f)
            acc += bw.weight3 * (bones[bw.boneIndex3].localToWorldMatrix * poses[bw.boneIndex3]).MultiplyPoint3x4(v);
        return acc;
    }

    static Transform CreateBone(string name, Transform parent, Vector3 localPos, Quaternion localRot)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    static Mesh CreateWeightedTwoBoneMesh(
        Transform bone0,
        Transform bone1,
        Transform meshRoot,
        Vector3[] vertices,
        BoneWeight[] weights)
    {
        var mesh = new Mesh
        {
            vertices = vertices,
            triangles = new[] { 0, 1, 2 },
            boneWeights = weights,
            bindposes = new[]
            {
                bone0.worldToLocalMatrix * meshRoot.localToWorldMatrix,
                bone1.worldToLocalMatrix * meshRoot.localToWorldMatrix,
            },
        };
        return mesh;
    }

    static void AssertVector3Near(Vector3 expected, Vector3 actual, float tol, string label)
    {
        Assert.LessOrEqual(
            Vector3.Distance(expected, actual),
            tol,
            label + ": expected " + expected.ToString("F4") + " got " + actual.ToString("F4"));
    }
}
