using UnityEngine;

/// <summary>
/// Plays the zone <c>PlaySound</c> packet (quest lifecycle sounds and tutorial voice).
/// Path resolution lives in <see cref="QuestSoundPath"/>, which goes through the shared <see cref="InterludeSoundTokenPath"/>.
/// </summary>
public static class QuestInterludeSound
{
    public static void Play(string file, int type)
    {
        if (!QuestSoundPath.TryResolve(file, type, out string path, out bool isVoice, out string error))
        {
            Debug.LogError($"[PlaySound] {error}");
            return;
        }

        AudioClip clip = InterludeSfx.Load(path);
        if (clip == null)
        {
            Debug.LogError($"[PlaySound] missing sound asset path={path} wire={file}.");
            return;
        }

        if (isVoice)
            InterludeSfx.PlayVoice2D(clip, 1f);
        else
            InterludeSfx.Play(clip, 0.85f);
    }
}
