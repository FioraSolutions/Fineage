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

        if (!L2InterludeCrestKind.TryGetVisiblePixelSize(kind, out int visW, out int visH))
        {
            error = "Unknown crest kind " + kind + ".";
            return false;
        }

        byte[] rgba;
        if (data.Length >= 4 && data[0] == (byte)'D' && data[1] == (byte)'D' && data[2] == (byte)'S')
        {
            if (!L2InterludeCrestDxt1.ValidateWireBlobForKind(kind, data, out error))
                return false;

            if (!L2InterludeCrestDxt1.TryDecodeDdsToRgba32(data, out byte[] padded, out int padW, out int padH, out error))
                return false;

            rgba = new byte[visW * visH * 4];
            L2InterludeCrestDxt1.CropToVisibleTopRows(padded, padW, padH, visW, visH, rgba);
        }
        else if (data.Length >= 2 && data[0] == (byte)'B' && data[1] == (byte)'M')
        {
            if (!L2InterludeCrestBmp.TryDecodeToRgba32(data, out rgba, out int w, out int h, out error))
                return false;

            if (w != visW || h != visH)
            {
                error = "Crest kind " + kind + " expects visible " + visW + "×" + visH + " but BMP is " + w + "×" + h + ".";
                return false;
            }
        }
        else
        {
            error = "Crest payload is neither DDS nor BMP.";
            return false;
        }

        texture = new Texture2D(visW, visH, TextureFormat.RGBA32, mipChain: false, linear: false);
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

        if (!L2InterludeCrestBmp.TryDecodeToRgba32(bmp, out byte[] rgba, out int visW, out int visH, out error))
            return false;

        if (!L2InterludeCrestKind.TryGetWireDdsSize(kind, out int wireW, out int wireH))
        {
            error = "Unknown crest kind " + kind + ".";
            return false;
        }

        wireBlob = L2InterludeCrestDxt1.EncodeVisibleRgbaToWireDds(rgba, visW, visH, wireW, wireH);
        if (!L2InterludeCrestKind.TryGetExpectedWireDdsByteLength(kind, out int expectLen) || wireBlob.Length != expectLen)
        {
            error = "Crest encode produced " + wireBlob.Length + " bytes; expected " + expectLen + ".";
            return false;
        }

        return true;
    }
}