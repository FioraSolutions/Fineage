using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Snapshots and restores Bool / Int / Float animator parameters (never triggers) across Rebind and controller swaps.
/// </summary>
public static class AnimatorNonTriggerParameters
{
    public sealed class Snapshot
    {
        internal readonly ParameterEntry[] Entries;

        internal Snapshot(ParameterEntry[] entries)
        {
            Entries = entries ?? Array.Empty<ParameterEntry>();
        }
    }

    internal struct ParameterEntry
    {
        public int hash;
        public AnimatorControllerParameterType type;
        public float floatValue;
        public int intValue;
        public bool boolValue;
    }

    public static bool CanSample(Animator animator)
    {
        return animator != null
            && animator.isActiveAndEnabled
            && animator.runtimeAnimatorController != null
            && animator.isInitialized;
    }

    public static Snapshot Capture(Animator animator)
    {
        if (!CanSample(animator))
            return new Snapshot(Array.Empty<ParameterEntry>());

        AnimatorControllerParameter[] parameters = animator.parameters;
        var entries = new List<ParameterEntry>(parameters.Length);
        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter parameter = parameters[i];
            if (parameter.type == AnimatorControllerParameterType.Trigger)
                continue;

            var entry = new ParameterEntry
            {
                hash = parameter.nameHash,
                type = parameter.type,
            };
            switch (parameter.type)
            {
                case AnimatorControllerParameterType.Float:
                    entry.floatValue = animator.GetFloat(parameter.nameHash);
                    break;
                case AnimatorControllerParameterType.Int:
                    entry.intValue = animator.GetInteger(parameter.nameHash);
                    break;
                case AnimatorControllerParameterType.Bool:
                    entry.boolValue = animator.GetBool(parameter.nameHash);
                    break;
            }

            entries.Add(entry);
        }

        return new Snapshot(entries.ToArray());
    }

    /// <param name="objectIdWhenPositive">
    /// When non-zero, overwrites the restored <see cref="AnimatorUtils.OBJECT_ID"/> int parameter after restore.
    /// </param>
    public static void Restore(Animator animator, Snapshot snapshot, int objectIdWhenPositive = 0)
    {
        if (!CanSample(animator) || snapshot == null)
            return;

        ParameterEntry[] entries = snapshot.Entries;
        int objectIdHash = Animator.StringToHash(AnimatorUtils.OBJECT_ID);
        for (int i = 0; i < entries.Length; i++)
        {
            ParameterEntry entry = entries[i];
            if (objectIdWhenPositive != 0 && entry.type == AnimatorControllerParameterType.Int && entry.hash == objectIdHash)
                continue;

            switch (entry.type)
            {
                case AnimatorControllerParameterType.Float:
                    animator.SetFloat(entry.hash, entry.floatValue);
                    break;
                case AnimatorControllerParameterType.Int:
                    animator.SetInteger(entry.hash, entry.intValue);
                    break;
                case AnimatorControllerParameterType.Bool:
                    animator.SetBool(entry.hash, entry.boolValue);
                    break;
            }
        }

        if (objectIdWhenPositive != 0)
            animator.SetInteger(AnimatorUtils.OBJECT_ID, objectIdWhenPositive);
    }

    public static void RestoreToControllerPlayable(Snapshot snapshot, AnimatorControllerPlayable playable, int objectIdOverride = 0)
    {
        if (snapshot == null || !playable.IsValid())
            return;

        ParameterEntry[] entries = snapshot.Entries;
        int objectIdHash = Animator.StringToHash(AnimatorUtils.OBJECT_ID);
        for (int i = 0; i < entries.Length; i++)
        {
            ParameterEntry entry = entries[i];
            if (objectIdOverride != 0 && entry.type == AnimatorControllerParameterType.Int && entry.hash == objectIdHash)
                continue;

            switch (entry.type)
            {
                case AnimatorControllerParameterType.Float:
                    playable.SetFloat(entry.hash, entry.floatValue);
                    break;
                case AnimatorControllerParameterType.Int:
                    playable.SetInteger(entry.hash, entry.intValue);
                    break;
                case AnimatorControllerParameterType.Bool:
                    playable.SetBool(entry.hash, entry.boolValue);
                    break;
            }
        }

        if (objectIdOverride != 0)
            playable.SetInteger(objectIdHash, objectIdOverride);
    }

    public static void PushToControllerPlayable(Animator animator, AnimatorControllerPlayable playable)
    {
        if (!CanSample(animator) || !playable.IsValid())
            return;

        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter parameter = parameters[i];
            if (parameter.type == AnimatorControllerParameterType.Trigger)
                continue;

            switch (parameter.type)
            {
                case AnimatorControllerParameterType.Float:
                    playable.SetFloat(parameter.nameHash, animator.GetFloat(parameter.nameHash));
                    break;
                case AnimatorControllerParameterType.Int:
                    playable.SetInteger(parameter.nameHash, animator.GetInteger(parameter.nameHash));
                    break;
                case AnimatorControllerParameterType.Bool:
                    playable.SetBool(parameter.nameHash, animator.GetBool(parameter.nameHash));
                    break;
            }
        }
    }
}