using System.IO;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEditor;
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

        string assetPath = AssetDatabase.GetAssetPath(pickup);
        Assert.IsFalse(string.IsNullOrEmpty(assetPath), "Pickup.png asset path missing");
        string fingerprint = HashPickupPngFile(assetPath);
        Assert.AreEqual(L2InterludeGameCursorCatalog.PickupRgbaFingerprint, fingerprint,
            "Pickup.png pixels no longer match the extracted Interlude cursor");

        Texture2D runtime = CursorTextureCache.Prepare(pickup);
        Assert.IsNotNull(runtime, "CursorTextureCache.Prepare(Pickup) failed");
        Assert.AreEqual(TextureFormat.RGBA32, runtime.format);
        Assert.IsTrue(runtime.isReadable);
        Assert.AreEqual(32, runtime.width);
        Assert.AreEqual(32, runtime.height);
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

    /// <summary>
    /// MD5 of decoded <c>Pickup.png</c> RGBA rows in top-to-bottom order (matches PIL / nwindow extract).
    /// Does not use the imported sprite GPU pixels (BC7 + Blit differ per platform).
    /// </summary>
    static string HashPickupPngFile(string assetPath)
    {
        byte[] pngBytes = File.ReadAllBytes(assetPath);
        var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false, linear: false);
        try
        {
            Assert.IsTrue(decoded.LoadImage(pngBytes), "Pickup.png is not a valid PNG");
            Assert.AreEqual(32, decoded.width);
            Assert.AreEqual(32, decoded.height);
            return HashRgbaTopToBottom(decoded);
        }
        finally
        {
            Object.DestroyImmediate(decoded);
        }
    }

    /// <summary>Unity <see cref="Texture2D.GetPixels32"/> is bottom-to-top; PNG catalog order is top-to-bottom.</summary>
    static string HashRgbaTopToBottom(Texture2D tex)
    {
        int w = tex.width;
        int h = tex.height;
        var bytes = new byte[w * h * 4];
        int o = 0;
        for (int topY = 0; topY < h; topY++)
        {
            int unityY = h - 1 - topY;
            for (int x = 0; x < w; x++)
            {
                Color32 c = tex.GetPixel(x, unityY);
                bytes[o++] = c.r;
                bytes[o++] = c.g;
                bytes[o++] = c.b;
                bytes[o++] = c.a;
            }
        }

        return Md5Hex(bytes);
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

        return Md5Hex(bytes);
    }

    static string Md5Hex(byte[] bytes)
    {
        byte[] hash;
        using (var md5 = MD5.Create())
            hash = md5.ComputeHash(bytes);
        var sb = new StringBuilder(32);
        for (int i = 0; i < hash.Length; i++)
            sb.Append(hash[i].ToString("x2"));
        return sb.ToString();
    }
}