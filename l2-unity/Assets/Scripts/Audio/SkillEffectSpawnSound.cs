using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays LineageEffect SpawnSound when a generated effect prefab is instantiated.
/// Lookup is by effect class from the lossless dump; a missing table or a cue whose clip is missing throws with package+name.
/// </summary>
public static class SkillEffectSpawnSound
{
    const string ResourcePath = "Data/SkillEffectSpawnSounds";
    const string SfxRoot = "Data/Sounds/SkillSound/";
    const string ItemRoot = "Data/Sounds/ItemSound/";
    const float InterludeVolumeMax = 255f;

    static bool _tried;
    static Dictionary<string, SpawnCue> _byClass;

    struct SpawnCue
    {
        public string EffectClass;
        public string Token;
        public string Package;
        public string Name;
        public string Clip;
        public float Vol;
        public float Rad;
        public bool Looping;
    }

    [Serializable]
    class RootDto
    {
        public EntryDto[] entries;
    }

    [Serializable]
    class EntryDto
    {
        public string effectClass;
        public string token;
        public string package;
        public string name;
        public string clip;
        public float vol;
        public float rad;
        public bool looping;
    }

    public static void TryPlay(string effectClass, Vector3 worldPosition)
    {
        EnsureLoaded();
        string key = Normalize(effectClass);
        if (string.IsNullOrEmpty(key) || _byClass == null)
            return;
        SpawnCue cue;
        if (!_byClass.TryGetValue(key, out cue))
            return;

        AudioClip clip = null;
        OfficialWaveTable.Entry entry;
        string resolveError;
        string waveName = !string.IsNullOrEmpty(cue.Name) ? cue.Name : cue.Clip;
        if (!string.IsNullOrEmpty(waveName) &&
            OfficialWaveTable.TryResolve(waveName, out entry, out resolveError, cue.Package))
        {
            clip = InterludeSfx.Load(entry.ResourcesPath);
        }

        if (clip == null)
            clip = InterludeSfx.Load(SfxRoot + cue.Clip);
        if (clip == null)
            clip = InterludeSfx.Load(SfxRoot + cue.Clip.ToLowerInvariant());
        if (clip == null && !string.IsNullOrEmpty(cue.Clip))
            clip = InterludeSfx.Load(ItemRoot + cue.Clip);

        if (clip == null)
        {
            throw new InvalidOperationException(
                "[SkillEffectSpawnSound] missing clip package=" +
                (string.IsNullOrEmpty(cue.Package) ? "?" : cue.Package) +
                " name=" + (string.IsNullOrEmpty(cue.Name) ? cue.Clip : cue.Name) +
                " token=" + cue.Token +
                " effectClass=" + cue.EffectClass +
                " (Resources/" + SfxRoot + ", Resources/" + ItemRoot + ")");
        }

        float volume = cue.Vol <= 0f ? 0f : Mathf.Clamp01(cue.Vol / InterludeVolumeMax);
        InterludeSfx.PlayAt(clip, worldPosition, volume, false, cue.Rad);
    }

    static void EnsureLoaded()
    {
        if (_tried)
            return;

        TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
        if (asset == null || string.IsNullOrEmpty(asset.text))
            throw new InvalidOperationException("[SkillEffectSpawnSound] missing Resources/" + ResourcePath + ".json");

        RootDto root = JsonUtility.FromJson<RootDto>(asset.text);
        if (root == null || root.entries == null)
            throw new InvalidOperationException("[SkillEffectSpawnSound] Resources/" + ResourcePath + ".json has no entries");

        // Marked loaded only after the whole table is read: a throw above repeats on the next effect, never a silent empty table.
        var byClass = new Dictionary<string, SpawnCue>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < root.entries.Length; i++)
        {
            EntryDto e = root.entries[i];
            if (e == null || string.IsNullOrEmpty(e.effectClass) || string.IsNullOrEmpty(e.clip))
                throw new InvalidOperationException(
                    "[SkillEffectSpawnSound] Resources/" + ResourcePath + ".json entry " + i +
                    " is malformed (effectClass and clip are required): effectClass=[" + (e != null ? e.effectClass : "<null entry>") +
                    "] clip=[" + (e != null ? e.clip : "") + "]");
            string key = Normalize(e.effectClass);
            byClass[key] = new SpawnCue
            {
                EffectClass = e.effectClass,
                Token = e.token ?? "",
                Package = e.package ?? "",
                Name = e.name ?? "",
                Clip = e.clip,
                Vol = e.vol,
                Rad = e.rad,
                Looping = e.looping
            };
        }

        _byClass = byClass;
        _tried = true;
    }

    static string Normalize(string effectClass)
    {
        if (string.IsNullOrEmpty(effectClass))
            return "";
        int slash = effectClass.LastIndexOf('/');
        if (slash >= 0 && slash < effectClass.Length - 1)
            effectClass = effectClass.Substring(slash + 1);
        if (effectClass.EndsWith("(Clone)", StringComparison.Ordinal))
            effectClass = effectClass.Substring(0, effectClass.Length - 7).Trim();
        return effectClass.Trim();
    }
}
