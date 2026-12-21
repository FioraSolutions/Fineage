using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class EntityAbnormalVisuals : MonoBehaviour
{
    static Material ResolveTintMaterial(Renderer r)
    {
        if (r == null)
            return null;
        return Application.isPlaying ? r.material : r.sharedMaterial;
    }

    static void DestroyVisualObject(UnityEngine.Object obj)
    {
        if (obj == null)
            return;
        if (Application.isPlaying)
            Destroy(obj);
        else
            DestroyImmediate(obj);
    }

    void SyncTint(AbnormalAveFlags flags)
    {
        if (!AbnormalVisualCatalog.TryResolveTint(flags, out Color targetColor))
        {
            ClearTint();
            return;
        }

        if (_hasActiveTint && _activeTintColor == targetColor)
            return;

        if (_tintedRenderers.Count == 0)
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer)
                    continue;
                if (r.gameObject.layer == L2FxCompositorLayers.SkillEffect)
                    continue;
                Material mat = ResolveTintMaterial(r);
                _tintedRenderers.Add(r);
                _rendererColors.Add(mat != null ? mat.color : Color.white);
            }
        }

        for (int i = 0; i < _tintedRenderers.Count; i++)
        {
            Material mat = ResolveTintMaterial(_tintedRenderers[i]);
            if (mat != null)
                mat.color = targetColor;
        }

        _hasActiveTint = true;
        _activeTintColor = targetColor;
    }

    void ClearTint()
    {
        if (!_hasActiveTint && _tintedRenderers.Count == 0)
            return;

        for (int i = 0; i < _tintedRenderers.Count; i++)
        {
            Renderer r = _tintedRenderers[i];
            if (r == null || i >= _rendererColors.Count)
                continue;
            Material mat = ResolveTintMaterial(r);
            if (mat != null)
                mat.color = _rendererColors[i];
        }
        _tintedRenderers.Clear();
        _rendererColors.Clear();
        _hasActiveTint = false;
        _activeTintColor = Color.white;
    }

    void SyncFx(AbnormalAveFlags flags)
    {
        AbnormalVisualDescriptor[] descriptors = AbnormalVisualCatalog.AllDescriptors;
        for (int i = 0; i < descriptors.Length; i++)
        {
            AbnormalVisualDescriptor desc = descriptors[i];
            if (desc.Kind == AbnormalVisualKind.StunStars || string.IsNullOrEmpty(desc.ResourcePath))
                continue;

            bool want = (flags & desc.Flag) != 0;
            if (want)
            {
                Transform parent = desc.AttachPoint == AbnormalVisualAttachPoint.Head
                    ? ResolveHeadBone()
                    : transform;
                EnsureFx(desc, parent);
            }
            else
            {
                ClearFx(desc.Flag);
            }
        }

        // Interlude AVE_STUN / AVE_GHOST_STUN — three stars circling the head.
        bool wantStun = (flags & (AbnormalAveFlags.Stun | AbnormalAveFlags.GhostStun)) != 0;
        if (wantStun)
            EnsureStunStars();
        else
            ClearStunStars();
    }

    void SyncStealth(AbnormalAveFlags flags)
    {
        if ((flags & AbnormalAveFlags.Stealth) != 0)
            ApplyStealth();
        else
            ClearStealth();
    }

    /// <summary>Official Interlude AVE_STEALTH: the pawn becomes semi-invisible, including the local hero.</summary>
    void ApplyStealth()
    {
        if (_stealthed)
            return;
        if (_entity == null)
        {
            Debug.LogError("[AVE_STEALTH] Cannot apply STEALTH visual: Entity is null on this pawn.");
            return;
        }

        if (!_stealthFade.TryBegin(_entity, StealthAlphaByte, out _stealthRenderers, out _stealthInstances, out _stealthShared))
            return;

        _stealthFade.SetAlphaByte(_stealthInstances, StealthAlphaByte);
        _stealthed = true;
    }

    void ClearStealth()
    {
        if (!_stealthed)
            return;
        _stealthFade.Restore(_stealthRenderers, _stealthShared, _stealthInstances);
        _stealthRenderers = null;
        _stealthInstances = null;
        _stealthShared = null;
        _stealthed = false;
    }

    void SyncBigHead(AbnormalAveFlags flags)
    {
        if ((flags & AbnormalAveFlags.BigHead) != 0)
            ApplyBigHead();
        else
            ClearBigHead();
    }

    void ApplyBigHead()
    {
        if (_bigHeadApplied)
            return;
        Transform head = ResolveHeadBone();
        if (head == null)
        {
            Debug.LogError("[AVE_BIG_HEAD] Cannot apply BIG_HEAD scale: head bone missing on '" + gameObject.name + "'.");
            return;
        }
        _bigHeadBone = head;
        _bigHeadOriginalScale = head.localScale;
        head.localScale = _bigHeadOriginalScale * BigHeadScaleMultiplier;
        _bigHeadApplied = true;
    }

    void ClearBigHead()
    {
        if (!_bigHeadApplied)
            return;
        if (_bigHeadBone != null)
            _bigHeadBone.localScale = _bigHeadOriginalScale;
        _bigHeadBone = null;
        _bigHeadOriginalScale = Vector3.one;
        _bigHeadApplied = false;
    }

    void SyncBigBody(AbnormalAveFlags flags)
    {
        if ((flags & AbnormalAveFlags.BigBody) != 0)
            ApplyBigBody();
        else
            ClearBigBody();
    }

    void ApplyBigBody()
    {
        if (_bigBodyApplied)
            return;
        _bigBodyOriginalScale = transform.localScale;
        transform.localScale = _bigBodyOriginalScale * BigBodyScaleMultiplier;
        _bigBodyApplied = true;
    }

    void ClearBigBody()
    {
        if (!_bigBodyApplied)
            return;
        transform.localScale = _bigBodyOriginalScale;
        _bigBodyOriginalScale = Vector3.one;
        _bigBodyApplied = false;
    }

    void EnsureStunStars()
    {
        if (_stunFx != null)
            return;

        Transform head = ResolveHeadBone();
        // Head bone sits at the skull's base; lift the ring above the crown so the stars read over the head.
        _stunFx = EntityStunStars.Attach(head != null ? head : transform, new Vector3(0f, 0.25f, 0f));
    }

    void ClearStunStars()
    {
        if (_stunFx == null)
            return;
        DestroyVisualObject(_stunFx.gameObject);
        _stunFx = null;
    }

    void EnsureFx(AbnormalVisualDescriptor desc, Transform parent)
    {
        if (_activeFx.TryGetValue(desc.Flag, out GameObject existing) && existing != null)
            return;

        GameObject prefab = Resources.Load<GameObject>(desc.ResourcePath);
        if (prefab == null)
        {
            Debug.LogError(
                "[AVE] Missing mapped Interlude effect prefab '" + desc.ResourcePath
                + "' for " + desc.InterludeName
                + " (normal=0x" + desc.NormalBitMask.ToString("X8")
                + ", special=0x" + desc.SpecialBitMask.ToString("X8")
                + ") on '" + gameObject.name + "'.");
            return;
        }

        bool hasParent = parent != null && parent != transform;
        GameObject fx = Instantiate(prefab, hasParent ? parent : transform);
        fx.name = "AVE_" + desc.InterludeName;
        fx.transform.localPosition = hasParent ? desc.LocalOffsetIfBone : desc.LocalOffsetIfRoot;
        fx.transform.localRotation = Quaternion.identity;
        L2FxCompositorLayers.ApplySkillEffectLayer(fx);
        _activeFx[desc.Flag] = fx;
    }

    void ClearFx(AbnormalAveFlags flag)
    {
        if (!_activeFx.TryGetValue(flag, out GameObject fx))
            return;
        _activeFx.Remove(flag);
        DestroyVisualObject(fx);
    }

    void ClearAllFx()
    {
        if (_activeFx.Count == 0)
            return;
        foreach (KeyValuePair<AbnormalAveFlags, GameObject> kvp in _activeFx)
            DestroyVisualObject(kvp.Value);
        _activeFx.Clear();
    }

    Transform ResolveHeadBone()
    {
        var anim = GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman && anim.avatar != null)
        {
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
                return head;
        }

        Transform best = null;
        int bestScore = int.MinValue;
        foreach (Transform t in GetComponentsInChildren<Transform>())
        {
            string boneName = t.name;
            if (boneName.IndexOf("head", StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            int score = 0;
            if (boneName.IndexOf("nub", StringComparison.OrdinalIgnoreCase) >= 0)
                score -= 10;
            if (boneName.Equals("Bip01 head", StringComparison.OrdinalIgnoreCase) ||
                boneName.Equals("Head", StringComparison.OrdinalIgnoreCase))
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
}
