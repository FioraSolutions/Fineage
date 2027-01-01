/// <summary>
/// Bounded 3D one-shot voices. A free slot is taken first. The same actor and UE2 sound slot
/// replaces its current voice. When every slot is busy, a strictly higher importance steals the
/// weakest slot: <see cref="WorldClipMixTier"/> first, then priority within the same tier.
/// Cap-exempt tiers (<see cref="WorldClipMixPolicy.IsCapExemptTier"/>) are never stolen from.
/// A lower importance is rejected. Rejection is not a pool error.
/// </summary>
public sealed class AudioEmitterPool
{
    public const int DefaultMaxWorldOneShots = 24;
    public const int DefaultMaxVoiceOneShots = 3;

    struct Voice
    {
        public bool Active;
        public float Priority;
        public WorldClipMixTier MixTier;
        public int OwnerId;
        public int SoundSlot;
    }

    readonly Voice[] _world;
    readonly Voice[] _voice;
    int _activeWorld;
    int _activeVoice;

    public AudioEmitterPool(int maxWorld = DefaultMaxWorldOneShots, int maxVoice = DefaultMaxVoiceOneShots)
    {
        _world = new Voice[maxWorld > 0 ? maxWorld : 1];
        _voice = new Voice[maxVoice > 0 ? maxVoice : 1];
    }

    public int ActiveWorld => _activeWorld;
    public int ActiveVoice => _activeVoice;

    public bool TryAcquire(AudioCategory category, out int slot) =>
        TryClaim(category, 0f, 0, 0, WorldClipMixTier.DistantCrowd, out slot, out _, out _);

    public bool TryClaim(
        AudioCategory category,
        float priority,
        int ownerId,
        int soundSlot,
        out int slot,
        out bool replaced,
        out bool rejectedLowerPriority) =>
        TryClaim(category, priority, ownerId, soundSlot, WorldClipMixTier.DistantCrowd, out slot, out replaced, out rejectedLowerPriority);

    public bool TryClaim(
        AudioCategory category,
        float priority,
        int ownerId,
        int soundSlot,
        WorldClipMixTier mixTier,
        out int slot,
        out bool replaced,
        out bool rejectedLowerPriority)
    {
        replaced = false;
        rejectedLowerPriority = false;
        slot = -1;
        bool voiceCategory = category == AudioCategory.Voice;
        Voice[] voices = voiceCategory ? _voice : _world;

        if (ownerId != 0 && soundSlot != Ue2SoundAudibility.SlotNone)
        {
            for (int i = 0; i < voices.Length; i++)
            {
                if (!voices[i].Active || voices[i].OwnerId != ownerId || voices[i].SoundSlot != soundSlot)
                    continue;
                Voice replacedVoice = voices[i];
                replacedVoice.Priority = priority;
                replacedVoice.MixTier = mixTier;
                voices[i] = replacedVoice;
                slot = i;
                replaced = true;
                return true;
            }
        }

        for (int i = 0; i < voices.Length; i++)
        {
            if (voices[i].Active)
                continue;
            Activate(voices, i, priority, mixTier, ownerId, soundSlot, voiceCategory);
            slot = i;
            return true;
        }

        if (!TryFindStealVictim(voices, mixTier, priority, out int victim))
        {
            rejectedLowerPriority = true;
            return false;
        }

        Voice stolen = voices[victim];
        stolen.Active = true;
        stolen.Priority = priority;
        stolen.MixTier = mixTier;
        stolen.OwnerId = ownerId;
        stolen.SoundSlot = soundSlot;
        voices[victim] = stolen;
        slot = victim;
        replaced = true;
        return true;
    }

    static bool TryFindStealVictim(
        Voice[] voices,
        WorldClipMixTier incomingTier,
        float incomingPriority,
        out int victimIndex)
    {
        victimIndex = -1;
        WorldClipMixTier victimTier = WorldClipMixTier.LocalHero;
        float victimPriority = 0f;

        for (int i = 0; i < voices.Length; i++)
        {
            if (!voices[i].Active)
                continue;
            if (WorldClipMixPolicy.IsCapExemptTier(voices[i].MixTier))
                continue;

            if (victimIndex < 0 || IsLessImportantThan(voices[i], victimTier, victimPriority))
            {
                victimIndex = i;
                victimTier = voices[i].MixTier;
                victimPriority = voices[i].Priority;
            }
        }

        if (victimIndex < 0)
            return false;

        return WorldClipMixPolicy.IncomingBeatsExisting(
            incomingTier, 0f, incomingPriority,
            victimTier, 0f, victimPriority);
    }

    static bool IsLessImportantThan(in Voice voice, WorldClipMixTier referenceTier, float referencePriority)
    {
        if (voice.MixTier > referenceTier)
            return true;
        if (voice.MixTier < referenceTier)
            return false;
        return voice.Priority < referencePriority;
    }

    public float PriorityOf(AudioCategory category, int slot)
    {
        Voice[] voices = category == AudioCategory.Voice ? _voice : _world;
        if (slot < 0 || slot >= voices.Length || !voices[slot].Active)
            return 0f;
        return voices[slot].Priority;
    }

    public WorldClipMixTier MixTierOf(AudioCategory category, int slot)
    {
        Voice[] voices = category == AudioCategory.Voice ? _voice : _world;
        if (slot < 0 || slot >= voices.Length || !voices[slot].Active)
            return WorldClipMixTier.DistantCrowd;
        return voices[slot].MixTier;
    }

    public int OwnerIdOf(AudioCategory category, int slot)
    {
        Voice[] voices = category == AudioCategory.Voice ? _voice : _world;
        if (slot < 0 || slot >= voices.Length || !voices[slot].Active)
            return 0;
        return voices[slot].OwnerId;
    }

    public void ReleaseIndex(AudioCategory category, int slot)
    {
        bool voiceCategory = category == AudioCategory.Voice;
        Voice[] voices = voiceCategory ? _voice : _world;
        if (slot < 0 || slot >= voices.Length || !voices[slot].Active)
            return;
        voices[slot] = default(Voice);
        if (voiceCategory)
        {
            if (_activeVoice > 0)
                _activeVoice--;
            return;
        }

        if (_activeWorld > 0)
            _activeWorld--;
    }

    public void Release(AudioCategory category)
    {
        bool voiceCategory = category == AudioCategory.Voice;
        Voice[] voices = voiceCategory ? _voice : _world;
        for (int i = voices.Length - 1; i >= 0; i--)
        {
            if (!voices[i].Active)
                continue;
            ReleaseIndex(category, i);
            return;
        }
    }

    public string FormatPoolExhaustedError(AudioCategory category) =>
        "AudioService: " + category + " emitter pool exhausted (max="
        + (category == AudioCategory.Voice ? _voice.Length : _world.Length) + ")";

    void Activate(
        Voice[] voices,
        int index,
        float priority,
        WorldClipMixTier mixTier,
        int ownerId,
        int soundSlot,
        bool voiceCategory)
    {
        Voice voice = voices[index];
        voice.Active = true;
        voice.Priority = priority;
        voice.MixTier = mixTier;
        voice.OwnerId = ownerId;
        voice.SoundSlot = soundSlot;
        voices[index] = voice;
        if (voiceCategory)
            _activeVoice++;
        else
            _activeWorld++;
    }
}