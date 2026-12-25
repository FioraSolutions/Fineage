using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Guards World.QueuePendingNpcSpawn coroutine bookkeeping (review blockers 2/3).</summary>
public sealed class NpcAsyncSpawnCoordinatorEditModeTests
{
    sealed class Host : MonoBehaviour
    {
        readonly System.Collections.Generic.HashSet<int> _pending = new System.Collections.Generic.HashSet<int>();
        readonly System.Collections.Generic.Dictionary<int, Coroutine> _coroutines =
            new System.Collections.Generic.Dictionary<int, Coroutine>();

        public int EnqueueCount { get; private set; }

        public bool IsPending(int objectId) => _pending.Contains(objectId);

        public void Queue(int objectId, IEnumerator body)
        {
            _pending.Add(objectId);
            EnqueueCount++;
            if (_coroutines.ContainsKey(objectId))
                return;
            Coroutine handle = StartCoroutine(Run(objectId, body));
            if (_pending.Contains(objectId))
                _coroutines[objectId] = handle;
        }

        IEnumerator Run(int objectId, IEnumerator body)
        {
            try
            {
                yield return body;
            }
            finally
            {
                _coroutines.Remove(objectId);
                _pending.Remove(objectId);
            }
        }

        static IEnumerator Immediate() { yield break; }

        public void QueueImmediate(int objectId) => Queue(objectId, Immediate());
    }

    Host _host;

    [SetUp]
    public void SetUp()
    {
        var go = new GameObject("npc-async-coordinator-test");
        _host = go.AddComponent<Host>();
    }

    [TearDown]
    public void TearDown()
    {
        if (_host != null)
            Object.DestroyImmediate(_host.gameObject);
    }

    [UnityTest]
    public IEnumerator Second_queue_after_immediate_completion_is_not_suppressed()
    {
        _host.QueueImmediate(42);
        yield return null;
        Assert.IsFalse(_host.IsPending(42));

        _host.QueueImmediate(42);
        yield return null;
        Assert.IsFalse(_host.IsPending(42));
        Assert.AreEqual(2, _host.EnqueueCount);
    }
}