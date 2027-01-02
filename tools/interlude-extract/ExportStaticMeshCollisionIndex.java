import io.github.l2terrain.crypto.L2Decryptor;
import net.shrimpworks.unreal.packages.Package;
import net.shrimpworks.unreal.packages.PackageReader;
import net.shrimpworks.unreal.packages.entities.ExportedObject;
import java.io.*;
import java.nio.file.*;
import java.util.*;

class StaticMeshVerReader extends PackageReader {
    StaticMeshVerReader(Path p, int v) throws IOException {
        super(p);
        this.version = v;
    }
}

public class ExportStaticMeshCollisionIndex {
    static int readPropSize(PackageReader r, int sizeBits) {
        return switch (sizeBits) {
            case 0 -> 1;
            case 1 -> 2;
            case 2 -> 4;
            case 3 -> 12;
            case 4 -> 16;
            case 5 -> r.readByte() & 0xFF;
            case 6 -> r.readShort() & 0xFFFF;
            case 7 -> r.readInt();
            default -> throw new IllegalStateException("bad sizeBits " + sizeBits);
        };
    }

    static int readArrayIndex(PackageReader r) {
        int b0 = r.readByte() & 0xFF;
        if ((b0 & 0x80) == 0) return b0;
        int b1 = r.readByte() & 0xFF;
        if ((b0 & 0x40) == 0) return ((b0 & 0x7F) << 8) | b1;
        int b2 = r.readByte() & 0xFF;
        int b3 = r.readByte() & 0xFF;
        return ((b0 & 0x3F) << 24) | (b1 << 16) | (b2 << 8) | b3;
    }

    static class SlotRaw {
        final String material;
        final Boolean enableCollision; // null = absent
        SlotRaw(String material, Boolean enableCollision) {
            this.material = material;
            this.enableCollision = enableCollision;
        }
    }

    static void readTaggedStruct(Package pkg, PackageReader r, int endPos, Map<String, Object> out,
                                 Set<String> seenPropNames) {
        while (r.currentPosition() < endPos) {
            int nameIdx = r.readIndex();
            if (nameIdx < 0 || nameIdx >= pkg.names.length)
                throw new IllegalStateException("bad nameIdx " + nameIdx);
            String propName = pkg.names[nameIdx].name;
            if ("None".equals(propName)) break;
            if (seenPropNames != null) seenPropNames.add(propName);

            int info = r.readByte() & 0xFF;
            int type = info & 0x0F;
            int sizeBits = (info >> 4) & 0x07;
            boolean isArray = (info & 0x80) != 0;

            if (type == 10) r.readIndex();
            int size = readPropSize(r, sizeBits);
            if (isArray && type != 3) readArrayIndex(r);

            int startPos = r.currentPosition();
            if (type == 3) {
                out.put(propName, isArray);
                continue;
            }
            if (type == 5) {
                int ref = r.readIndex();
                if ("Material".equals(propName)) {
                    String matName = "";
                    if (ref < 0) matName = pkg.imports[-ref - 1].name.name;
                    else if (ref > 0) matName = pkg.objects[ref - 1].name.name;
                    out.put("Material", matName);
                } else if ("CollisionModel".equals(propName) || "KModel".equals(propName) || "KPhysicsProps".equals(propName)) {
                    out.put(propName, ref != 0);
                }
            } else if (type == 9 && "Materials".equals(propName)) {
                int count = r.readIndex();
                List<SlotRaw> list = new ArrayList<>(count);
                for (int i = 0; i < count; i++) {
                    Map<String, Object> elem = new HashMap<>();
                    readTaggedStruct(pkg, r, startPos + size, elem, null);
                    Boolean ec = (Boolean) elem.get("EnableCollision");
                    String matName = (String) elem.getOrDefault("Material", "");
                    list.add(new SlotRaw(matName, ec));
                }
                out.put("Materials", list);
            }
            r.moveTo(startPos + size);
        }
    }

    static String buildFullRef(Package pkg, String pkgName, ExportedObject exp) {
        List<String> parts = new ArrayList<>();
        parts.add(exp.name.name);
        var cur = exp.groupIndex;
        while (cur != null && cur.index > 0) {
            var parent = pkg.objects[cur.index - 1];
            if (parent == null) break;
            parts.add(parent.name.name);
            cur = parent.groupIndex;
        }
        parts.add(pkgName);
        Collections.reverse(parts);
        return String.join(".", parts);
    }

    static class TriCount {
        long t, f, a;
        final List<String> exT = new ArrayList<>();
        final List<String> exF = new ArrayList<>();
        final List<String> exA = new ArrayList<>();
        void add(Boolean v, String example) {
            if (v == null) { a++; if (exA.size() < 5) exA.add(example); }
            else if (v) { t++; if (exT.size() < 5) exT.add(example); }
            else { f++; if (exF.size() < 5) exF.add(example); }
        }
        void print(String name) {
            System.out.printf("  %-26s true=%-6d false=%-6d absent=%-6d%n", name, t, f, a);
            if (!exT.isEmpty()) System.out.println("    ex true:   " + exT);
            if (!exF.isEmpty()) System.out.println("    ex false:  " + exF);
            if (!exA.isEmpty()) System.out.println("    ex absent: " + exA);
        }
    }

    public static void main(String[] args) throws Exception {
        boolean auditMode = false;
        List<String> pos = new ArrayList<>();
        for (String a : args) {
            if ("--audit-three-state".equals(a)) auditMode = true;
            else pos.add(a);
        }
        if (pos.size() < (auditMode ? 1 : 2)) {
            System.err.println("Usage: ExportStaticMeshCollisionIndex [--audit-three-state] <StaticMeshesDir> [out.tsv]");
            System.exit(2);
        }
        Path smDir = Path.of(pos.get(0));
        Path outTsv = pos.size() >= 2 ? Path.of(pos.get(1)) : null;

        List<String> rows = new ArrayList<>();
        int errors = 0;
        int totalMeshes = 0;
        int totalPackages = 0;
        long totalModelExports = 0;
        long totalMeshesWithCollisionModel = 0;

        TriCount ecCount = new TriCount();
        TriCount ubCount = new TriCount();
        TriCount ulCount = new TriCount();
        TriCount ukCount = new TriCount();
        long cmTrue = 0, cmFalse = 0;
        long cmByProp = 0, cmByChildModel = 0;
        long cmWithUbTrue = 0, cmWithUbAbsent = 0;
        long cmWithUlTrue = 0, cmWithUlAbsent = 0;
        long cmWithUkTrue = 0, cmWithUkAbsent = 0;
        List<String> cmExamples = new ArrayList<>();
        Set<String> allPropNames = new TreeSet<>();
        Map<String, Integer> exportClasses = new TreeMap<>();

        try (var stream = Files.list(smDir)) {
            List<Path> usxFiles = stream
                .filter(p -> p.getFileName().toString().toLowerCase().endsWith(".usx"))
                .sorted()
                .toList();
            totalPackages = usxFiles.size();

            for (Path usx : usxFiles) {
                String pkgName = usx.getFileName().toString();
                pkgName = pkgName.substring(0, pkgName.length() - 4);
                Path tmp = Files.createTempFile("usx_", ".tmp");
                int modelExports = 0;
                int meshesWithCollisionModel = 0;
                try {
                    L2Decryptor.decryptFile(usx, tmp);
                    try (Package pkg = new Package(new PackageReader(tmp));
                         PackageReader r = new StaticMeshVerReader(tmp, pkg.version)) {

                        // Completeness guard: every UModel export that is a direct child of a StaticMesh must
                        // be marked hasCollisionModel. Orphan package-level Models (editor debris) are ignored.
                        // KMeshProps is default Karma mass data on many meshes — not a CollisionModel marker.
                        Set<Integer> meshesWithChildModel = new HashSet<>();
                        int childModelExportsUnderStaticMeshes = 0;
                        for (int idx = 0; idx < pkg.objects.length; idx++) {
                            ExportedObject obj = pkg.objects[idx];
                            if (obj == null) continue;
                            if ("Model".equals(obj.classIndex.get().name().name)) modelExports++;
                        }
                        for (int idx = 0; idx < pkg.objects.length; idx++) {
                            ExportedObject obj = pkg.objects[idx];
                            if (obj == null) continue;
                            String cls = obj.classIndex.get().name().name;
                            exportClasses.merge(cls, 1, Integer::sum);
                            if (!"Model".equals(cls)) continue;
                            if (obj.groupIndex == null || obj.groupIndex.index <= 0) continue;
                            int parentIdx = obj.groupIndex.index - 1;
                            ExportedObject parent = pkg.objects[parentIdx];
                            if (parent != null && "StaticMesh".equals(parent.classIndex.get().name().name)) {
                                childModelExportsUnderStaticMeshes++;
                                meshesWithChildModel.add(obj.groupIndex.index);
                            }
                        }

                        for (int idx = 0; idx < pkg.objects.length; idx++) {
                            ExportedObject exp = pkg.objects[idx];
                            if (exp == null) continue;
                            if (!"StaticMesh".equals(exp.classIndex.get().name().name)) continue;
                            totalMeshes++;
                            try {
                                r.moveTo(exp.pos);
                                Map<String, Object> props = new HashMap<>();
                                readTaggedStruct(pkg, r, exp.pos + exp.size, props, auditMode ? allPropNames : null);

                                Boolean ubRaw = (Boolean) props.get("UseSimpleBoxCollision");
                                Boolean ulRaw = (Boolean) props.get("UseSimpleLineCollision");
                                Boolean ukRaw = (Boolean) props.get("UseSimpleKarmaCollision");

                                boolean hasCmProp = Boolean.TRUE.equals(props.get("CollisionModel"))
                                    || Boolean.TRUE.equals(props.get("KModel"))
                                    || Boolean.TRUE.equals(props.get("KPhysicsProps"));
                                boolean hasCmChild = meshesWithChildModel.contains(idx + 1);
                                boolean hasCm = hasCmProp || hasCmChild;
                                if (hasCm) meshesWithCollisionModel++;

                                @SuppressWarnings("unchecked")
                                List<SlotRaw> mats = (List<SlotRaw>) props.get("Materials");
                                if (mats == null) mats = Collections.emptyList();

                                String fullRef = buildFullRef(pkg, pkgName, exp);

                                if (auditMode) {
                                    ubCount.add(ubRaw, fullRef);
                                    ulCount.add(ulRaw, fullRef);
                                    ukCount.add(ukRaw, fullRef);
                                    for (int s = 0; s < mats.size(); s++) {
                                        SlotRaw sl = mats.get(s);
                                        ecCount.add(sl.enableCollision, fullRef + "[" + s + ":" + sl.material + "]");
                                    }
                                    if (hasCm) {
                                        cmTrue++;
                                        if (hasCmProp) cmByProp++;
                                        if (hasCmChild) cmByChildModel++;
                                        if (cmExamples.size() < 10) cmExamples.add(fullRef + " (prop=" + hasCmProp + ",child=" + hasCmChild + ")");
                                        if (Boolean.TRUE.equals(ubRaw)) cmWithUbTrue++;
                                        if (ubRaw == null) cmWithUbAbsent++;
                                        if (Boolean.TRUE.equals(ulRaw)) cmWithUlTrue++;
                                        if (ulRaw == null) cmWithUlAbsent++;
                                        if (Boolean.TRUE.equals(ukRaw)) cmWithUkTrue++;
                                        if (ukRaw == null) cmWithUkAbsent++;
                                    } else {
                                        cmFalse++;
                                    }
                                }

                                if (outTsv != null) {
                                    boolean ub = Boolean.TRUE.equals(ubRaw);
                                    boolean ul = Boolean.TRUE.equals(ulRaw);
                                    boolean uk = Boolean.TRUE.equals(ukRaw);
                                    List<String> slotStrs = new ArrayList<>(mats.size());
                                    for (int s = 0; s < mats.size(); s++) {
                                        SlotRaw sl = mats.get(s);
                                        if (sl.enableCollision == null) {
                                            throw new IllegalStateException(
                                                "Missing EnableCollision on " + fullRef + " slot " + s + " (" + sl.material + ")");
                                        }
                                        slotStrs.add(sl.material + ":" + (sl.enableCollision ? "1" : "0"));
                                    }
                                    rows.add(String.format("%s	%s	%s	%d	%d	%d	%d	%s",
                                        fullRef, pkgName, exp.name.name,
                                        ub ? 1 : 0, ul ? 1 : 0, uk ? 1 : 0, hasCm ? 1 : 0,
                                        String.join(",", slotStrs)));
                                }
                            } catch (Exception e) {
                                errors++;
                                System.err.printf("ERROR reading %s.%s: %s%n", pkgName, exp.name.name, e);
                            }
                        }

                        if (childModelExportsUnderStaticMeshes > meshesWithCollisionModel) {
                            errors++;
                            System.err.printf(
                                "ERROR package %s: %d Model exports parented under StaticMesh but only %d marked hasCollisionModel; "
                                + "the collision index would miss collision models.%n",
                                pkgName, childModelExportsUnderStaticMeshes, meshesWithCollisionModel);
                        }
                    }
                    totalModelExports += modelExports;
                    totalMeshesWithCollisionModel += meshesWithCollisionModel;
                } catch (Exception e) {
                    errors++;
                    System.err.printf("ERROR opening package %s: %s%n", pkgName, e);
                } finally {
                    Files.deleteIfExists(tmp);
                }
            }
        }

        if (auditMode) {
            System.out.printf("=== 3-State Collision Audit (%d packages, %d StaticMeshes, %d errors) ===%n",
                totalPackages, totalMeshes, errors);
            ecCount.print("EnableCollision (slots)");
            ubCount.print("UseSimpleBoxCollision");
            ulCount.print("UseSimpleLineCollision");
            ukCount.print("UseSimpleKarmaCollision");
            System.out.printf("  hasCollisionModel: true=%d (prop=%d, childModel=%d), false=%d%n",
                cmTrue, cmByProp, cmByChildModel, cmFalse);
            System.out.printf("  hasCollisionModel==true with UseSimpleBox:   true=%d, absent=%d%n", cmWithUbTrue, cmWithUbAbsent);
            System.out.printf("  hasCollisionModel==true with UseSimpleLine:  true=%d, absent=%d%n", cmWithUlTrue, cmWithUlAbsent);
            System.out.printf("  hasCollisionModel==true with UseSimpleKarma: true=%d, absent=%d%n", cmWithUkTrue, cmWithUkAbsent);
            if (!cmExamples.isEmpty()) System.out.println("  hasCollisionModel examples: " + cmExamples);
            System.out.println("  StaticMesh tagged props seen: " + allPropNames);
            System.out.println("  Export classes in .usx: " + exportClasses);
        }

        if (errors > 0) {
            System.err.printf("FAILED: %d errors encountered.%n", errors);
            System.exit(1);
        }

        if (outTsv != null) {
            rows.sort(String.CASE_INSENSITIVE_ORDER);
            try (PrintWriter pw = new PrintWriter(Files.newBufferedWriter(outTsv))) {
                pw.println("fullRef	package	mesh	useSimpleBox	useSimpleLine	useSimpleKarma	hasCollisionModel	slots");
                for (String row : rows) pw.println(row);
            }
            System.out.printf("Exported %d meshes (%d errors) to %s%n", rows.size(), errors, outTsv);
            System.out.printf("Model completeness: %d Model exports, %d meshes with hasCollisionModel across %d packages%n",
                totalModelExports, totalMeshesWithCollisionModel, totalPackages);
        }
    }
}

