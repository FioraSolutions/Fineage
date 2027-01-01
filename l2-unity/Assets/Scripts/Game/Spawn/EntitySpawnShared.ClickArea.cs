using UnityEngine;

public static partial class EntitySpawnShared
{
    public const string ClickAreaName = "click_area";

    /// <summary>
    /// Every NPC/monster must have a collider on <c>EntityClick</c> so <see cref="EntityPick"/> can
    /// select it — including fallback cubes that have no imported <c>click_area</c>.
    /// CharacterController stays on Default and must not be moved onto EntityClick.
    /// </summary>
    public static void EnsureEntityClickArea(GameObject go)
    {
        if (go == null)
            return;

        int layer = LayerMask.NameToLayer("EntityClick");
        if (layer < 0)
            return;

        Transform area = FindClickArea(go.transform);
        if (area == null)
        {
            var clickGo = new GameObject(ClickAreaName);
            clickGo.transform.SetParent(go.transform, false);
            clickGo.layer = layer;
            area = clickGo.transform;
        }
        else
        {
            SetLayer(area.gameObject, layer);
        }

        EnsurePickVolumeRoot(area.gameObject);

        // click_area is a pick volume only. Imported prefabs keep a disabled cube MeshRenderer on it whose
        // material is not in the project; it must never draw, whatever later toggles Renderer.enabled.
        Renderer[] pickRenderers = area.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < pickRenderers.Length; i++)
        {
            if (pickRenderers[i] == null)
                continue;
            pickRenderers[i].enabled = false;
            pickRenderers[i].forceRenderingOff = true;
        }

        if (area.GetComponent<Collider>() == null)
            FitClickCollider(go, area.gameObject);
    }

    static void EnsurePickVolumeRoot(GameObject clickAreaGo)
    {
        if (clickAreaGo == null)
            return;
        if (clickAreaGo.GetComponent<EntityPickVolumeRoot>() == null)
            clickAreaGo.AddComponent<EntityPickVolumeRoot>();
    }

    static Transform FindClickArea(Transform root)
    {
        if (root == null)
            return null;
        Transform named = root.Find(ClickAreaName);
        if (named != null)
            return named;
        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform t = children[i];
            if (t == null || t == root)
                continue;
            if (t.name.IndexOf("click_area", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return t;
        }
        return null;
    }

    static void SetLayer(GameObject go, int layer)
    {
        go.layer = layer;
        Transform[] children = go.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i] != null)
                children[i].gameObject.layer = layer;
        }
    }

    static void FitClickCollider(GameObject owner, GameObject clickGo)
    {
        if (TryFitNpcPickCollider(owner, clickGo))
            return;

        Bounds bounds;
        if (!TryWorldBounds(owner, out bounds))
        {
            var box = clickGo.AddComponent<BoxCollider>();
            box.size = new Vector3(0.8f, 1.0f, 0.8f);
            box.center = new Vector3(0f, 0.5f, 0f);
            box.isTrigger = true;
            return;
        }

        float radius;
        float halfHeight;
        if (TryNpcCollisionHalfExtents(owner, out radius, out halfHeight))
        {
            Entity entity = owner != null ? owner.GetComponentInChildren<Entity>(true) : null;
            Npcgrp grp = ResolveNpcgrpForPickFit(entity);
            string meshKey = grp != null ? grp.Mesh : null;
            Bounds local = WorldBoundsToOwnerLocal(owner, bounds);
            int npcId = entity != null && entity.Identity != null ? entity.Identity.NpcId : 0;
            if (NpcPickVolumeDistortedRigs.ShouldDiscardMeasuredBodyBounds(
                    meshKey, local, radius, halfHeight, npcId))
            {
                float drawScale = NpcPickVolumeBounds.GetUniformDrawScale(owner);
                Bounds pick = NpcPickVolumeBounds.RetailCylinderBoundsLocal(
                    radius * drawScale,
                    halfHeight * drawScale);
                ApplyPickBoxCollider(clickGo, pick);
                return;
            }
        }

        Bounds localBounds = WorldBoundsToOwnerLocal(owner, bounds);
        localBounds.size = new Vector3(
            Mathf.Max(localBounds.size.x, 0.4f),
            Mathf.Max(localBounds.size.y, 0.4f),
            Mathf.Max(localBounds.size.z, 0.4f));

        ApplyPickBoxCollider(clickGo, localBounds);
    }

    static bool TryFitNpcPickCollider(GameObject owner, GameObject clickGo)
    {
        Entity entity = owner != null ? owner.GetComponentInChildren<Entity>(true) : null;
        Npcgrp grp = ResolveNpcgrpForPickFit(entity);
        if (entity == null || grp == null || grp.CollisionRadius <= 0f || grp.CollisionHeight <= 0f)
            return false;

        int npcId = entity.Identity != null ? entity.Identity.NpcId : grp.NpcId;
        Bounds pickLocal = NpcPickVolumeBounds.ComputePickBoundsLocal(
            owner, npcId, grp, grp.CollisionRadius, grp.CollisionHeight, out _);
        ApplyPickBoxCollider(clickGo, pickLocal);
        return true;
    }

    static Npcgrp ResolveNpcgrpForPickFit(Entity entity)
    {
        if (entity is MonsterEntity monster
            && monster.NpcData != null
            && monster.NpcData.Npcgrp != null)
            return monster.NpcData.Npcgrp;

        if (entity is NpcEntity npc
            && npc.NpcData != null
            && npc.NpcData.Npcgrp != null)
            return npc.NpcData.Npcgrp;

        return null;
    }

    static bool TryNpcCollisionHalfExtents(GameObject owner, out float radiusMeters, out float halfHeightMeters)
    {
        radiusMeters = 0f;
        halfHeightMeters = 0f;
        Entity entity = owner != null ? owner.GetComponentInChildren<Entity>(true) : null;
        Npcgrp grp = ResolveNpcgrpForPickFit(entity);
        if (grp != null && grp.CollisionRadius > 0f && grp.CollisionHeight > 0f)
        {
            radiusMeters = grp.CollisionRadius;
            halfHeightMeters = grp.CollisionHeight;
            return true;
        }

        CharacterController cc = owner != null ? owner.GetComponent<CharacterController>() : null;
        if (cc == null)
            return false;

        radiusMeters = cc.radius;
        halfHeightMeters = cc.height * 0.5f;
        return radiusMeters > 0f && halfHeightMeters > 0f;
    }

    static Bounds WorldBoundsToOwnerLocal(GameObject owner, Bounds world)
    {
        Transform root = owner.transform;
        Vector3 center = world.center;
        Vector3 extents = world.extents;
        Bounds local = default;
        bool any = false;
        for (int xi = -1; xi <= 1; xi += 2)
        {
            for (int yi = -1; yi <= 1; yi += 2)
            {
                for (int zi = -1; zi <= 1; zi += 2)
                {
                    Vector3 corner = center + Vector3.Scale(extents, new Vector3(xi, yi, zi));
                    Vector3 localCorner = root.InverseTransformPoint(corner);
                    if (!any)
                    {
                        local = new Bounds(localCorner, Vector3.zero);
                        any = true;
                    }
                    else
                        local.Encapsulate(localCorner);
                }
            }
        }

        return local;
    }

    static void ApplyPickBoxCollider(GameObject clickGo, Bounds ownerLocal)
    {
        var collider = clickGo.AddComponent<BoxCollider>();
        NpcPickVolumeBounds.ApplyBoxColliderFromRootLocalBounds(collider, clickGo.transform, ownerLocal);
        collider.isTrigger = true;
    }

    static bool TryWorldBounds(GameObject owner, out Bounds bounds)
    {
        bounds = new Bounds(owner.transform.position, Vector3.zero);
        bool any = false;
        CharacterController cc = owner.GetComponent<CharacterController>();
        if (cc != null)
        {
            bounds = cc.bounds;
            any = true;
        }
        Renderer[] renderers = owner.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || r is ParticleSystemRenderer)
                continue;
            if (r.gameObject.name == ClickAreaName)
                continue;
            if (!any)
            {
                bounds = r.bounds;
                any = true;
            }
            else
                bounds.Encapsulate(r.bounds);
        }
        return any;
    }

    static float SafeDiv(float value, float scale)
    {
        float s = Mathf.Abs(scale) < 0.0001f ? 1f : scale;
        return value / s;
    }
}
