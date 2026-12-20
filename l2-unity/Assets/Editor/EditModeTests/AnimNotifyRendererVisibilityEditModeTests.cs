using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Armor and body meshes live as siblings of <c>&lt;Race&gt;_anim</c> under <c>model</c>. Renderer visibility for
/// anim-notify audio must include them, not only weapon meshes parented under the anim rig (#2521 follow-up).
/// </summary>
public sealed class AnimNotifyRendererVisibilityEditModeTests
{
    readonly List<GameObject> _roots = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _roots.Count; i++)
        {
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        }
        _roots.Clear();
    }

    [Test]
    public void Resolve_prefers_model_under_entity()
    {
        GameObject pawn = Track(new GameObject("pawn"));
        pawn.AddComponent<Entity>();
        GameObject model = Track(new GameObject("model"));
        model.transform.SetParent(pawn.transform, false);
        GameObject anim = Track(new GameObject("MDarkElf_anim"));
        anim.transform.SetParent(model.transform, false);

        Transform root = AnimNotifyRendererVisibilityRoot.Resolve(anim.transform);
        Assert.AreEqual(model.transform, root);
    }

    [Test]
    public void RendererCache_includes_sibling_armor_when_no_weapon_equipped()
    {
        GameObject pawn = Track(new GameObject("pawn"));
        pawn.AddComponent<Entity>();
        GameObject model = Track(new GameObject("model"));
        model.transform.SetParent(pawn.transform, false);
        GameObject anim = Track(new GameObject("MDarkElf_anim"));
        anim.transform.SetParent(model.transform, false);
        anim.AddComponent<Animator>();
        GameObject moStub = Track(new GameObject("mo_stub"));
        moStub.transform.SetParent(anim.transform, false);
        moStub.AddComponent<MeshRenderer>();
        GameObject armor = Track(new GameObject("armor_body"));
        armor.transform.SetParent(model.transform, false);
        MeshRenderer armorRenderer = armor.AddComponent<MeshRenderer>();

        AnimNotifyPlayback notify = anim.AddComponent<AnimNotifyPlayback>();
        int underAnimOnly = anim.GetComponentsInChildren<Renderer>(true).Length;
        Assert.AreEqual(1, underAnimOnly, "Only the empty .mo stub lives under the anim root; armor is a model sibling.");

        notify.InvalidateRendererCacheForGearChange();

        Renderer[] cached = GetCachedRenderers(notify);
        Assert.GreaterOrEqual(cached.Length, 2, "Model-level cache must include anim stub and sibling armor.");
        Assert.Contains(armorRenderer, cached,
            "Footstep notifies must stay eligible when the only visible mesh is sibling armor, not a weapon.");
    }

    [Test]
    public void RendererCache_without_entity_still_uses_model_ancestor()
    {
        GameObject model = Track(new GameObject("model"));
        GameObject anim = Track(new GameObject("rig_anim"));
        anim.transform.SetParent(model.transform, false);
        GameObject armor = Track(new GameObject("naked_mesh"));
        armor.transform.SetParent(model.transform, false);
        armor.AddComponent<MeshRenderer>();
        AnimNotifyPlayback notify = anim.AddComponent<AnimNotifyPlayback>();

        notify.InvalidateRendererCacheForGearChange();
        Assert.AreEqual(1, CountRenderers(notify));
        Assert.AreEqual(model.transform, AnimNotifyRendererVisibilityRoot.Resolve(anim.transform));
    }

    GameObject Track(GameObject go)
    {
        _roots.Add(go);
        return go;
    }

    static int CountRenderers(AnimNotifyPlayback notify)
    {
        Renderer[] renderers = GetCachedRenderers(notify);
        return renderers != null ? renderers.Length : 0;
    }

    static Renderer[] GetCachedRenderers(AnimNotifyPlayback notify)
    {
        FieldInfo field = typeof(AnimNotifyPlayback).GetField(
            "_renderers",
            BindingFlags.Instance | BindingFlags.NonPublic);
        return (Renderer[])field.GetValue(notify);
    }
}