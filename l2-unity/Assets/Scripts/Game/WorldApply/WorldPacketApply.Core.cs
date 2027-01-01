using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class WorldPacketApply
{
    public WorldPacketApply(
        HtmlWindow html,
        PlayerPositionSender positionSender,
        PlayerWorldApply playerApply,
        NpcWorldApply npcApply,
        MonsterWorldApply monsterApply,
        UserWorldApply userApply,
        GameManager gameManager,
        PacketApplyQueue applyQueue,
        IGameEventBus gameEvents)
    {
        _html = html;
        _positionSender = positionSender;
        _gameManager = gameManager;
        _applyQueue = applyQueue;
        _gameEvents = gameEvents;
        Register<PlayerEntity>(playerApply);
        Register<NpcEntity>(npcApply);
        Register<MonsterEntity>(monsterApply);
        Register<UserEntity>(userApply);
    }

    public void UpdateNpc(NpcInfoDto npcInfo)
    {
        if (GameWorld == null || npcInfo == null || npcInfo.Identity == null)
            return;
        if (!IsWorldSpawnReady())
            return;

        int objectId = npcInfo.Identity.Id;
        uint sessionGeneration = WorldSessionGeneration.Current;
        Entity entity = GameWorld.GetEntityNoLockSync(objectId);
        if (entity != null && NpcBodyLeftPacket(entity, npcInfo))
        {
            // SOE return: the body is still registered but fell with the unloaded tile.
            GameWorld.RemoveObject(objectId);
            entity = null;
        }
        if (entity == null)
        {
            if (SpawnFrameBudget.ShouldSuppressSpawn(objectId, sessionGeneration))
                return;
            if (!SpawnFrameBudget.TryConsumeSpawn())
            {
                QueueWorldNextFrame(apply =>
                {
                    if (SpawnFrameBudget.ShouldSuppressSpawn(objectId, sessionGeneration))
                        return;
                    apply.UpdateNpc(npcInfo);
                });
                return;
            }
            GameWorld.SpawnNpc(
                npcInfo.Identity,
                npcInfo.Status,
                npcInfo.Stats,
                out bool unresolvable,
                npcInfo.Appearance);

            // SpawnNpc bails silently when the npcgrp mesh cannot be resolved. Re-queueing such an
            // entry re-runs the same doomed attempt forever: the deferred action is put back on the
            // next batch, the batch is drained to the end every frame, so thousands of stale rows
            // spun at full CPU and the queue never drained (deferred grew past 35k). Drop the entry
            // from the knownlist instead so it stops being retried.
            if (unresolvable)
            {
                SpawnFrameBudget.RefundSpawnStart();
                int clearedPendingCastEvents = CountPendingAndOrphanCastEvents(objectId);
                StorageNpc.getInstance().RemoveNpc(objectId);
                _spawnAttempts.Remove(objectId);
                ClearExpectedSpawnState(objectId);
                ClearPendingNpcPackets(objectId);
                Debug.LogError(
                    "[WorldSpawn] npc spawn unresolvable objectId="
                    + objectId
                    + " npcId="
                    + npcInfo.Identity.NpcId
                    + " clearedPendingCastEvents="
                    + clearedPendingCastEvents);
                return;
            }

            if (GameWorld.GetEntityNoLockSync(objectId) == null && !GameWorld.IsNpcSpawnPending(objectId))
            {
                // Spawner not wired yet, or the prefab lacked its NpcEntity. Retrying is right, but
                // bounded: an unbounded retry is what turned a bad prefab into a permanent stall.
                SpawnFrameBudget.RefundSpawnStart();
                int attempts;
                _spawnAttempts.TryGetValue(objectId, out attempts);
                attempts++;
                if (attempts > MaxSpawnAttempts)
                {
                    _spawnAttempts.Remove(objectId);
                    StorageNpc.getInstance().RemoveNpc(objectId);
                    ClearExpectedSpawnState(objectId);
                    ClearPendingNpcPackets(objectId);
                    return;
                }

                _spawnAttempts[objectId] = attempts;
                QueueWorldNextFrame(apply =>
                {
                    if (SpawnFrameBudget.ShouldSuppressSpawn(objectId, sessionGeneration))
                        return;
                    apply.UpdateNpc(npcInfo);
                });
                return;
            }

            if (GameWorld.GetEntityNoLockSync(objectId) != null)
                CompleteAsyncNpcSpawn(objectId);
        }
        else
            GameWorld.UpdateNpc(entity, npcInfo);
    }

    /// <summary>
    /// A repeat NpcInfo for a body that walked a few metres is left alone. A body that dropped
    /// through an unloaded tile (or sat in another square) is rebuilt at the packet position.
    /// </summary>
    static bool NpcBodyLeftPacket(Entity entity, NpcInfoDto npcInfo)
    {
        if (entity == null || npcInfo == null || npcInfo.Identity == null)
            return false;
        Vector3 have = entity.transform.position;
        Vector3 want = npcInfo.Identity.Position;
        float dx = have.x - want.x;
        float dz = have.z - want.z;
        if (dx * dx + dz * dz > 9f)
            return true;
        return Mathf.Abs(have.y - want.y) > 4f;
    }
}
