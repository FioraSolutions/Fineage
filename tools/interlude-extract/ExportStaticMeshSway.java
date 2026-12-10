import com.rost.cruma.core.unreal.ClientSearchPaths;
import com.rost.cruma.core.unreal.UArchive;
import com.rost.cruma.core.unreal.UArchiveLoader;
import com.rost.cruma.core.unreal.UArchiveLoader.USearchConfig;
import com.rost.cruma.core.unreal.UObject;
import com.rost.cruma.core.unreal.UObjectExport;
import com.rost.cruma.core.unreal.UStaticMesh;
import java.io.BufferedWriter;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;
import java.util.stream.Stream;

/**
 * Per-mesh sway fields of every UStaticMesh in the client's StaticMeshes/*.usx:
 * bSwayObject, Frequency, MaxSwayAngle (native UStaticMesh fields, licensee > 11).
 * One TSV row per export, keyed by the full object path Package[.Group].Name that the
 * map t3d / StaticMeshActor.json use. No binary payload is written.
 * Any mesh Cruma cannot deserialize is a failure naming the package and export; the
 * tool then exits 3 so a partial table never ships.
 */
public final class ExportStaticMeshSway {
    public static void main(String[] args) throws Exception {
        if (args.length < 2) {
            System.err.println("usage: ExportStaticMeshSway <client root> <out.tsv>");
            System.exit(2);
        }
        Path root = Path.of(args[0]);
        Path out = Path.of(args[1]);
        var entries = ClientSearchPaths.read(root);
        if (entries == null || entries.isEmpty()) entries = ClientSearchPaths.DEFAULT;
        List<USearchConfig> configs = new ArrayList<>();
        for (var e : entries) configs.add(new USearchConfig(e.directory(), e.extension()));
        UArchiveLoader loader = new UArchiveLoader(root, configs);

        Path dir = root.resolve("StaticMeshes");
        if (!Files.isDirectory(dir)) dir = root.resolve("staticmeshes");
        List<Path> packages = new ArrayList<>();
        try (Stream<Path> s = Files.list(dir)) {
            s.filter(p -> p.getFileName().toString().toLowerCase(Locale.ROOT).endsWith(".usx"))
                .sorted((a, b) -> a.getFileName().toString().compareToIgnoreCase(b.getFileName().toString()))
                .forEach(packages::add);
        }

        List<String> rows = new ArrayList<>();
        List<String> failures = new ArrayList<>();
        for (Path p : packages) {
            String file = p.getFileName().toString();
            String pkg = file.substring(0, file.length() - 4);
            UArchive ar;
            try {
                ar = loader.loadArchive(pkg);
            } catch (Throwable t) {
                failures.add(pkg + "\t*\tpackage load failed: " + t);
                continue;
            }
            if (ar == null) {
                failures.add(pkg + "\t*\tpackage not found by Cruma");
                continue;
            }
            List<?> exports = ar.getExportMap();
            for (int i = 0; i < exports.size(); i++) {
                UObjectExport ex = (UObjectExport) exports.get(i);
                if (!"StaticMesh".equals(ex.getClassName())) continue;
                String path = pkg + "." + groupPath(exports, ex) + ex.getObjectName();
                try {
                    UObject o = ar.getObjectLoader().loadObject(i + 1);
                    if (!(o instanceof UStaticMesh sm)) {
                        failures.add(pkg + "\t" + path + "\tloaded as " + (o == null ? "null" : o.getClass().getName()));
                        continue;
                    }
                    rows.add(path + "\t" + pkg + "\t" + (sm.isSwayObject() ? "1" : "0") + "\t"
                        + fmt(sm.getFrequency()) + "\t" + fmt(sm.getMaxSwayAngle()));
                } catch (Throwable t) {
                    failures.add(pkg + "\t" + path + "\t" + t);
                }
            }
        }
        rows.sort(String.CASE_INSENSITIVE_ORDER);
        try (BufferedWriter w = Files.newBufferedWriter(out, StandardCharsets.UTF_8)) {
            w.write("mesh\tpackage\tbSwayObject\tFrequency\tMaxSwayAngle\n");
            for (String r : rows) { w.write(r); w.write('\n'); }
        }
        System.out.println("meshes=" + rows.size() + " packages=" + packages.size() + " failures=" + failures.size());
        if (!failures.isEmpty()) {
            for (String f : failures) System.err.println("FAIL\t" + f);
            System.exit(3);
        }
    }

    /** Outer chain inside the package (UE groups), e.g. "tree." for speaking_tree_s.tree.splandtree1. */
    static String groupPath(List<?> exports, UObjectExport ex) {
        StringBuilder sb = new StringBuilder();
        int outer = ex.getPackageIndex();
        int guard = 0;
        while (outer > 0 && guard++ < 64) {
            UObjectExport o = (UObjectExport) exports.get(outer - 1);
            sb.insert(0, o.getObjectName() + ".");
            outer = o.getPackageIndex();
        }
        if (outer < 0)
            throw new IllegalStateException(ex.getObjectName() + " has an import as outer (" + outer + ")");
        return sb.toString();
    }

    static String fmt(float v) {
        // Shortest round-trip float text, so the TSV holds the exact serialized float.
        return Float.toString(v);
    }
}
