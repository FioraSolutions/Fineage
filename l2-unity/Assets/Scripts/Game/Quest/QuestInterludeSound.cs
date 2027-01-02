using Fineage.Net.Contract;
using UnityEngine;

/// <summary>
/// Plays the zone <c>PlaySound</c> packet (quest lifecycle sounds and tutorial voice).
/// Path resolution lives in <see cref="QuestSoundPath"/>, which goes through the shared <see cref="InterludeSoundTokenPath"/>.
/// </summary>
public static class QuestInterludeSound
{
    const float SfxVolume = 0.85f;

    public static void Play(PlaySoundNetMsg msg)
    {
        if (msg == null)
        {
            Debug.LogError("[PlaySound] null PlaySound packet.");
            return;
        }

        if (string.IsNullOrWhiteSpace(msg.File))
        {
            Debug.LogError("[PlaySound] missing File on quest/tutorial sound packet.");
            return;
        }

        if (msg.DelayMs > 0)
        {
            int delayMs = msg.DelayMs;
            string file = msg.File;
            int type = msg.Type;
            int objectId = msg.ObjectId;
            int x = msg.X;
            int y = msg.Y;
            int z = msg.Z;
            InterludeSfx.PlayAfter(delayMs / 1000f, () => PlayImmediate(file, type, objectId, x, y, z));
            return;
        }

        PlayImmediate(msg.File, msg.Type, msg.ObjectId, msg.X, msg.Y, msg.Z);
    }

    public static void Play(string file, int type) => PlayImmediate(file, type, 0, 0, 0, 0);

    static void PlayImmediate(string file, int type, int objectId, int x, int y, int z)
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
        {
            InterludeSfx.PlayVoice2D(clip, 1f);
            return;
        }

        if (TryWorldPosition(objectId, x, y, z, out Vector3 world))
            InterludeSfx.PlayAt(clip, world, SfxVolume, listener: true);
        else
            InterludeSfx.Play(clip, SfxVolume);
    }

    /// <summary>Interlude PlaySound: ObjectId 0 with zero coords plays at the listener; non-zero coords are L2 world UU.</summary>
    static bool TryWorldPosition(int objectId, int x, int y, int z, out Vector3 world)
    {
        world = default;
        if (x != 0 || y != 0 || z != 0)
        {
            world = VectorUtils.ConvertPosToUnity(new Vector3(x, y, z));
            return true;
        }

        if (objectId <= 0)
            return false;

        PlayerEntity local = DomainPacketServices.LocalPlayer;
        if (local != null && local.Identity != null && local.Identity.Id == objectId)
        {
            world = local.transform.position;
            return true;
        }

        return false;
    }
}