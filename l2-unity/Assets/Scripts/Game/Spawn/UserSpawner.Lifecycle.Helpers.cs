using System;
using UnityEngine;

public sealed partial class UserSpawner
{
    public UserEntity Spawn(CharInfoDto info, IWorldSpawnRegistration world)
    {
        if (info == null || info.Identity == null || world == null)
            return null;

        EntityIdentity identity = info.Identity;
        PlayerAppearance appearance = info.Appearance;
        identity.RememberServerPosition();
        identity.EntityType = EntityType.User;

        CharacterRace race = (CharacterRace)appearance.Race;
        int playerClass = identity != null ? identity.PlayerClass : 0;
        int baseBefore = appearance != null ? appearance.BaseClass : -1;
        CharacterRaceAnimation raceId = CharacterRaceAnimationResolve.ResolveRaceAnimation(
            race, appearance, playerClass);
        // Debug.Log("[CHARINFO_CLASS] SPAWN nick=" + identity.Name +
            // " id=" + identity.Id +
            // " race=" + race +
            // " sex=" + (appearance != null ? appearance.Sex : -1) +
            // " classFirst=" + info.PacketClassFirst +
            // " classSecond=" + info.PacketClassSecond +
            // " playerClass=" + playerClass +
            // " baseBefore=" + baseBefore +
            // " baseAfter=" + (appearance != null ? appearance.BaseClass : -1) +
            // " raceId=" + raceId);

        CharacterBuilder builder = _characterBuilder != null ? _characterBuilder : CharacterPacketServices.Builder;
        if (builder == null)
            return null;

        GameObject go = builder.BuildCharacterBase(raceId, appearance, EntityType.User);
        if (go == null)
            return null;

        try
        {
            return SpawnUserAfterBareGoCreated(
                go,
                info,
                world,
                identity,
                appearance,
                race,
                raceId);
        }
        catch
        {
            if (go != null)
            {
                UserEntity partial = go.GetComponent<UserEntity>();
                if (world is World concreteWorld)
                    concreteWorld.DestroyAbortedUserSpawn(identity.Id, partial, go);
                else
                {
                    go.SetActive(false);
                    FineageObjectDestroy.Destroy(go);
                }
            }

            throw;
        }
    }

    UserEntity SpawnUserAfterBareGoCreated(
        GameObject go,
        CharInfoDto info,
        IWorldSpawnRegistration world,
        EntityIdentity identity,
        PlayerAppearance appearance,
        CharacterRace race,
        CharacterRaceAnimation raceId)
    {
        // Root only: server XYZ onto the walk mesh. Nothing here depends on gear or the animator, so the order of
        // visual init below cannot move the pawn (the old feet settle read bounds of a body that had no meshes yet).
        EntitySpawnShared.AdoptPawn(go, world.UsersContainer, identity.Name);

        UserEntity user = go.GetComponent<UserEntity>();
        if (user == null)
        {
            IPoolManager pool = ObjectPoolPacketServices.Pool;
            if (pool == null || !pool.ReturnToPool(ObjectType.User, go))
                FineageObjectDestroy.Destroy(go);
            return null;
        }

        ResetRuntime(user);
        user.Status = info.Status;
        user.Identity = identity;
        user.Stats = info.Stats;
        user.Appearance = appearance;
        user.Race = race;
        user.RaceId = raceId;
        user.Running = appearance.Running;
        user.SetDead(info.AlikeDead);
        // Debug.Log("[EntityAction:User] nick=" + identity.Name +
            // " spawn hp=" + user.Status.GetHp() +
            // " maxHp=" + user.Stats.MaxHp +
            // " deadFlag=" + user.GetDead() +
            // " isDead=" + user.IsDead() +
            // " alikeDead=" + info.AlikeDead +
            // " cp=" + (user.Status is PlayerStatus ps ? ps.Cp : 0));

        PlayerController playerController = go.GetComponent<PlayerController>();
        if (playerController != null)
            playerController.enabled = false;

        NetworkTransformShare share = go.GetComponent<NetworkTransformShare>();
        if (share != null)
            share.enabled = false;

        EntitySpawnShared.DisableLegacyPositionSync(go);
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
            localSimulatedCharacterController: false);

        NetworkAnimationController animation = EntitySpawnShared.RequireAnimation<NetworkAnimationController>(
            "UserSpawner", "user objectId=" + identity.Id + " name=" + identity.Name + " raceId=" + raceId, go);
        EntitySpawnShared.BindPawnAnimationManager(
            animation,
            EntitySpawnShared.ResolveSpawnAnimations(world),
            identity.Id);

        go.SetActive(true);

        UserGear gear = go.GetComponent<UserGear>();
        if (gear != null)
            gear.Initialize(identity.Id, raceId);

        user.Initialize();
        EntitySpawnShared.InvalidateAnimNotifyRendererCacheForGearChange(go);
        // Fade swaps in material instances. Snapshot must include armor/weapons equipped above,
        // otherwise a pooled body comes back with those pieces still at alpha 0.
        PooledInstance pooled = go.GetComponent<PooledInstance>();
        if (pooled != null)
            pooled.RecaptureSharedMaterials();

        EntitySpawnShared.RegisterAnimation(world, identity.Id, animation, user);
        EntitySpawnShared.InitializePlayerAnimation(animation, user);

        // Gear and animator are up: verify the race's sole-at-root contract once. No gravity for remotes —
        // the replicated root is placed, not simulated.
        PawnFeetProfile.VerifyOnce(raceId, go.transform, out _);

        user.UpdateRunSpeed(info.Stats.RunRealSpeed);
        user.UpdateWalkSpeed(info.Stats.WalkRealSpeed);
        user.UpdatePAtkSpeed((int)info.Stats.PAtkSpd);
        user.UpdateMAtkSpeed((int)info.Stats.MAtkSpd);
        user.LogSpeed("spawn packet RunReal=" + info.Stats.RunRealSpeed +
            " WalkReal=" + info.Stats.WalkRealSpeed +
            " BaseRun=" + info.Stats.BaseRunSpeed +
            " BaseWalk=" + info.Stats.BaseWalkingSpeed);
        // CharInfoSpeedLog.LogPacket(user, "OnCharInfo spawn");

        world.RegisterUser(user);
        if (info.AlikeDead || user.IsDead())
            EntityActionVisual.PlayDeath(user, true);
        else if (_appearFade != null)
            _appearFade.Begin(user);
        CrowdAnimTest.Apply(user);
        return user;
    }

}
