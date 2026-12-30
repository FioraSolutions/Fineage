using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Resolves Interlude UKX skeletal-mesh alias tags (skill <c>attach_on=8</c>, abnormal AVE <c>e_bone</c>)
/// via <see cref="EffectBoneAliasTable"/> with head/root fallbacks matching <c>AttachToBone(..., 0, 1)</c>.
/// </summary>
public static class EffectBoneAliasResolver
{
    public enum ResolveMode
    {
        /// <summary>Abnormal visuals: table lookup only (always <c>e_bone</c> via per-mesh TSV rows).</summary>
        AbnormalEffectBoneAlias = 0,
        /// <summary>Skill <c>attach_on=8</c>: literal skeleton bone by alias tag name, then table, then fallbacks.</summary>
        SkillAttachAlias = 1,
    }

    public readonly struct Result
    {
        public readonly Transform Bone;
        public readonly Vector3 LocalOffsetUnityMeters;
        public readonly bool ResolvedViaMeshTable;
        public readonly bool ResolvedViaLiteralBoneName;
        public readonly bool UsedHeadFallback;
        public readonly bool UsedRootFallback;

        public Result(
            Transform bone,
            Vector3 localOffsetUnityMeters,
            bool resolvedViaMeshTable,
            bool resolvedViaLiteralBoneName,
            bool usedHeadFallback,
            bool usedRootFallback)
        {
            Bone = bone;
            LocalOffsetUnityMeters = localOffsetUnityMeters;
            ResolvedViaMeshTable = resolvedViaMeshTable;
            ResolvedViaLiteralBoneName = resolvedViaLiteralBoneName;
            UsedHeadFallback = usedHeadFallback;
            UsedRootFallback = usedRootFallback;
        }
    }

    public interface IWarnSink
    {
        void Warn(string message);
    }

    public static Result Resolve(
        GameObject root,
        Entity entity,
        string aliasTag,
        ResolveMode mode,
        IWarnSink warnSink)
    {
        if (root == null)
        return new Result(null, Vector3.zero, false, false, false, false);

        if (mode == ResolveMode.SkillAttachAlias &&
            entity != null &&
            entity.Gear != null &&
            !string.IsNullOrEmpty(aliasTag))
        {
            Transform literal = entity.Gear.FindRecursiveBone(aliasTag);
            if (literal != null)
            {
                return new Result(literal, Vector3.zero, false, true, false, false);
            }

            if (!EffectBoneAliasTable.IsKnownAlias(aliasTag))
                return new Result(null, Vector3.zero, false, false, false, false);
        }

        string tableAlias = mode == ResolveMode.AbnormalEffectBoneAlias
            ? EffectBoneAliasTable.MeshAliasTagEbone
            : aliasTag;
        return ResolveFromMeshTable(root, entity, tableAlias, mode, warnSink);
    }

    static Result ResolveFromMeshTable(
        GameObject root,
        Entity entity,
        string tableAliasTag,
        ResolveMode mode,
        IWarnSink warnSink)
    {
        bool sawFaceMesh = false;
        SkinnedMeshRenderer[] smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(false);
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < smrs.Length; i++)
            {
                SkinnedMeshRenderer smr = smrs[i];
                if (smr == null || smr.gameObject.layer == L2FxCompositorLayers.SkillEffect)
                    continue;
                string candidate = smr.sharedMesh != null ? smr.sharedMesh.name : smr.name;
                bool isFace = !string.IsNullOrEmpty(candidate) &&
                              candidate.EndsWith("_f", StringComparison.OrdinalIgnoreCase);
                sawFaceMesh |= isFace;
                if (pass == 0 && !isFace)
                    continue;
                if (pass == 1 && isFace)
                    continue;

                if (!EffectBoneAliasTable.TryGet(candidate, tableAliasTag, out EffectBoneAliasEntry aliasEntry))
                    continue;

                Transform found = FindBoneByNormalizedName(root.transform, aliasEntry.BoneName);
                if (found != null)
                {
                    return new Result(
                        found,
                        aliasEntry.LocalOffsetUnityMeters,
                        true,
                        false,
                        false,
                        false);
                }

                MaybeWarn(
                    warnSink,
                    mode == ResolveMode.AbnormalEffectBoneAlias
                        ? "[AVE] e_bone alias '" + aliasEntry.BoneName + "' for mesh '" + candidate
                          + "' not found on '" + root.name + "'; falling back to head/root."
                        : "[EffectBoneAlias] mesh table bone '" + aliasEntry.BoneName + "' for mesh '" + candidate
                          + "' not found on '" + root.name + "' (aliasTag=" + (tableAliasTag ?? string.Empty)
                          + "); falling back to head/root.");
            }
        }

        if (EffectBoneAliasTable.TryGet(root.name, tableAliasTag, out EffectBoneAliasEntry byRootName))
        {
            Transform found = FindBoneByNormalizedName(root.transform, byRootName.BoneName);
            if (found != null)
            {
                return new Result(
                    found,
                    byRootName.LocalOffsetUnityMeters,
                    true,
                    false,
                    false,
                    false);
            }
        }

        Transform head = ResolveHeadBone(root.transform);
        if (head != null)
        {
            if (mode == ResolveMode.AbnormalEffectBoneAlias)
            {
                // Abnormal AVE previously fell back to head without logging when table missed.
            }
            else
            {
                MaybeWarn(
                    warnSink,
                    "[EffectBoneAlias] No mesh-table alias for aliasTag=" + (tableAliasTag ?? string.Empty)
                    + " on '" + root.name + "' (faceMeshSeen=" + sawFaceMesh
                    + "); using head bone '" + head.name + "'.");
            }

            return new Result(head, Vector3.zero, false, false, true, false);
        }

        MaybeWarn(
            warnSink,
            mode == ResolveMode.AbnormalEffectBoneAlias
                ? "[AVE] No e_bone alias or head bone found on '" + root.name
                  + "'; falling back to entity root (Interlude AttachToBone idx 0)."
                : "[EffectBoneAlias] No mesh-table alias or head bone on '" + root.name
                  + "' (aliasTag=" + (tableAliasTag ?? string.Empty) + "); falling back to entity root.");
        return new Result(root.transform, Vector3.zero, false, false, false, true);
    }

    static void MaybeWarn(IWarnSink warnSink, string message)
    {
        if (warnSink != null)
            warnSink.Warn(message);
        else
            Debug.LogWarning(message);
    }

    public static Transform FindBoneByNormalizedName(Transform root, string rawBoneName)
    {
        string target = EffectBoneAliasTable.NormalizeBoneName(rawBoneName);
        if (target.Length == 0 || root == null)
            return null;

        Transform[] all = root.GetComponentsInChildren<Transform>(false);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null || t == root || !t.gameObject.activeInHierarchy)
                continue;
            if (string.Equals(EffectBoneAliasTable.NormalizeBoneName(t.name), target, StringComparison.OrdinalIgnoreCase))
                return t;
        }

        return null;
    }

    public static Transform ResolveHeadBone(Transform root)
    {
        if (root == null)
            return null;

        Animator anim = root.GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman && anim.avatar != null)
        {
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
                return head;
        }

        Transform best = null;
        int bestScore = int.MinValue;
        foreach (Transform t in root.GetComponentsInChildren<Transform>())
        {
            if (t == root)
                continue;
            string boneName = t.name;
            if (boneName.IndexOf("head", StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            int score = 0;
            if (boneName.IndexOf("nub", StringComparison.OrdinalIgnoreCase) >= 0)
                score -= 10;
            string norm = EffectBoneAliasTable.NormalizeBoneName(boneName);
            if (norm.Equals("Bip01 head", StringComparison.OrdinalIgnoreCase) ||
                norm.Equals("Head", StringComparison.OrdinalIgnoreCase))
                score += 20;
            if (boneName.IndexOf("Bip01", StringComparison.OrdinalIgnoreCase) >= 0)
                score += 5;
            if (score > bestScore)
            {
                bestScore = score;
                best = t;
            }
        }

        return best;
    }

    /// <summary>Skill-visual warnings: at most once per (skillId, meshName, aliasTag).</summary>
    /// <summary>Skill-visual errors: at most once per (skillId, meshName, aliasTag).</summary>
    public sealed class SkillVisualErrorSink
    {
        static readonly HashSet<string> Logged = new HashSet<string>(StringComparer.Ordinal);

        readonly int _skillId;
        readonly string _meshName;
        readonly string _aliasTag;

        public static void ClearForTests() => Logged.Clear();

        public SkillVisualErrorSink(int skillId, string meshName, string aliasTag)
        {
            _skillId = skillId;
            _meshName = meshName ?? string.Empty;
            _aliasTag = aliasTag ?? string.Empty;
        }

        public void Error(string message)
        {
            string key = _skillId + "|" + _meshName + "|" + _aliasTag;
            if (!Logged.Add(key))
                return;
            Debug.LogError(message);
        }
    }

    public sealed class SkillVisualWarnSink : IWarnSink
    {
        static readonly HashSet<string> Logged = new HashSet<string>(StringComparer.Ordinal);

        readonly int _skillId;
        readonly string _meshName;
        readonly string _aliasTag;

        public static void ClearForTests() => Logged.Clear();

        public SkillVisualWarnSink(int skillId, string meshName, string aliasTag)
        {
            _skillId = skillId;
            _meshName = meshName ?? string.Empty;
            _aliasTag = aliasTag ?? string.Empty;
        }

        public void Warn(string message)
        {
            string key = _skillId + "|" + _meshName + "|" + _aliasTag;
            if (!Logged.Add(key))
                return;
            Debug.LogWarning(message);
        }
    }

    public static string PrimaryMeshNameForEntity(GameObject root)
    {
        if (root == null)
            return string.Empty;
        SkinnedMeshRenderer[] smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(false);
        SkinnedMeshRenderer fallback = null;
        for (int i = 0; i < smrs.Length; i++)
        {
            SkinnedMeshRenderer smr = smrs[i];
            if (smr == null || smr.gameObject.layer == L2FxCompositorLayers.SkillEffect)
                continue;
            string meshName = smr.sharedMesh != null ? smr.sharedMesh.name : smr.name;
            if (!string.IsNullOrEmpty(meshName) && meshName.EndsWith("_f", StringComparison.OrdinalIgnoreCase))
                return meshName;
            fallback ??= smr;
        }

        if (fallback != null)
            return fallback.sharedMesh != null ? fallback.sharedMesh.name : fallback.name;
        return root.name;
    }
}