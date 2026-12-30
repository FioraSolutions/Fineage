using UnityEngine;
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
#endif

/// <summary>
/// Play Mode uses <see cref="Object.Destroy"/>; Edit Mode uses <see cref="Object.DestroyImmediate"/>
/// (delayed destroys are pumped on <see cref="EditorApplication.update"/> in the editor).
/// </summary>
public static class FineageObjectDestroy
{
    public static void Destroy(UnityEngine.Object obj)
    {
        Destroy(obj, 0f);
    }

    public static void Destroy(UnityEngine.Object obj, float delaySeconds)
    {
        if (obj == null)
            return;

        if (Application.isPlaying)
        {
            if (delaySeconds <= 0f)
                Object.Destroy(obj);
            else
                Object.Destroy(obj, delaySeconds);
            return;
        }

        if (delaySeconds <= 0f)
        {
            Object.DestroyImmediate(obj);
            return;
        }

#if UNITY_EDITOR
        EditModeDelayedDestroy.Schedule(obj, delaySeconds);
#else
        Object.DestroyImmediate(obj);
#endif
    }

#if UNITY_EDITOR
    static class EditModeDelayedDestroy
    {
        struct Entry
        {
            public UnityEngine.Object Target;
            public double DestroyAt;
        }

        static readonly List<Entry> Pending = new List<Entry>(16);
        static bool _hooked;

        public static void Schedule(UnityEngine.Object target, float delaySeconds)
        {
            if (target == null)
                return;
            EnsureHook();
            Pending.Add(new Entry
            {
                Target = target,
                DestroyAt = EditorApplication.timeSinceStartup + delaySeconds
            });
        }

        static void EnsureHook()
        {
            if (_hooked)
                return;
            _hooked = true;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                Entry entry = Pending[i];
                if (entry.Target == null)
                {
                    Pending.RemoveAt(i);
                    continue;
                }

                if (now >= entry.DestroyAt)
                {
                    Object.DestroyImmediate(entry.Target);
                    Pending.RemoveAt(i);
                }
            }

            if (Pending.Count == 0)
            {
                EditorApplication.update -= Tick;
                _hooked = false;
            }
        }
    }
#endif
}