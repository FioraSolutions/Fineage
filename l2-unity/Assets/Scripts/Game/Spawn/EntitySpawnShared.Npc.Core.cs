using System;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public static partial class EntitySpawnShared
{
    public static void ApplyNpcIdentity(Entity npc, NpcSpawnRequest request)
    {
        EntityIdentity identity = request.Identity;
        Npcgrp npcgrp = request.Npcgrp;
        NpcName npcName = request.NpcName;

        Appearance appearance = new Appearance();
        // Server NpcInfo rhand/lhand wins when present (Mobius); otherwise the npcgrp table.
        int rhand = npcgrp.Rhand;
        int lhand = npcgrp.Lhand;
        if (NetNpcSession.TryGetEquipment(identity.Id, out int serverRhand, out int serverLhand))
        {
            if (serverRhand > 0)
                rhand = serverRhand;
            if (serverLhand > 0)
                lhand = serverLhand;
        }
        appearance.RHand = rhand;
        appearance.LHand = lhand;
        appearance.CollisionRadius = npcgrp.CollisionRadius;
        appearance.CollisionHeight = npcgrp.CollisionHeight;

        string packetName = identity.Name;
        string packetTitle = identity.Title;
        npc.Status = request.Status;
        npc.Stats = request.Stats;
        npc.Identity = identity;
        npc.Identity.NpcClass = npcgrp.ClassName;
        bool pet = PetVisuals.IsPet(identity.Owned, identity.SummonState, identity.NpcId);
        if (!pet)
        {
            npc.Identity.Name = npcName.Name;
            npc.Identity.Title = npcName.Title;
        }
        else
        {
            npc.Identity.Name = string.IsNullOrEmpty(packetName) ? npcName.Name : packetName;
            npc.Identity.Title = string.IsNullOrEmpty(packetTitle) ? npcName.Title : packetTitle;
        }
        if ((npc.Identity.Title == null || npc.Identity.Title.Length == 0) &&
            identity.EntityType == EntityType.Monster)
        {
            npc.Identity.Title = " Lvl: " + npc.Stats.Level;
        }

        npc.Identity.TitleColor = npcName.TitleColor;
        npc.Appearance = appearance;
        npc.SetDead(false);
        SeedNpcHpFromGrp(npc, npcgrp);
    }

    public static void ResetNpcRuntimeForSpawn(Entity npc)
    {
        if (npc == null)
            return;

        npc.Running = npc.Identity != null && npc.Identity.IsRunning;
        npc.InCombat = false;
        npc.IsSoulshotCharged = false;
        npc.IsSpiritshotCharged = false;
        npc.TargetId = 0;
        npc.Target = null;
        npc.LastTarget = null;
        npc.AttackTarget = null;
        npc.ActionSlot.Clear();
    }

    /// <summary>
    /// Run initialization while the instance stays inactive, then activate and register.
    /// On any failure the GameObject is destroyed and the exception propagates — no ghost clickable NPC.
    /// </summary>
    public static TEntity FinalizeNpcSpawnAfterInit<TEntity>(
        GameObject npcGo,
        EntityIdentity identity,
        TEntity npc,
        Action initializeWhileInactive,
        Action<TEntity> afterActivated,
        Action<TEntity> registerInWorld) where TEntity : Entity
    {
        if (npcGo == null)
            throw new ArgumentNullException(nameof(npcGo));
        if (initializeWhileInactive == null)
            throw new ArgumentNullException(nameof(initializeWhileInactive));

        try
        {
            initializeWhileInactive();
            npcGo.SetActive(true);
            ReapplyGroundAfterActivate(npcGo, identity);
            afterActivated?.Invoke(npc);
            registerInWorld?.Invoke(npc);
            return npc;
        }
        catch
        {
            npcGo.SetActive(false);
            UnityEngine.Object.Destroy(npcGo);
            throw;
        }
    }

    public static void InitializeNpcAnimation(NetworkAnimationController controller)
    {
        if (controller == null)
            return;

        Animator animator = controller.GetAnimator();
        if (animator != null)
        {
            animator.enabled = true;
            AnimPlayback.RestoreAnimatorSpeed(animator);
            // [agent 1] Every spawn starts from the controller's default state, whichever path issued the object. A
            // pooled monster that died holds Death at speed 0 on its last frame; ReturnToPool resets it, but an
            // Animator that reaches a living entity still in Death makes MonsterStateDeath refuse the hold and log
            // "Death state running on a living entity". Rebind + Update(0) is the same reset the pool does on return.
            if (animator.runtimeAnimatorController != null && animator.gameObject.activeInHierarchy)
            {
                animator.Rebind();
                animator.Update(0f);
            }
        }

        controller.Initialize();
        AnimPlayback.RestoreAnimatorSpeed(controller);
        controller.SetPAtkSpeed(1f);

        animator = controller.GetAnimator();
        if (animator == null)
            return;

        CrowdAnimTest.Apply(controller);
        CrowdAnimTest.KeepAnimatorUpdating(controller.gameObject);
        Entity entity = controller.GetComponent<Entity>() ?? controller.GetComponentInParent<Entity>();
        NpcIdleAnimationBootstrap.Apply(controller, entity);
    }

    public static void LogStriderAppear(string when, Entity entity, string detail = null)
    {
        if (entity == null || entity.Identity == null)
            return;
        int npcId = entity.Identity.NpcId;
        if (npcId != 12526 && npcId != 12527 && npcId != 12528)
            return;

        Animator animator = entity.GetComponentInChildren<Animator>(true);
        int waitHash = Animator.StringToHash("wait");
        bool hasWait = animator != null && animator.HasState(0, waitHash);
        bool isWait = animator != null && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == waitHash;
        string clip = "(none)";
        string controller = "(none)";
        string speed = "-";
        string enabled = "-";
        if (animator != null)
        {
            controller = animator.runtimeAnimatorController != null
                ? animator.runtimeAnimatorController.name
                : "(no controller)";
            speed = animator.speed.ToString("F3");
            enabled = animator.enabled.ToString() + " patkspd=" + animator.GetFloat("patkspd").ToString("F3");
            AnimatorClipInfo[] infos = animator.GetCurrentAnimatorClipInfo(0);
            if (infos.Length > 0 && infos[0].clip != null)
                clip = infos[0].clip.name + " w=" + infos[0].weight.ToString("F2");
        }

        Debug.Log(
            "[STRIDER_WAIT] when=" + when +
            " npc=" + npcId +
            " controller=" + controller +
            " enabled=" + enabled +
            " speed=" + speed +
            " hasWait=" + hasWait +
            " stateIsWait=" + isWait +
            " clip=" + clip +
            (string.IsNullOrEmpty(detail) ? "" : " " + detail));
    }

    public static bool IsStriderNpc(Entity entity)
    {
        if (entity == null || entity.Identity == null)
            return false;
        int npcId = entity.Identity.NpcId;
        return npcId == 12526 || npcId == 12527 || npcId == 12528;
    }
}
