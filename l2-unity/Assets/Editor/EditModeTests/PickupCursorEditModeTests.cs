using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Interlude ground-loot cursor (#2571). Hovering a drop must show nwindow.dll GROUP_CURSOR 107
/// (Pickup.png), not the UI hand from UWindow.
/// </summary>
public sealed class PickupCursorEditModeTests
{
    [Test]
    public void Pickup_art_loads_and_matches_original_nwindow_group_107()
    {
        Assert.AreEqual(107, L2InterludeGameCursorCatalog.PickupGroupCursorId);

        Texture2D pickup = Resources.Load<Texture2D>("Data/UI/Assets/Cursor/Pickup");
        Assert.IsNotNull(pickup, "Pickup.png (nwindow GROUP_CURSOR 107) missing");
        Assert.AreEqual(32, pickup.width);
        Assert.AreEqual(32, pickup.height);

        Texture2D runtime = CursorTextureCache.Prepare(pickup);
        Assert.IsNotNull(runtime, "CursorTextureCache.Prepare(Pickup) failed");
        Assert.AreEqual(TextureFormat.RGBA32, runtime.format);
        Assert.IsTrue(runtime.isReadable);

        string fingerprint = HashRgba(runtime);
        Assert.AreEqual(L2InterludeGameCursorCatalog.PickupRgbaFingerprint, fingerprint,
            "Pickup.png pixels no longer match the extracted Interlude cursor");
    }

    [Test]
    public void Pickup_is_not_the_ui_hand_cursor()
    {
        Texture2D pickup = Resources.Load<Texture2D>("Data/UI/Assets/Cursor/Pickup");
        Texture2D hand = Resources.Load<Texture2D>("Data/UI/Assets/Cursor/Hand");
        Assert.IsNotNull(pickup);
        Assert.IsNotNull(hand);
        Assert.AreNotEqual(HashRgba(CursorTextureCache.Prepare(pickup)), HashRgba(CursorTextureCache.Prepare(hand)));

        Assert.AreNotEqual(GameCursor.PickupId, GameCursor.HandId);
    }

    [Test]
    public void Pickup_uses_the_arrow_hotspot_like_other_32x32_world_cursors()
    {
        // 32×32 nwindow arrows / pickup / talk / attack share GROUP_CURSOR hotspot (1,8).
        Assert.AreEqual(GameCursor.ArrowHotspot, new Vector2(1f, 8f));
    }

    static string HashRgba(Texture2D tex)
    {
        Color32[] px = tex.GetPixels32();
        var bytes = new byte[px.Length * 4];
        for (int i = 0; i < px.Length; i++)
        {
            int o = i * 4;
            bytes[o] = px[i].r;
            bytes[o + 1] = px[i].g;
            bytes[o + 2] = px[i].b;
            bytes[o + 3] = px[i].a;
        }

        byte[] hash;
        using (var md5 = MD5.Create())
            hash = md5.ComputeHash(bytes);
        var sb = new StringBuilder(32);
        for (int i = 0; i < hash.Length; i++)
            sb.Append(hash[i].ToString("x2"));
        return sb.ToString();
    }
}