package io.github.l2terrain.utils;

import net.shrimpworks.unreal.packages.entities.objects.Texture;
import net.shrimpworks.unreal.packages.entities.objects.TextureBase;
import net.shrimpworks.unreal.packages.entities.properties.ByteProperty;
import net.shrimpworks.unreal.packages.entities.properties.IntegerProperty;
import net.shrimpworks.unreal.packages.entities.properties.Property;

import java.awt.image.BufferedImage;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.util.Arrays;

/**
 * The one way the extractors turn a UE2 {@code Texture} export into an image.
 *
 * <p>Mip 0 is located by {@link TextureUtils#findMip}, which validates the whole
 * mip array (halved dims, own UBits/VBits, the format's size law, the end of the
 * export). There is no second lookup that guesses a size match. A texture whose
 * properties are incomplete, whose format is not decodable here, or whose mip
 * array does not validate throws an exception naming the package and the texture;
 * nothing returns null and nothing is skipped quietly.</p>
 */
public final class TextureDecoder {

    private TextureDecoder() {
    }

    /** Decode mip 0 of {@code tex}. {@code exportBytes} is {@code UnrealPackageUtils.readExportData(tex, obj)}. */
    public static BufferedImage decode(String packageName, String textureName, Texture tex, byte[] exportBytes) {
        String id = "texture " + textureName + " in package " + packageName;
        int width = intProp(tex, "USize", id);
        int height = intProp(tex, "VSize", id);
        int uBits = byteProp(tex, "UBits", id);
        int vBits = byteProp(tex, "VBits", id);
        TextureBase.Format format = tex.format();
        int formatByte = format.ordinal();

        StringBuilder diag = new StringBuilder();
        TextureUtils.TextureMip mip = TextureUtils.findMip(exportBytes, width, height, formatByte, uBits, vBits, diag);
        if (mip == null) {
            throw new IllegalStateException(id + ": mip array not recognized (USize=" + width + " VSize=" + height
                + " Format=" + format + " UBits=" + uBits + " VBits=" + vBits + " export bytes=" + exportBytes.length
                + "). " + diag.toString().trim());
        }
        byte[] pixels = Arrays.copyOfRange(exportBytes, mip.dataOffset, mip.dataOffset + mip.size);
        return switch (format) {
            case DXT1 -> TextureUtils.decompressDXT1(pixels, width, height);
            case DXT3 -> TextureUtils.decompressDXT3(pixels, width, height);
            case DXT5 -> TextureUtils.decompressDXT5(pixels, width, height);
            case RGBA8 -> rgba8(pixels, width, height);
            case PALETTE_8_BIT -> p8(pixels, width, height);
            case G16 -> g16(pixels, width, height);
            default -> throw new IllegalStateException(id + ": format " + format + " is not decodable");
        };
    }

    private static BufferedImage rgba8(byte[] px, int width, int height) {
        BufferedImage image = new BufferedImage(width, height, BufferedImage.TYPE_INT_ARGB);
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                int i = (y * width + x) * 4;
                int b = px[i] & 0xFF, g = px[i + 1] & 0xFF, r = px[i + 2] & 0xFF, a = px[i + 3] & 0xFF;
                image.setRGB(x, y, (a << 24) | (r << 16) | (g << 8) | b);
            }
        }
        return image;
    }

    private static BufferedImage p8(byte[] px, int width, int height) {
        BufferedImage image = new BufferedImage(width, height, BufferedImage.TYPE_BYTE_GRAY);
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                int gray = px[y * width + x] & 0xFF;
                image.setRGB(x, y, (gray << 16) | (gray << 8) | gray);
            }
        }
        return image;
    }

    private static BufferedImage g16(byte[] px, int width, int height) {
        BufferedImage image = new BufferedImage(width, height, BufferedImage.TYPE_USHORT_GRAY);
        ByteBuffer buffer = ByteBuffer.wrap(px).order(ByteOrder.LITTLE_ENDIAN);
        short[] raster = new short[width * height];
        for (int i = 0; i < raster.length; i++) raster[i] = buffer.getShort();
        image.getRaster().setDataElements(0, 0, width, height, raster);
        return image;
    }

    private static int intProp(Texture tex, String name, String id) {
        for (Property prop : tex.properties) {
            if (prop instanceof IntegerProperty ip && name.equals(prop.name.name)) return ip.value;
        }
        throw new IllegalStateException(id + " has no " + name + " property");
    }

    private static int byteProp(Texture tex, String name, String id) {
        for (Property prop : tex.properties) {
            if (prop instanceof ByteProperty bp && name.equals(prop.name.name)) return bp.value & 0xFF;
        }
        throw new IllegalStateException(id + " has no " + name + " byte property");
    }
}
