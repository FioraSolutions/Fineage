import com.rost.cruma.core.unreal.ClientSearchPaths;
import com.rost.cruma.core.unreal.UArchive;
import com.rost.cruma.core.unreal.UArchiveLoader;
import com.rost.cruma.core.unreal.UArchiveLoader.USearchConfig;
import com.rost.cruma.core.unreal.UObject;
import com.rost.cruma.core.unreal.UObjectExport;
import com.rost.cruma.core.unreal.UObjectRef;
import com.rost.cruma.core.unreal.UStaticMesh;
import java.io.BufferedWriter;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Locale;
import java.util.Set;
import java.util.stream.Stream;

/**
 * Every UStaticMesh export in the client's StaticMeshes/*.usx: per material slot,
 * retail mesh path (package outer chain), sway fields, and Material reference
 * (class + qualified import/export path from Cruma's UObjectRef.peekFullName).
 * Writes ue2-staticmesh-material-slots.tsv (one row per slot) and derives
 * ue2-staticmesh-sway.tsv (one row per mesh) for sway actors.
 */
public final class ExportStaticMeshSway {
    public static void main(String[] args) throws Exception {
        if (args.length < 3) {
            System.err.println("usage: ExportStaticMeshSway <client root> <slots.tsv> <sway.tsv>");
            System.exit(2);
        }
        Path root = Path.of(args[0]);
        Path slotsOut = Path.of(args[1]);
        Path swayOut = Path.of(args[2]);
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

        List<String> slotRows = new ArrayList<>();
        List<String> swayRows = new ArrayList<>();
        Set<String> swayMeshKeys = new LinkedHashSet<>();
        List<String> failures = new ArrayList<>();
        int meshCount = 0;
        int shaderSlots = 0;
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
                    meshCount++;
                    String sway = sm.isSwayObject() ? "1" : "0";
                    String freq = fmt(sm.getFrequency());
                    String angle = fmt(sm.getMaxSwayAngle());
                    String meshKey = path.toLowerCase(Locale.ROOT);
                    if (swayMeshKeys.add(meshKey)) {
                        swayRows.add(path + "\t" + pkg + "\t" + sway + "\t" + freq + "\t" + angle);
                    }
                    UStaticMesh.Material[] materials = sm.getMaterials();
                    if (materials == null) {
                        failures.add(pkg + "\t" + path + "\tMaterials array null");
                        continue;
                    }
                    for (int slot = 0; slot < materials.length; slot++) {
                        UObjectRef ref = materials[slot].getMaterial();
                        if (ref == null || ref.isNull()) {
                            slotRows.add(path + "\t" + pkg + "\t" + sway + "\t" + freq + "\t" + angle + "\t" + slot
                                + "\tNone\tNone");
                            continue;
                        }
                        String matClass = ref.peekClassName();
                        String matPath = ref.peekFullName();
                        if (matClass == null || matClass.isEmpty() || matPath == null || matPath.isEmpty()) {
                            failures.add(pkg + "\t" + path + "\tslot " + slot + " material ref missing class/path");
                            continue;
                        }
                        slotRows.add(path + "\t" + pkg + "\t" + sway + "\t" + freq + "\t" + angle + "\t" + slot
                            + "\t" + matClass + "\t" + matPath);
                        if ("Shader".equals(matClass)) shaderSlots++;
                    }
                } catch (Throwable t) {
                    failures.add(pkg + "\t" + path + "\t" + t);
                }
            }
        }
        slotRows.sort(String.CASE_INSENSITIVE_ORDER);
        swayRows.sort(String.CASE_INSENSITIVE_ORDER);
        Files.createDirectories(slotsOut.getParent());
        try (BufferedWriter w = Files.newBufferedWriter(slotsOut, StandardCharsets.UTF_8)) {
            w.write("mesh\tmesh_package\tbSwayObject\tFrequency\tMaxSwayAngle\tslot_index\tmaterial_class\tmaterial_path\n");
            for (String r : slotRows) { w.write(r); w.write('\n'); }
        }
        try (BufferedWriter w = Files.newBufferedWriter(swayOut, StandardCharsets.UTF_8)) {
            w.write("mesh\tpackage\tbSwayObject\tFrequency\tMaxSwayAngle\n");
            for (String r : swayRows) { w.write(r); w.write('\n'); }
        }
        System.out.println("packages=" + packages.size() + " meshes=" + meshCount + " slot_rows=" + slotRows.size()
            + " shader_slots=" + shaderSlots + " failures=" + failures.size());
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
        return Float.toString(v);
    }
}