import com.rost.cruma.core.unreal.ClientSearchPaths;
import com.rost.cruma.core.unreal.UArchive;
import com.rost.cruma.core.unreal.UArchiveLoader;
import com.rost.cruma.core.unreal.UArchiveLoader.USearchConfig;
import com.rost.cruma.core.unreal.UObject;
import com.rost.cruma.core.unreal.UObjectExport;
import com.rost.cruma.core.unreal.UObjectImport;
import com.rost.cruma.core.unreal.USkeletalMesh;
import java.io.BufferedWriter;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;

/**
 * Extracts every SkeletalMesh -> MeshAnimation (DefaultAnim) reference from Interlude .ukx packages.
 *
 * Usage: ExportSkeletalMeshAnimations <client-root> <out-tsv> [package.ukx ...]
 */
public final class ExportSkeletalMeshAnimations {
    static final class Row {
        final String meshStem;
        final String meshAnimation;
        final String meshPackage;
        final String animPackage;

        Row(String meshStem, String meshAnimation, String meshPackage, String animPackage) {
            this.meshStem = meshStem;
            this.meshAnimation = meshAnimation;
            this.meshPackage = meshPackage;
            this.animPackage = animPackage;
        }
    }

    public static void main(String[] args) throws Exception {
        if (args.length < 2) {
            System.err.println("Usage: ExportSkeletalMeshAnimations <client-root> <out-tsv> [package.ukx ...]");
            System.exit(2);
        }
        Path root = Path.of(args[0]).toAbsolutePath();
        Path out = Path.of(args[1]).toAbsolutePath();
        List<String> packages = new ArrayList<>();
        if (args.length > 2) {
            for (int i = 2; i < args.length; i++) packages.add(args[i]);
        } else {
            Path animDir = root.resolve("Animations");
            if (Files.isDirectory(animDir)) {
                try (var stream = Files.list(animDir)) {
                    stream.filter(p -> p.getFileName().toString().toLowerCase(Locale.ROOT).endsWith(".ukx"))
                            .sorted(Comparator.comparing(p -> p.getFileName().toString().toLowerCase(Locale.ROOT)))
                            .forEach(p -> packages.add(p.getFileName().toString()));
                }
            }
        }

        var entries = ClientSearchPaths.read(root);
        if (entries == null || entries.isEmpty()) entries = ClientSearchPaths.DEFAULT;
        List<USearchConfig> configs = new ArrayList<>();
        for (var e : entries) configs.add(new USearchConfig(e.directory(), e.extension()));
        var loader = new UArchiveLoader(root, configs);

        Map<String, Row> byLowerMesh = new LinkedHashMap<>();
        int totalMeshes = 0;
        int noAnim = 0;
        int failed = 0;

        for (String pkg : packages) {
            String logical = stripExt(pkg);
            UArchive a = load(loader, logical);
            if (a == null) {
                System.err.println("MISSING " + pkg);
                continue;
            }
            for (UObjectExport exp : a.getExportMap()) {
                if (!"SkeletalMesh".equals(exp.getClassName())) continue;
                totalMeshes++;
                String meshName = exp.getObjectName();
                if (meshName == null || meshName.isEmpty()) continue;

                UObject obj;
                try {
                    obj = a.getObjectLoader().exportObject(exp);
                } catch (Exception ex) {
                    failed++;
                    System.err.println("WARN failed to load " + logical + "." + meshName + ": " + ex.getMessage());
                    continue;
                }
                if (!(obj instanceof USkeletalMesh sk)) continue;

                int animIdx = sk.getAnimationIndex();
                if (animIdx == 0) {
                    noAnim++;
                    continue;
                }

                String animName = null;
                String animPkg = logical;
                if (animIdx > 0) {
                    UObjectExport ae = a.getExportMap().get(animIdx - 1);
                    animName = ae.getObjectName();
                } else {
                    UObjectImport ai = a.getImportMap().get(-animIdx - 1);
                    animName = ai.getObjectName();
                    animPkg = resolveImportOuter(a, ai);
                }
                if (animName == null || animName.isEmpty()) {
                    noAnim++;
                    continue;
                }

                String key = meshName.toLowerCase(Locale.ROOT);
                Row row = new Row(meshName, animName, logical, animPkg);
                Row prev = byLowerMesh.get(key);
                if (prev != null && !prev.meshAnimation.equalsIgnoreCase(row.meshAnimation)) {
                    System.err.println("WARN duplicate meshStem with different MeshAnimation: "
                            + meshName + " (" + prev.meshPackage + " -> " + prev.meshAnimation
                            + " vs " + row.meshPackage + " -> " + row.meshAnimation + ")");
                }
                byLowerMesh.putIfAbsent(key, row);
            }
        }

        // Classic Npcgrp.txt renames young_fox_m00 to keltir_m00 while keeping Fox_anim takes.
        if (byLowerMesh.containsKey("young_fox_m00") && !byLowerMesh.containsKey("keltir_m00")) {
            Row yf = byLowerMesh.get("young_fox_m00");
            byLowerMesh.put("keltir_m00", new Row("keltir_m00", yf.meshAnimation, yf.meshPackage, yf.animPackage));
        }
        // Npcgrp fox monsters use mesh_name LineageMonsters.fox_m00; UKX only exports young_fox_m00.
        if (byLowerMesh.containsKey("young_fox_m00") && !byLowerMesh.containsKey("fox_m00")) {
            Row yf = byLowerMesh.get("young_fox_m00");
            byLowerMesh.put("fox_m00", new Row("fox_m00", yf.meshAnimation, yf.meshPackage, yf.animPackage));
        }

        List<Row> rows = new ArrayList<>(byLowerMesh.values());
        rows.sort(Comparator.comparing(r -> r.meshStem.toLowerCase(Locale.ROOT)));

        Files.createDirectories(out.getParent());
        try (BufferedWriter w = Files.newBufferedWriter(out, StandardCharsets.UTF_8)) {
            w.write("# meshStem\tmeshAnimation\tmeshPackage\tanimPackage\n");
            for (Row r : rows) {
                w.write(r.meshStem);
                w.write('\t');
                w.write(r.meshAnimation);
                w.write('\t');
                w.write(r.meshPackage);
                w.write('\t');
                w.write(r.animPackage);
                w.write('\n');
            }
        }

        System.err.printf(Locale.ROOT,
                "Wrote %d SkeletalMesh -> MeshAnimation rows to %s (total=%d, noAnim=%d, failed=%d)%n",
                rows.size(), out, totalMeshes, noAnim, failed);
    }

    static String resolveImportOuter(UArchive a, UObjectImport imp) {
        int outer = imp.getPackageIndex();
        String result = "";
        int guard = 0;
        while (outer < 0 && guard++ < 16) {
            UObjectImport parent = a.getImportMap().get(-outer - 1);
            result = parent.getObjectName();
            outer = parent.getPackageIndex();
        }
        return result;
    }

    static UArchive load(UArchiveLoader loader, String name) {
        UArchive a = loader.loadArchiveIfPresent(name);
        if (a == null) a = loader.loadArchiveIfPresent(name.toLowerCase(Locale.ROOT));
        if (a == null && name != null && !name.isEmpty()) {
            a = loader.loadArchiveIfPresent(Character.toUpperCase(name.charAt(0)) + name.substring(1));
        }
        return a;
    }

    static String stripExt(String s) {
        int dot = s.lastIndexOf('.');
        return dot >= 0 ? s.substring(0, dot) : s;
    }
}
