using System;
using UnityEngine;

/// <summary>Bridge crest wire bytes / upload BMP → Unity <see cref="Texture2D"/>.</summary>
public static class L2InterludeCrestCodec
{
    public static bool TryCreateTextureFromWireBlob(int kind, ReadOnlySpan<byte> data, out Texture2D texture, out string error)
    {
        texture = null;
        error = null;
        if (data == null || data.Length == 0)
        {
            error = "Crest data is empty.";
            return false;
        }

        byte[] rgba;
        int w;
        int h;
        if (data.Length >= 4 && data[0] == (byte)'D' && data[1] == (byte)'D' && data[2] == (byte)'S')
        {
            if (!L2InterludeCrestDxt1.TryDecodeDdsToRgba32(data, out rgba, out w, out h, out error))
                return false;
        }
        else if (data.Length >= 2 && data[0] == (byte)'B' && data[1] == (byte)'M')
        {
            if (!L2InterludeCrestBmp.TryDecodeToRgba32(data, out rgba, out w, out h, out error))
                return false;
        }
        else
        {
            error = "Crest payload is neither DDS nor BMP.";
            return false;
        }

        if (!L2InterludeCrestKind.TryGetPixelSize(kind, out int expectW, out int expectH))
        {
            error = "Unknown crest kind " + kind + ".";
            return false;
        }

        if (w != expectW || h != expectH)
        {
            error = "Crest kind " + kind + " expects " + expectW + "×" + expectH + " but payload is " + w + "×" + h + ".";
            return false;
        }

        texture = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false, linear: false);
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixelData(rgba, 0);
        texture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        return true;
    }

    public static bool TryEncodeUploadBmpToWireBlob(int kind, ReadOnlySpan<byte> bmp, out byte[] wireBlob, out string error)
    {
        wireBlob = null;
        L2InterludeCrestBmp.ValidationResult v = L2InterludeCrestBmp.ValidateForKind(bmp, kind);
        if (!v.Ok)
        {
            error = v.Error;
            return false;
        }

        if (!L2InterludeCrestBmp.TryDecodeToRgba32(bmp, out byte[] rgba, out int w, out int h, out error))
            return false;

        wireBlob = L2InterludeCrestDxt1.EncodeRgba32ToDxt1Dds(rgba, w, h);
        return true;
    }
}