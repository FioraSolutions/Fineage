// Write TerrainInfo export bytes for level-owned height (vertex grid) when the
// TerrainMap's .utx package is not shipped on the client.
//
//   java -cp L2TerrainExtractor-all.jar DumpTerrainInfoForHeight.java <map.unr> <outDir>
//
// Writes <outDir>/terrain-info.bin and prints one JSON line to stdout (location, scale, reference).
import io.github.l2terrain.crypto.L2Decryptor;
import io.github.l2terrain.utils.UnrealPackageUtils;
import net.shrimpworks.unreal.packages.Package;
import net.shrimpworks.unreal.packages.PackageReader;
import net.shrimpworks.unreal.packages.entities.Export;
import net.shrimpworks.unreal.packages.entities.ExportedEntry;
import net.shrimpworks.unreal.packages.entities.ExportedObject;
import net.shrimpworks.unreal.packages.entities.Import;
import net.shrimpworks.unreal.packages.entities.Named;
import net.shrimpworks.unreal.packages.entities.ObjectReference;
import net.shrimpworks.unreal.packages.entities.properties.ObjectProperty;
import net.shrimpworks.unreal.packages.entities.properties.Property;
import net.shrimpworks.unreal.packages.entities.properties.StructProperty;

import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;

public class DumpTerrainInfoForHeight {
    public static void main(String[] args) throws Exception {
        if (args.length < 2) {
            System.err.println("usage: DumpTerrainInfoForHeight <map.unr> <outDir>");
            System.exit(2);
        }
        Path map = Path.of(args[0]);
        Path out = Path.of(args[1]);
        Files.createDirectories(out);
        String mapFile = map.getFileName().toString();
        String mapStem = mapFile.toLowerCase(Locale.ROOT).endsWith(".unr")
            ? mapFile.substring(0, mapFile.length() - 4) : mapFile;
        Path mapTmp = Files.createTempFile("l2map_", ".unr");
        try {
            L2Decryptor.decryptFile(map, mapTmp);
            try (Package pkg = new Package(new PackageReader(mapTmp))) {
                Export terrain = null;
                for (Export exp : pkg.exports) {
                    if ("TerrainInfo".equals(exp.classIndex.get().name().name)) {
                        if (terrain != null) {
                            fail("more than one TerrainInfo in " + map.getFileName());
                        }
                        terrain = exp;
                    }
                }
                if (terrain == null) {
                    fail("no TerrainInfo in " + map.getFileName());
                }
                ExportedObject terrainObj = asObject(terrain);
                var loaded = pkg.object(terrainObj);
                ObjectProperty terrainMap = null;
                StructProperty.VectorProperty scale = null;
                StructProperty.VectorProperty location = null;
                for (Property prop : loaded.properties) {
                    if (prop instanceof ObjectProperty op && "TerrainMap".equals(prop.name.name)) terrainMap = op;
                    if (prop instanceof StructProperty.VectorProperty vp && "TerrainScale".equals(prop.name.name)) scale = vp;
                    if (prop instanceof StructProperty.VectorProperty vp && "Location".equals(prop.name.name)) location = vp;
                }
                if (terrainMap == null) fail("TerrainInfo has no TerrainMap");
                if (scale == null || location == null) fail("TerrainInfo is missing TerrainScale or Location");
                int index = terrainMap.value.index;
                String qualified = fullName(pkg, index, mapStem);
                byte[] info = UnrealPackageUtils.readExportData(pkg, terrainObj);
                Files.write(out.resolve("terrain-info.bin"), info);
                String json = "{"
                    + "\"map\":" + json(mapFile) + ","
                    + "\"reference\":" + json(qualified) + ","
                    + "\"location\":[" + f(location.x) + "," + f(location.y) + "," + f(location.z) + "],"
                    + "\"scale\":[" + f(scale.x) + "," + f(scale.y) + "," + f(scale.z) + "]"
                    + "}\n";
                System.out.print(json);
            }
        } finally {
            Files.deleteIfExists(mapTmp);
        }
    }

    static ExportedObject asObject(Export exp) {
        if (exp instanceof ExportedObject eo) return eo;
        if (exp instanceof ExportedEntry ee) return ee.asObject();
        fail("export " + exp.name.name + " has no object");
        return null;
    }

    static String fullName(Package pkg, int index, String mapPackage) {
        Named named = new ObjectReference(pkg, index).get();
        List<String> parts = new ArrayList<>();
        parts.add(named.name().name);
        if (named instanceof Import imp) {
            ObjectReference outer = imp.packageIndex;
            int guard = 0;
            while (outer != null && outer.index != 0 && guard++ < 8) {
                Named parent = outer.get();
                parts.add(0, parent.name().name);
                outer = parent instanceof Import pi ? pi.packageIndex : null;
            }
        } else {
            parts.add(0, mapPackage);
        }
        return String.join(".", parts);
    }

    static String f(float v) {
        return String.format(Locale.ROOT, "%.6f", v);
    }

    static String json(String s) {
        return "\"" + s.replace("\\", "\\\\").replace("\"", "\\\"") + "\"";
    }

    static void fail(String message) {
        System.err.println("ERROR " + message);
        System.exit(1);
        throw new IllegalStateException(message);
    }
}