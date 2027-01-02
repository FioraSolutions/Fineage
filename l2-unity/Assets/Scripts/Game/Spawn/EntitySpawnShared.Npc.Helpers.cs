using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;

public static partial class EntitySpawnShared
{
    static readonly HashSet<string> LoggedNpcSkinnedBounds = new HashSet<string>();
    public static void LogStriderGait(string when, Entity entity, string detail = null)
    {
        if (!IsStriderNpc(entity))
            return;

        Animator animator = entity.GetComponentInChildren<Animator>(true);
        string state = "-";
        string clip = "(none)";
        if (animator != null)
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            if (info.IsName("run"))
                state = "run";
            else if (info.IsName("walk"))
                state = "walk";
            else if (info.IsName("wait"))
                state = "wait";
            else if (info.IsName("atk01"))
                state = "atk01";
            else if (info.IsName("atkwait"))
                state = "atkwait";
            else
                state = "other";
            AnimatorClipInfo[] infos = animator.GetCurrentAnimatorClipInfo(0);
            if (infos.Length > 0 && infos[0].clip != null)
                clip = infos[0].clip.name;
        }

        IMoveAllCharacters moves = MoveAllCharactersPacketServices.Moves;
        bool moving = moves != null && moves.IsMoving(entity.Identity.Id);
        string action = entity.ActionSlot != null ? entity.ActionSlot.Action.ToString() : "-";
        Debug.Log(
            "[STRIDER_GAIT] when=" + when +
            " npc=" + entity.Identity.NpcId +
            " id=" + entity.Identity.Id +
            " active=" + entity.gameObject.activeInHierarchy +
            " action=" + action +
            " moving=" + moving +
            " running=" + entity.Running +
            " inCombat=" + entity.InCombat +
            " state=" + state +
            " clip=" + clip +
            (string.IsNullOrEmpty(detail) ? "" : " " + detail));
    }

    static void SeedNpcHpFromGrp(Entity npc, Npcgrp npcgrp)
    {
        if (npc == null || npcgrp == null || npc.Stats == null || npc.Status == null)
            return;

        // Zone EntitySpawn already seeded MaxHp/CurHp (#522). Overwriting with npcgrp made
        // select-target StatusUpdate look like damage and play hit SFX.
        if (npc.Stats.MaxHp > 1)
            return;

        int grpHp = Mathf.Max(1, Mathf.RoundToInt(npcgrp.MaxHp));
        if (grpHp <= 1)
            return;

        npc.Stats.MaxHp = grpHp;
        npc.Status.SetHp(grpHp);
    }

    public static void BindGearAndAnimation(Entity entity, GameObject go, IAnimationController controller)
    {
        if (go != null)
        {
            EnsureNpcVisualPolicy(go, entity);
            Gear gear = EnsureNpcGear(go, entity);
            if (gear != null)
                gear.Initialize(entity.Identity.Id, entity.RaceId);
        }

        entity.Initialize();
    }

    static Gear EnsureNpcGear(GameObject go, Entity entity)
    {
        if (go == null || entity == null || entity.Appearance == null)
            return go != null ? go.GetComponent<Gear>() : null;

        bool needsWeapons = entity.Appearance.RHand > 0 || entity.Appearance.LHand > 0;
        Gear gear = go.GetComponent<Gear>();
        if (gear == null && needsWeapons)
        {
            gear = go.AddComponent<Gear>();
            Debug.Log(
                "[NpcGear] added Gear for npc id="
                + entity.Identity.NpcId
                + " mesh="
                + go.name
                + " rhand="
                + entity.Appearance.RHand
                + " lhand="
                + entity.Appearance.LHand);
        }

        return gear;
    }

    static void EnsureNpcVisualPolicy(GameObject go, Entity entity)
    {
        if (go == null)
            return;

        L2ActorMeshPolicy.DisableSkeletonPlaceholders(go.transform);
        L2ActorMeshPolicy.DisableAlphaOverlays(go.transform);

        int npcId = entity != null && entity.Identity != null ? entity.Identity.NpcId : 0;
        float? collisionHeightMeters = entity != null && entity.Appearance != null
            ? (float?)entity.Appearance.CollisionHeight
            : null;
        float bodyHeight = NpcSkinnedBoundsPolicy.ExpectedBodyHeightMeters(collisionHeightMeters);
        float maxHeight = NpcSkinnedBoundsPolicy.MaxSkinnedBoundsHeightMeters(bodyHeight);
        SkinnedMeshRenderer[] skins = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer smr = skins[i];
            if (smr == null || !smr.enabled)
                continue;
            float h = smr.bounds.size.y;
            if (L2ActorMeshPolicy.IsSkeletonPlaceholder(smr.name)
                || L2ActorMeshPolicy.IsAlphaOverlayRenderer(smr))
            {
                smr.enabled = false;
                continue;
            }

            if (h > maxHeight)
            {
                string logKey = npcId + "@" + smr.name;
                if (!LoggedNpcSkinnedBounds.Add(logKey))
                    continue;

                bool severe = h > maxHeight * 1.45f;
                string msg =
                    "[NpcMesh] distorted skinned bounds mesh="
                    + smr.name
                    + " npcId="
                    + npcId
                    + " height="
                    + h.ToString("F2")
                    + "m limit="
                    + maxHeight.ToString("F2")
                    + "m material="
                    + (smr.sharedMaterial != null ? smr.sharedMaterial.name : "(null)");
                if (severe)
                    Debug.LogError(msg);
                else
                    Debug.LogWarning(msg + " (may be weapon reach; not necessarily a bad mesh)");
            }

            Material mat = smr.sharedMaterial;
            if (mat != null)
            {
                L2ActorMaterialSetup.LogMissingBaseMapOnce(mat, smr.sharedMesh != null ? smr.sharedMesh.name : smr.name);
                if (L2ActorMaterialSetup.MaterialLooksLikeActorOpaqueMismatch(mat))
                    L2ActorMaterialSetup.LogOpaqueAlphaMismatch(mat, smr.name);
            }
        }
    }

    /// <summary>
    /// The pawn's animation controller (<typeparamref name="T"/>), or a throw naming who it was for and which prefab instance lacks it (#2226 5b).
    /// A pawn without one can't register for animation or skill casts (SkillRun OpenCast needs a registered pawn), so a
    /// spawner must not skip the registration silently.
    /// </summary>
    public static T RequireAnimation<T>(string spawner, string subject, GameObject go) where T : Component
    {
        T controller = FindOnPrefab<T>(go);
        if (controller != null)
            return controller;
        throw new System.InvalidOperationException(
            "[" + spawner + "] " + subject + ": prefab '" + (go != null ? go.name : "<null>")
            + "' has no " + typeof(T).Name + ", so the pawn can't register for animation or skill casts");
    }

    public static string NpcSubject(Entity npc, Npcgrp npcgrp)
    {
        return "npcId=" + npc.Identity.NpcId + " class=" + npcgrp.ClassName + " mesh=" + npcgrp.Mesh
            + " (" + ImportedMeshFolders.Where(npcgrp.Mesh) + ")";
    }

    static IAnimationManager _editModeSpawnAnimationsFallback;

    /// <summary>Non-<see cref="World"/> spawn registrations may register a fallback roster manager (EditMode fakes).</summary>
    public static void SetEditModeSpawnAnimationFallback(IAnimationManager manager)
    {
        _editModeSpawnAnimationsFallback = manager;
    }

    public static IAnimationManager ResolveSpawnAnimations(IWorldSpawnRegistration world)
    {
        if (world is World unityWorld)
            return unityWorld.SpawnAnimations;

        if (_editModeSpawnAnimationsFallback != null)
            return _editModeSpawnAnimationsFallback;

        throw new InvalidOperationException(
            "[EntitySpawnShared] ResolveSpawnAnimations: spawn world is not "
            + typeof(World).Name
            + " and no EditMode spawn animation fallback is set — the animation manager for this pawn was not resolved.");
    }

    public static void BindPawnAnimationManager(
        BaseAnimationController body,
        IAnimationManager manager,
        int objectId)
    {
        if (body == null)
            throw new ArgumentNullException(nameof(body));
        if (manager == null)
        {
            throw new InvalidOperationException(
                "[EntitySpawnShared] BindPawnAnimationManager objectId=" + objectId
                + " pawn=" + (body != null ? body.name : "<null>")
                + ": no IAnimationManager — AppLifetimeScope did not register AnimationManager.");
        }

        body.SetAnimationManager(manager);
        if (objectId != 0)
            body.SetObjectId(objectId);
    }

    public static void RegisterAnimation(IWorldSpawnRegistration world, int objectId, IAnimationController controller, Entity entity)
    {
        // Every spawner returns before spawning when it has no world (NpcSpawner.Helpers:7, MonsterSpawner.Core:14,
        // UserSpawner.Lifecycle.Helpers:8, PlayerSpawner.Helpers:12), and RequireAnimation has already refused a pawn with no
        // controller, so neither is a legitimate input here: a pawn that was spawned but not registered can never cast.
        if (world == null)
            throw new System.InvalidOperationException(
                "[EntitySpawnShared] RegisterAnimation objectId=" + objectId + " entity=" + (entity != null ? entity.name : "<null>")
                + ": no world to register the animation in");
        if (controller is BaseAnimationController body)
        {
            IAnimationManager spawnAnimations = ResolveSpawnAnimations(world);
            if (spawnAnimations != null)
                BindPawnAnimationManager(body, spawnAnimations, objectId);
        }
        world.RegisterSpawnAnimation(objectId, controller, entity);
    }

    public static void ApplyNpcCollisionVisualScale(GameObject go, Npcgrp npcgrp)
    {
        if (go == null || npcgrp == null || npcgrp.CollisionHeight <= 0.01f)
            return;

        float targetHeight = npcgrp.CollisionHeight;
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
            return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                bounds.Encapsulate(renderers[i].bounds);
        }

        float meshHeight = bounds.size.y;
        if (meshHeight > 0.001f && meshHeight < targetHeight * 0.45f)
        {
            float scale = targetHeight / meshHeight;
            Transform root = go.transform;
            root.localScale = root.localScale * scale;
            Debug.Log(
                "[NpcScale] structure mesh="
                + go.name
                + " npcgrp="
                + npcgrp.ClassName
                + " meshHeight="
                + meshHeight.ToString("F3")
                + "m target="
                + targetHeight.ToString("F3")
                + "m scale="
                + scale.ToString("F3"));
        }

        CharacterController cc = go.GetComponent<CharacterController>();
        if (cc != null)
        {
            cc.height = Mathf.Max(targetHeight, cc.height);
            cc.radius = Mathf.Max(npcgrp.CollisionRadius, cc.radius);
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
        }
    }

    /// <summary>
    /// Original Interlude pawn size: the npcgrp class defaultproperties <c>DrawScale</c> (e.g.
    /// lineagenpc.u/broadcasting_tower.uc:51 <c>DrawScale=3.0</c>, the Dark Elven Village crystal, #2329).
    /// Absolute on the root (prefab roots are scale 1), so a pooled instance never keeps a previous pawn's scale.
    /// Runs after <see cref="ApplyNpcCollisionVisualScale"/>, whose collision-height guess must not override the original value.
    /// </summary>
    public static void ApplyNpcClassDrawScale(GameObject go, Npcgrp npcgrp)
    {
        if (go == null)
            return;
        if (npcgrp == null)
            throw new System.InvalidOperationException(
                "[NpcDrawScale] npcId=?"
                + ": no npcgrp row, cannot resolve the original class DrawScale");
        float drawScale = Ue2NpcDrawScale.Resolve(npcgrp.NpcId, npcgrp.ClassName);
        go.transform.localScale = Vector3.one * drawScale;
    }

    public static void ApplyNpcMoveSpeeds(Entity npc, bool useRealPAtk)
    {
        if (useRealPAtk)
            npc.UpdateNpcPAtkSpd((int)npc.Stats.PAtkRealSpeed);
        else
            npc.UpdateNpcPAtkSpd((int)npc.Stats.PAtkSpd);
        npc.UpdateNpcRunningSpd(npc.Stats.RunRealSpeed);
        npc.UpdateNpcWalkSpd(npc.Stats.WalkRealSpeed);
        if (npc.Stats.MAtkSpd > 0)
            npc.UpdateNpcMAtkSpd((int)npc.Stats.MAtkSpd);
        npc.Running = npc.Identity.IsRunning;
    }
}
