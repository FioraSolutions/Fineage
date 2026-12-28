using System;
using UnityEngine;

public sealed partial class ParticleStreamRuntime
{
    void Spawn(float now, float deltaTime)
    {
        int maxCount = Mathf.Max(1, _authoring.maxCount);
        int remaining = _authoring.respawnDeadParticles
            ? CountInactiveSlots()
            : Mathf.Max(0, maxCount - _spawn.SpawnedTotal);
        if (remaining <= 0)
        {
            if (!_authoring.respawnDeadParticles)
            {
                Stop(EmitterStopMode.Drain);
            }

            return;
        }

        if (_authoring.isBurstSpawning && !_spawn.BurstFinished)
        {
            int burst = remaining;
            for (int i = 0; i < burst; i++)
            {
                if (!TryActivateFreeSlot(now))
                {
                    break;
                }
            }

            _spawn.BurstFinished = true;
            if (!_authoring.respawnDeadParticles)
            {
                Stop(EmitterStopMode.Drain);
            }

            return;
        }

        int toSpawn = _spawn.ConsumeRate(deltaTime, _authoring.countPerSecond, remaining);
        for (int i = 0; i < toSpawn; i++)
        {
            if (!TryActivateFreeSlot(now))
            {
                return;
            }
        }

        if (!_authoring.respawnDeadParticles && _spawn.SpawnedTotal >= maxCount)
        {
            Stop(EmitterStopMode.Drain);
        }
    }

    bool TryActivateFreeSlot(float now)
    {
        int slot = FindFreeSlot();
        if (slot < 0)
        {
            return false;
        }

        // RespawnDeadParticles: keep the authored phase only when this slot died since the
        // previous tick. A slot that stayed empty longer, or a replayed effect, starts at now.
        // slotBirth is the simulation birth (stored in _spawnTimes). shaderStartTime subtracts
        // warmup once, for the shader only.
        float slotBirth = now;
        if (_authoring.respawnDeadParticles && _spawnTimes != null && slot < _spawnTimes.Length && _particleLifetime > 0f)
        {
            float previousBirth = _spawnTimes[slot];
            if (previousBirth > 0f)
            {
                float death = previousBirth + _particleLifetime;
                bool diedSinceLastTick = death <= now && death > _lastTick - 1e-4f;
                float dtSinceLast = _lastTick > 0f ? now - _lastTick : 0f;
                bool hostLoopStep = _authoring.hostOwnedEmission &&
                                    !_authoring.hasFixedDuration &&
                                    dtSinceLast >= _particleLifetime - 1e-4f &&
                                    now >= death - 1e-4f;
                if (hostLoopStep)
                {
                    slotBirth = previousBirth + _particleLifetime;
                }
                else if (diedSinceLastTick)
                {
                    slotBirth = previousBirth +
                                _particleLifetime * Mathf.Floor((now - previousBirth) / _particleLifetime);
                }
            }
        }

        float shaderStartTime = slotBirth - _warmupAgeAtSpawn;
        float seed = UnityEngine.Random.Range(-100f, 100f);
        Vector4 spawnLocationAddUe = ResolveSpawnLocationAddUe(now);
        CaptureSpawnObjectToWorld(slot);
        _simulation.EnsureLifetime(_slots.Count);
        if (_batch.Bound)
        {
            _simulation.ActivateGpuSlot(
                slot,
                slotBirth,
                shaderStartTime,
                seed,
                _meshRandBase,
                _spriteRandBase,
                _active,
                _spawnTimes,
                spawnLocationAddUe);
        }
        else
        {
            Renderer renderer = _slots.Particles != null && slot < _slots.Particles.Length
                ? _slots.Particles[slot]
                : null;
            if (renderer != null)
            {
                _slots.ApplyCoordinateSystemToGoSlot(slot, _authoring.coordinateSystem);
                renderer.gameObject.SetActive(true);
            }

            _simulation.MarkSlotActive(slot, slotBirth, _active, _spawnTimes);
            _slots.ActivateGoSlot(slot, shaderStartTime, seed, _meshRandBase, _spriteRandBase);
            ApplyLifeStretchToRenderer(renderer);
        }

        _spawn.SpawnedTotal++;
        _cursor = slot + 1;
        if (_cursor >= _slots.Count)
        {
            _cursor = 0;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!_loggedFirstSpawn)
        {
            _loggedFirstSpawn = true;
            float shaderAge = now - shaderStartTime;
            bool deadInShader = shaderAge >= _particleLifetime - 0.01f;
            // Debug.Log(
                // "[ParticleGroupV2] first spawn '" + (string.IsNullOrEmpty(DebugName) ? "?" : DebugName) +
                // "' slot=" + slot +
                // "/" + _slots.Count +
                // " gpu=" + _batch.Bound +
                // " now=" + now.ToString("0.###") +
                // " shaderStart=" + shaderStartTime.ToString("0.###") +
                // " shaderAge=" + shaderAge.ToString("0.###") +
                // " simLife=" + _particleLifetime.ToString("0.###") +
                // (deadInShader ? " DEAD_IN_SHADER_AT_SPAWN" : string.Empty));
            ParticleGroupV2 compareHost = _host as ParticleGroupV2;
            if (compareHost != null && compareHost.CompareLogEnabled)
            {
                // ParticleGroupV2CompareLog.WriteSpawn(
                    // compareHost,
                    // slot,
                    // _slots.Count,
                    // now,
                    // shaderStartTime,
                    // _particleLifetime);
            }

            // if (NpcDeco2911Trace.Matches(DebugName))
            {
                // NpcDeco2911Trace.Log(
                    // "FIRST SPAWN slot=" + slot +
                    // " gpu=" + _batch.Bound +
                    // " spawnedTotal=" + _spawn.SpawnedTotal +
                    // (deadInShader ? " DEAD_IN_SHADER_AT_SPAWN" : " alive"));
            }
        }
#endif

        return true;
    }
}
