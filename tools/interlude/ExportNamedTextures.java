// Export named UE2 Texture objects from an L2 .utx as PNG.
//   java -cp L2TerrainExtractor-all.jar ExportNamedTextures.java <pkg.utx> <outDir> name1,name2
import io.github.l2terrain.crypto.L2Decryptor;
import io.github.l2terrain.utils.TextureDecoder;
import io.github.l2terrain.utils.UnrealPackageUtils;
import net.shrimpworks.unreal.packages.PackageReader;
import net.shrimpworks.unreal.packages.entities.Export;
import net.shrimpworks.unreal.packages.entities.ExportedEntry;
import net.shrimpworks.unreal.packages.entities.ExportedObject;
import net.shrimpworks.unreal.packages.entities.objects.Texture;
import net.shrimpworks.unreal.packages.entities.objects.TextureBase;

import javax.imageio.ImageIO;
import java.awt.image.BufferedImage;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.HashSet;
import java.util.Locale;
import java.util.Set;

public class ExportNamedTextures {
    public static void main(String[] a) throws Exception {
        if (a.length < 3) {
            System.err.println("usage: ExportNamedTextures <pkg.utx> <outDir> name1,name2");
            System.exit(2);
        }
        Path utx = Path.of(a[0]);
        Path out = Path.of(a[1]);
        Files.createDirectories(out);
        boolean exportAll = "*".equals(a[2]);
        Set<String> want = new HashSet<>();
        if (!exportAll) {
            for (String s : a[2].split(",")) {
                if (!s.isBlank()) want.add(s.toLowerCase(Locale.ROOT));
            }
        }
        Path tmp = Files.createTempFile("l2tex_", ".utx");
        int wrote = 0;
        try {
            L2Decryptor.decryptFile(utx, tmp);
            try (var pkg = new net.shrimpworks.unreal.packages.Package(new PackageReader(tmp))) {
                for (Export export : pkg.exports) {
                    String name = export.name.name;
                    if (!exportAll && !want.contains(name.toLowerCase(Locale.ROOT))) continue;
                    String cls = export.classIndex.get().name().name;
                    if (!"Texture".equals(cls)) {
                        System.out.println("SKIP class=" + cls + " " + name);
                        continue;
                    }
                    ExportedObject obj = export instanceof ExportedObject eo ? eo
                            : export instanceof ExportedEntry ee ? ee.asObject() : null;
                    if (obj == null) {
                        System.out.println("SKIP no-object " + name);
                        continue;
                    }
                    var texObj = pkg.object(obj);
                    if (!(texObj instanceof Texture tex)) {
                        System.out.println("SKIP not-texture " + name);
                        continue;
                    }
                    byte[] exportData = UnrealPackageUtils.readExportData(tex, obj);
                    BufferedImage image = TextureDecoder.decode(utx.getFileName().toString(), name, tex, exportData);
                    TextureBase.Format format = tex.format();
                    Path png = out.resolve(name + ".png");
                    ImageIO.write(image, "PNG", png.toFile());
                    System.out.println("WROTE " + png.getFileName() + " " + format + " " + image.getWidth() + "x" + image.getHeight());
                    wrote++;
                }
            }
        } finally {
            Files.deleteIfExists(tmp);
        }
        if (exportAll) {
            System.out.println("done " + wrote + " textures from " + utx.getFileName());
        } else {
            System.out.println("done " + wrote + "/" + want.size() + " from " + utx.getFileName());
        }
        if (wrote == 0) System.exit(1);
    }
}
