using System;
using System.Collections.Generic;

public sealed partial class AnimTweenTable
{
    readonly Dictionary<string, List<string>> _sequencesByMesh =
        new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

    static string NormalizeKey(string value)
    {
        return string.IsNullOrEmpty(value) ? string.Empty : value.Trim().ToLowerInvariant();
    }

    void IndexSequenceRow(string mesh, string sequence)
    {
        if (string.IsNullOrEmpty(mesh) || string.IsNullOrEmpty(sequence))
            return;
        if (!_sequencesByMesh.TryGetValue(mesh, out List<string> list))
        {
            list = new List<string>();
            _sequencesByMesh[mesh] = list;
        }

        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], sequence, StringComparison.Ordinal))
                return;
        }

        list.Add(sequence);
    }

    /// <summary>True when AnimTween has at least one sequence for this MeshAnimation name.</summary>
    public bool HasMeshAnimation(string meshAnim)
    {
        return !string.IsNullOrEmpty(meshAnim) && _sequencesByMesh.ContainsKey(meshAnim);
    }

    /// <summary>Official AnimTween MeshAnimation key (casing as in AnimTween.txt).</summary>
    public bool TryCanonicalMeshAnimation(string meshAnim, out string canonical)
    {
        canonical = null;
        if (string.IsNullOrEmpty(meshAnim) || !_sequencesByMesh.ContainsKey(meshAnim))
            return false;
        foreach (KeyValuePair<string, List<string>> pair in _sequencesByMesh)
        {
            if (pair.Key.Equals(meshAnim, StringComparison.OrdinalIgnoreCase))
            {
                canonical = pair.Key;
                return true;
            }
        }

        return false;
    }

    /// <summary>Exact Interlude AnimTween sequence name (case preserved) for mesh + normalized query.</summary>
    public bool TryResolveExactSequence(string meshAnim, string normalizedQuery, out string exactSequence)
    {
        exactSequence = null;
        if (string.IsNullOrEmpty(meshAnim) || string.IsNullOrEmpty(normalizedQuery))
            return false;

        string want = NormalizeKey(normalizedQuery);
        if (!_sequencesByMesh.TryGetValue(meshAnim, out List<string> list))
            return false;

        for (int i = 0; i < list.Count; i++)
        {
            string seq = list[i];
            if (NormalizeKey(seq) == want)
            {
                exactSequence = seq;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Locomotion/attack slot of an AnimTween sequence: wait, walk, run, atkwait, atk01. One definition
    /// for every slot lookup; <see cref="FamilyOf"/> stays the tween-fallback family and does not know atk01.
    /// </summary>
    public static string SlotOf(string sequence)
    {
        if (!string.IsNullOrEmpty(sequence) && sequence.StartsWith("atk01", StringComparison.OrdinalIgnoreCase))
            return "atk01";
        return FamilyOf(sequence);
    }

    static bool IsPlainSlot(string slot) =>
        slot == "wait" || slot == "walk" || slot == "run" || slot == "atkwait" || slot == "atk01";

    static bool WeaponMatches(string seq, string weapon)
    {
        if (weapon == null)
            return seq.IndexOf('_', StringComparison.Ordinal) < 0;
        string lower = NormalizeKey(seq);
        return lower.Contains("_" + weapon) || lower.EndsWith(weapon, StringComparison.Ordinal);
    }

    /// <summary>First locomotion row for mesh whose slot (<see cref="SlotOf"/>) and weapon match.</summary>
    public bool TryResolveLocomotionSequence(
        string meshAnim,
        string slotFamily,
        string weaponSuffix,
        out string exactSequence)
    {
        exactSequence = null;
        if (string.IsNullOrEmpty(meshAnim) || string.IsNullOrEmpty(slotFamily))
            return false;
        if (!_sequencesByMesh.TryGetValue(meshAnim, out List<string> list))
            return false;

        string slot = NormalizeKey(slotFamily);
        string weapon = string.IsNullOrEmpty(weaponSuffix) ? null : NormalizeKey(weaponSuffix);

        for (int i = 0; i < list.Count; i++)
        {
            string seq = list[i];
            string family = SlotOf(seq);
            if (family == null || NormalizeKey(family) != slot)
                continue;
            // Unarmed means the plain row (Wait, atk01); a weapon-suffixed row (wait_1HS) is another stance.
            if (weapon == null && IsPlainSlot(slot) && !WeaponMatches(seq, null))
                continue;
            if (weapon != null && !WeaponMatches(seq, weapon))
                continue;
            exactSequence = seq;
            return true;
        }

        // #2451 / #2497: unarmed NPCs whose original table only has the *_Hand stance (e_trader_MOrc, e_teleporter_FOrc,
        // e_common_people_MOrc, e_guard_MOrc: *_Hand and nothing plain) use that Hand row when the plain row is absent.
        // Weapon stances (1HS/bow/Pole) are still never picked for unarmed.
        if (weapon == null && IsPlainSlot(slot))
        {
            for (int i = 0; i < list.Count; i++)
            {
                string seq = list[i];
                string family = SlotOf(seq);
                if (family == null || NormalizeKey(family) != slot)
                    continue;
                if (!WeaponMatches(seq, "hand"))
                    continue;
                exactSequence = seq;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True when the mesh has at least one locomotion/attack row for this weapon (null = unarmed) in any
    /// slot. False means the original table has no such stance for the mesh at all, as opposed to one
    /// missing slot.
    /// </summary>
    public bool HasLocomotionForWeapon(string meshAnim, string weaponSuffix)
    {
        if (string.IsNullOrEmpty(meshAnim) || !_sequencesByMesh.TryGetValue(meshAnim, out List<string> list))
            return false;
        string weapon = string.IsNullOrEmpty(weaponSuffix) ? null : NormalizeKey(weaponSuffix);
        for (int i = 0; i < list.Count; i++)
        {
            string slot = SlotOf(list[i]);
            if (slot == null || !IsPlainSlot(NormalizeKey(slot)))
                continue;
            if (WeaponMatches(list[i], weapon))
                return true;
            // Unarmed NPCs whose original AnimTween stance is *_Hand (e.g. e_trader_MOrc wait_Hand).
            if (weapon == null && WeaponMatches(list[i], "hand"))
                return true;
        }

        return false;
    }

    /// <summary>
    /// True when the mesh has wait / walk / run / atkwait rows for this weapon stance (excludes atk01).
    /// </summary>
    public bool HasIdleLocomotionForWeapon(string meshAnim, string weaponSuffix)
    {
        if (string.IsNullOrEmpty(meshAnim) || !_sequencesByMesh.TryGetValue(meshAnim, out List<string> list))
            return false;
        string weapon = string.IsNullOrEmpty(weaponSuffix) ? null : NormalizeKey(weaponSuffix);
        for (int i = 0; i < list.Count; i++)
        {
            string slot = SlotOf(list[i]);
            if (slot == null)
                continue;
            string slotKey = NormalizeKey(slot);
            if (slotKey != "wait" && slotKey != "walk" && slotKey != "run" && slotKey != "atkwait")
                continue;
            if (WeaponMatches(list[i], weapon))
                return true;
            if (weapon == null && WeaponMatches(list[i], "hand"))
                return true;
        }

        return false;
    }

    /// <summary>Weapon suffixes (lowercase, sorted) the mesh has locomotion rows for, e.g. 1hs, bow, pole.</summary>
    public string[] LocomotionWeaponSuffixes(string meshAnim)
    {
        var found = new SortedSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(meshAnim) && _sequencesByMesh.TryGetValue(meshAnim, out List<string> list))
        {
            for (int i = 0; i < list.Count; i++)
            {
                string slot = SlotOf(list[i]);
                int us = list[i].IndexOf('_');
                if (slot != null && IsPlainSlot(NormalizeKey(slot)) && us >= 0)
                    found.Add(NormalizeKey(list[i].Substring(us + 1)));
            }
        }

        var result = new string[found.Count];
        found.CopyTo(result);
        return result;
    }
}
