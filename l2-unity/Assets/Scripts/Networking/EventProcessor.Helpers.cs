using System;
using System.Collections.Concurrent;
using UnityEngine;

public partial class EventProcessor : MonoBehaviour, IEventQueue
{
    public void WireGameApply(WorldPacketApply worldApply)
    {
        if (worldApply != null)
        {
            _worldApply = worldApply;
            NetworkingPacketServices.Bind(worldApply: worldApply);
        }
    }

    private void Start()
    {
        IWorldSpawnContext world = NetworkingPacketServices.GameWorld;
        NetworkingPacketServices.BindSpawnContext(world);
        NetworkingPacketServices.Bind(worldApply: _worldApply);
        if (world != null && world.OfflineMode)
        {
            this.enabled = false;
            return;
        }
    }

    public void QueueEvent(Action action)
    {
        if (action == null)
            return;
        lock (_batchGate)
        {
            _batches[_writeBatch].Enqueue(action);
            System.Threading.Interlocked.Increment(ref _pending);
        }
    }

    /// <summary>
    /// Clears game-scope <see cref="WorldPacketApply"/> wiring on app <see cref="EventProcessor"/> (#2825).
    /// Does not drain the queue — stale game applies are dropped via <see cref="GameScopeApplyGeneration"/>.
    /// </summary>
    public static void ClearGameScopeWorldApplyWire()
    {
        EventProcessor processor = _instance;
        if (processor != null)
            processor._worldApply = null;
    }

    private void Update()
    {
        SpawnFrameBudget.BeginFrame();

        ConcurrentQueue<Action> batch;
        lock (_batchGate)
        {
            ConcurrentQueue<Action> write = _batches[_writeBatch];
            if (write.IsEmpty)
                return;

            batch = write;
            _writeBatch ^= 1;
        }

        Action action;
        while (batch.TryDequeue(out action))
        {
            System.Threading.Interlocked.Decrement(ref _pending);
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        PacketApplyLog.EndBatch();
    }
}
