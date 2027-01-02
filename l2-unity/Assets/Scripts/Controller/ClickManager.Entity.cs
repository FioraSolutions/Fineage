using System;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class ClickManager
{
    public void SetMasks(LayerMask entityMask, LayerMask clickThroughMask)
    {
        _entityMask = entityMask;
        _clickThroughMask = clickThroughMask;
    }

    static Transform ResolveLocalPlayerRoot()
    {
        Entity local = DomainPacketServices.LocalPlayer;
        if (local != null)
            return local.transform;
        PlayerController player = ControllerPacketServices.Player;
        return player != null ? player.transform : null;
    }

    static Camera ResolvePickCamera()
    {
        CameraController controller = CameraPacketServices.Controller;
        if (controller != null)
        {
            Camera cam = controller.GetComponent<Camera>();
            if (cam != null && cam.enabled && cam.gameObject.activeInHierarchy)
                return cam;
        }

        return Camera.main;
    }

    public void OnClickOnEntity()
    {
        // Mobius: a caster cannot start an attack mid-cast; the click only reselects.
        if (MagicSkillPresentation.IsLocalCastLocked)
            return;

        if (ConnectionHealth.BlocksActions)
            return;

        TargetData clickTarget = new TargetData(_targetObjectData);
        if (clickTarget == null || clickTarget.Identity == null)
        {
            return;
        }

        IZoneTransport game = ZoneCommands.Transport;
        if (game == null)
            return;

        // Already selected monster → melee attack intent. Ctrl force-attacks players / NPCs / mobs
        // (FineageZoneTransport also keys off GameCtrl.IsHeld so the first Ctrl-click swings).
        Entity clickedEntity = clickTarget.GetEntity();
        bool sameSelected = Targets != null &&
            Targets.HasTarget() &&
            Targets.Target.Identity != null &&
            Targets.Target.Identity.Id == clickTarget.Identity.Id &&
            !clickTarget.IsDead();
        bool isMonster = clickedEntity is MonsterEntity &&
            !PetVisuals.IsPet(clickTarget.Identity.Owned, clickTarget.Identity.SummonState, clickTarget.Identity.NpcId);
        if (Targets != null && sameSelected && (isMonster || GameCtrl.IsHeld))
            Targets.SetAttackTarget();

        if (clickedEntity is PlayerEntity && !GameCtrl.IsHeld
            && (NetPlayerStoreRegistry.IsManufactureStore(clickTarget.Identity.Id)
                || NetPlayerStoreRegistry.IsBrowsingStore(clickTarget.Identity.Id)))
        {
            ZoneCommands.Send(new RequestPrivateStoreListCommand(clickTarget.Identity.Id));
            return;
        }

        // #2464: a click on the already selected own pet / servitor is the Interlude talk that opens
        // PetWnd / SummonedWnd (Mobius PetAction / SummonAction → PetStatusShow). The click still goes to the zone.
        if (PetWindowPacketServices.IsTalkToOwnSummon(clickTarget.Identity.Owned, sameSelected, GameCtrl.IsHeld))
            PetWindowPacketServices.ShowForTalk();

        bool forceAttackWire = GameCtrl.IsHeld;
        var l2jpos = clickTarget.Identity.GetL2jPos();
        ZoneCommands.Send(new ClickActionCommand(
            clickTarget.Identity.Id, (int)l2jpos.x, (int)l2jpos.y, (int)l2jpos.z, 0, forceAttackWire));
    }

}
