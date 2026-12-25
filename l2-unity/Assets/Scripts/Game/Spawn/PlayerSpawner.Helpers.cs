using UnityEngine;

public sealed partial class PlayerSpawner
{
    public PlayerEntity Spawn(
        EntityIdentity identity,
        PlayerStatus status,
        PlayerStats stats,
        PlayerAppearance appearance,
        IWorldSpawnRegistration world)
    {
        if (identity == null || world == null)
            return null;

        identity.RememberServerPosition();
        identity.EntityType = EntityType.Player;

        CharacterRace race = (CharacterRace)appearance.Race;
        int playerClass = identity != null ? identity.PlayerClass : 0;
        CharacterRaceAnimation raceId = CharacterRaceAnimationResolve.ResolveRaceAnimation(
            race, appearance, playerClass);
        // Debug.Log("PlayerSpawner body race=" + race +
            // " sex=" + (appearance != null ? appearance.Sex : -1) +
            // " playerClass=" + playerClass +
            // " baseClass=" + (appearance != null ? appearance.BaseClass : -1) +
            // " raceId=" + raceId);

        GameObject go = _characterBuilder.BuildCharacterBaseInterlude(raceId, appearance, identity.EntityType);
        if (go == null)
            return null;

        EntitySpawnShared.AdoptPawn(go, world.UsersContainer, identity.Name);

        PlayerEntity player = go.GetComponent<PlayerEntity>();
        player.Status = status;
        player.Identity = identity;
        player.Stats = stats;
        player.Appearance = appearance;
        player.Race = race;
        player.RaceId = raceId;
        player.Running = appearance.Running;
        player.SetDead(false);

        NetworkTransformShare share = go.GetComponent<NetworkTransformShare>();
        if (share != null)
            share.enabled = true;
        EntitySpawnShared.DisableLegacyPositionSync(go);
        PlayerController controller = go.GetComponent<PlayerController>();
        if (controller == null)
        {
            // Debug.LogError("PlayerSpawner: PlayerController missing on " + go.name);
            UnityEngine.Object.Destroy(go);
            return null;
        }
        EnsureLocalPlayerComponents(go);
        controller.enabled = true;
        controller.Initialize();
        App.InjectGameObject(go);
        EntitySpawnShared.PlaceUserPawnForSpawn(
            go,
            identity,
            raceId,
            appearance,
            identity.PlayerClass,
            appearance.Sex,
            identity.Position,
            identity.Heading,
            localSimulatedCharacterController: true);
        go.SetActive(true);

        PlayerAnimationController animation = EntitySpawnShared.RequireAnimation<PlayerAnimationController>(
            "PlayerSpawner", "local player objectId=" + identity.Id + " name=" + identity.Name + " raceId=" + raceId, go);
        EntitySpawnShared.RegisterAnimation(world, identity.Id, animation, player);

        Gear gear = go.GetComponent<Gear>();
        if (gear != null)
            gear.Initialize(player.Identity.Id, player.RaceId);

        PlayerStats statsIntr = (PlayerStats)player.Stats;
        player.Initialize();
        // Face/hair after Initialize (#933); then remap armor SMRs onto live skeleton.
        if (gear is UserGear userGear)
        {
            _characterBuilder.AttachFaceAndHair(userGear, raceId, appearance);
            userGear.SyncSkinnedMeshes();
        }
        float run = statsIntr.RunRealSpeed > 0.001f ? statsIntr.RunRealSpeed : 120f;
        float walk = statsIntr.WalkRealSpeed > 0.001f ? statsIntr.WalkRealSpeed : 80f;
        player.UpdateRunSpeed(run);
        player.UpdateWalkSpeed(walk);
        // Direct apply — Guarantees PlayerController has speeds even if anim path threw.
        controller.UpdateRunSpeed(StatsConverterPacketServices.Converter.ConvertStat(Stat.SPEED, run));
        controller.UpdateWalkSpeed(StatsConverterPacketServices.Converter.ConvertStat(Stat.SPEED, walk));
        player.UpdatePAtkSpeedPlayer((int)statsIntr.BasePAtkSpeed);
        player.UpdateMAtkSpeed((int)statsIntr.MAtkSpd);

        CameraController camera = _camera != null ? _camera : CameraPacketServices.Controller;
        if (camera != null)
        {
            camera.enabled = true;
            Camera unityCam = camera.GetComponent<Camera>();
            if (unityCam != null)
                unityCam.enabled = true;
            camera.SetTarget(go);
            camera.SetHeading(identity.OrigHeading);
        }

        if (_characterInfo != null)
            _characterInfo.UpdateValues();
        PlayerStateMachine.AdoptFromPlayer(player, _rebirth);
        if (PlayerStatePacketServices.PlayerState != null)
            PlayerStatePacketServices.PlayerState.Player = player;

        EntitySpawnShared.InitializePlayerAnimation(animation, player);
        EntitySpawnShared.FinalizePlayerSpawnGear(player);
        world.RegisterPlayer(player);
        AbnormalStatusUpdateApplyIncomingPacketServices.FlushPendingSelfTargetEffects();
        return player;
    }

    public void UpdateInfo(Entity entity, UserInfoDto userInfo)
    {
        if (entity == null || userInfo == null || !(entity is PlayerEntity))
            return;

        PlayerEntity player = (PlayerEntity)entity;
        PlayerAppearance packetAppearance = userInfo.PlayerInfoInterlude.Appearance;
        if (player.Appearance != null && packetAppearance != null)
        {
            PlayerPawnCollisionApply.MergePacketThenEnsure(
                player.Appearance,
                packetAppearance,
                player.Identity != null ? player.Identity.PlayerClass : 0,
                player.Appearance is PlayerAppearance live ? live.Sex : packetAppearance.Sex);
        }

        // GearFlowLog.Info("PlayerSpawner.UpdateInfo " +
            // GearFlowLog.Entity(player) + " " + GearFlowLog.Paperdoll(player));
        PlayerStats statsIntr = userInfo.PlayerInfoInterlude.Stats;
        player.UpdateRunSpeed(statsIntr.RunRealSpeed);
        player.UpdateWalkSpeed(statsIntr.WalkRealSpeed);
        player.UpdatePAtkSpeedPlayer((int)statsIntr.BasePAtkSpeed);
        player.UpdateMAtkSpeed((int)statsIntr.MAtkSpd);
        player.RefreshVisuals();
    }

    // The female Player_* prefabs (FFighter, FMagic, FElf, FDarkElf, FDwarf) never got the root components the male
    // ones carry: no NpcCursorManager left the OS cursor in place of the L2 cursor (no attack/talk/pickup cursor
    // either), and no PlayerTeleport made World.TeleportTo throw. Add them at spawn instead of editing each prefab.
    static void EnsureLocalPlayerComponents(GameObject go)
    {
        if (go.GetComponent<NpcCursorManager>() == null)
            go.AddComponent<NpcCursorManager>();
        if (go.GetComponent<PlayerTeleport>() == null)
            go.AddComponent<PlayerTeleport>();
    }
}
