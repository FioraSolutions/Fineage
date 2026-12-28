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
    /// Drops queued main-thread applies and clears game-scope <see cref="WorldPacketApply"/> wiring (#2825).
    /// </summary>
    public static void DiscardPendingGameApplies()
    {
        EventProcessor processor = _instance;
        if (processor == null)
            return;

        processor.DiscardPendingGameAppliesInstance();
    }

    void DiscardPendingGameAppliesInstance()
    {
        lock (_batchGate)
        {
            while (_batches[0].TryDequeue(out _))
                System.Threading.Interlocked.Decrement(ref _pending);
            while (_batches[1].TryDequeue(out _))
                System.Threading.Interlocked.Decrement(ref _pending);
            if (_pending < 0)
                System.Threading.Interlocked.Exchange(ref _pending, 0);
        }

        _worldApply = null;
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
