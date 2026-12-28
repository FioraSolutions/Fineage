using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Per-caster 3D cast SFX and hero-voice channels (simultaneous casts across nearby players).
/// </summary>
public sealed class CasterAudioChannels
{
    public const int MaxActiveCasters = 32;

    sealed class Slot
    {
        public int CasterId;
        public bool IsHero;
        public float LastDistance;
        public AudioSource Cast;
        public AudioSource Voice;
    }

    readonly Transform _root;
    readonly List<Slot> _slots = new List<Slot>(MaxActiveCasters);
    readonly Dictionary<int, Slot> _byCaster = new Dictionary<int, Slot>();

    public CasterAudioChannels(Transform clipRoot)
    {
        _root = clipRoot != null ? clipRoot : throw new System.ArgumentNullException(nameof(clipRoot));
    }

    public void StopAll()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            DestroySlotSources(_slots[i]);
        }

        _slots.Clear();
        _byCaster.Clear();
    }

    public bool IsCastPlaying(int casterId)
    {
        if (casterId <= 0 || !_byCaster.TryGetValue(casterId, out Slot slot))
            return false;
        return slot.Cast != null && slot.Cast.isPlaying;
    }

    public float CastRemainingSec(int casterId)
    {
        if (casterId <= 0 || !_byCaster.TryGetValue(casterId, out Slot slot))
            return 0f;
        if (slot.Cast == null || !slot.Cast.isPlaying || slot.Cast.clip == null)
            return 0f;
        return Mathf.Max(0f, slot.Cast.clip.length - slot.Cast.time);
    }

    public void StopCast(int casterId)
    {
        if (casterId <= 0 || !_byCaster.TryGetValue(casterId, out Slot slot))
            return;
        if (slot.Cast != null && slot.Cast.isPlaying)
            slot.Cast.Stop();
    }

    public void StopVoice(int casterId)
    {
        if (casterId <= 0 || !_byCaster.TryGetValue(casterId, out Slot slot))
            return;
        if (slot.Voice != null && slot.Voice.isPlaying)
            slot.Voice.Stop();
    }

    public void PlayCast(
        int casterId,
        Vector3 worldPos,
        bool isHero,
        AudioClip clip,
        float volumeScale,
        float categoryVolume)
    {
        if (casterId <= 0 || clip == null)
            return;
        if (!IsWithinAudibleRange(worldPos, isHero))
            return;

        Slot slot = Acquire(casterId, worldPos, isHero);
        PlaceSource(slot.Cast, worldPos, isHero);
        slot.Cast.Stop();
        slot.Cast.clip = clip;
        slot.Cast.volume = categoryVolume * volumeScale;
        slot.Cast.loop = false;
        slot.Cast.Play();
    }

    public void PlayVoice(
        int casterId,
        Vector3 worldPos,
        bool isHero,
        AudioClip clip,
        float volumeScale,
        float categoryVolume)
    {
        if (casterId <= 0 || clip == null)
            return;
        if (!IsWithinAudibleRange(worldPos, isHero))
            return;

        Slot slot = Acquire(casterId, worldPos, isHero);
        PlaceSource(slot.Voice, worldPos, isHero);
        slot.Voice.Stop();
        slot.Voice.clip = clip;
        slot.Voice.volume = categoryVolume * volumeScale;
        slot.Voice.loop = false;
        slot.Voice.Play();
    }

    static bool IsWithinAudibleRange(Vector3 worldPos, bool isHero)
    {
        if (isHero)
            return true;
        return AudioWorldGate.IsWithinHearRange(worldPos);
    }

    Slot Acquire(int casterId, Vector3 worldPos, bool isHero)
    {
        if (_byCaster.TryGetValue(casterId, out Slot existing))
        {
            existing.IsHero = isHero;
            existing.LastDistance = DistanceToListener(worldPos);
            return existing;
        }

        while (_slots.Count >= MaxActiveCasters)
            EvictFarthestNonHero();

        var slot = new Slot
        {
            CasterId = casterId,
            IsHero = isHero,
            LastDistance = DistanceToListener(worldPos),
            Cast = CreateChildSource("Cast_" + casterId),
            Voice = CreateChildSource("Voice_" + casterId),
        };
        _slots.Add(slot);
        _byCaster[casterId] = slot;
        return slot;
    }

    void EvictFarthestNonHero()
    {
        int victim = -1;
        float bestDist = -1f;
        for (int i = 0; i < _slots.Count; i++)
        {
            Slot slot = _slots[i];
            if (slot.IsHero)
                continue;
            if (slot.LastDistance > bestDist)
            {
                bestDist = slot.LastDistance;
                victim = i;
            }
        }

        if (victim < 0)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].IsHero)
                    continue;
                victim = i;
                break;
            }
        }

        if (victim < 0)
            return;

        Slot removed = _slots[victim];
        DestroySlotSources(removed);
        _byCaster.Remove(removed.CasterId);
        _slots.RemoveAt(victim);
    }

    AudioSource CreateChildSource(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_root, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 1f;
        src.loop = false;
        return src;
    }

    static void PlaceSource(AudioSource src, Vector3 worldPos, bool isHero)
    {
        if (src == null)
            return;
        if (isHero)
        {
            src.spatialBlend = 0f;
            src.transform.localPosition = Vector3.zero;
            return;
        }

        AudioService.ApplyWorldFalloff(src);
        src.transform.position = worldPos;
    }

    static void StopSources(Slot slot)
    {
        if (slot.Cast != null && slot.Cast.isPlaying)
            slot.Cast.Stop();
        if (slot.Voice != null && slot.Voice.isPlaying)
            slot.Voice.Stop();
    }

    static void DestroySlotSources(Slot slot)
    {
        StopSources(slot);
        if (slot.Cast != null)
            AnimatorOverrideControllerRuntime.DestroyRuntimeObject(slot.Cast.gameObject);
        if (slot.Voice != null)
            AnimatorOverrideControllerRuntime.DestroyRuntimeObject(slot.Voice.gameObject);
    }

    static float DistanceToListener(Vector3 worldPos) =>
        AudioWorldGate.DistanceToListener(worldPos);
}