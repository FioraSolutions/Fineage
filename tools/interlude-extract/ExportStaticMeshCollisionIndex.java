import io.github.l2terrain.crypto.L2Decryptor;
import net.shrimpworks.unreal.packages.Package;
import net.shrimpworks.unreal.packages.PackageReader;
import net.shrimpworks.unreal.packages.entities.ExportedObject;
import java.io.*;
import java.nio.file.*;
import java.util.*;

class StaticMeshVerReader extends PackageReader {
    VerReaderF(Path p, int v) throws IOException { super(p); this.version = v; }
}

public class ExportStaticMeshCollisionIndex {
    static int readPropSize(PackageReader r, int sizeBits) {
        return switch (sizeBits) {
            case 0 -> 1; case 1 -> 2; case 2 -> 4; case 3 -> 12; case 4 -> 16;
            case 5 -> r.readByte() & 0xFF; case 6 -> r.readShort() & 0xFFFF; case 7 -> r.readInt();
            default -> throw new IllegalStateException("bad sizeBits " + sizeBits);
        };
    }

    static void readTaggedStruct(Package pkg, PackageReader r, int endPos, Map<String, Object> out) {
        while (r.currentPosition() < endPos) {
            int nameIdx = r.readIndex();
            if (nameIdx < 0 || nameIdx >= pkg.names.length)
                throw new IllegalStateException("bad nameIdx " + nameIdx);
            String propName = pkg.names[nameIdx].name;
            if ("None".equals(propName)) break;

            int info = r.readByte() & 0xFF;
            int type = info & 0x0F;
            int sizeBits = (info >> 4) & 0x07;
            boolean isArray = (info & 0x80) != 0;

            if (type == 10) r.readIndex();
            int size = readPropSize(r, sizeBits);
            if (isArray && type != 3) r.readByte();

            int startPos = r.currentPosition();
            if (type == 3) {
                out.put(propName, isArray);
                continue;
            }
            if (type == 5 && "Material".equals(propName)) {
                int ref = r.readIndex();
                String matName = "";
                if (ref < 0) matName = pkg.imports[-ref - 1].name.name;
                else if (ref > 0) matName = pkg.objects[ref - 1].name.name;
                out.put("Material", matName);
            } else if (type == 9 && "Materials".equals(propName)) {
                int count = r.readIndex();
                List<String> list = new ArrayList<>(count);
                for (int i = 0; i < count; i++) {
                    Map<String, Object> elem = new HashMap<>();
                    readTaggedStruct(pkg, r, startPos + size, elem);
                    Boolean ec = (Boolean) elem.get("EnableCollision");
                    String matName = (String) elem.getOrDefault("Material", "");
                    list.add(matName + ":" + (ec == null || ec ? "1" : "0"));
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

    public static void main(String[] args) throws Exception {
        Path smDir = Path.of(args[0]);
        Path outTsv = Path.of(args[1]);
        List<String> rows = new ArrayList<>();
        int errors = 0;

        try (var stream = Files.list(smDir)) {
            List<Path> usxFiles = stream.filter(p -> p.getFileName().toString().toLowerCase().endsWith(".usx"))
                                        .sorted().toList();
            for (Path usx : usxFiles) {
                String pkgName = usx.getFileName().toString();
                pkgName = pkgName.substring(0, pkgName.length() - 4);
                Path tmp = Files.createTempFile("usx_", ".tmp");
                try {
                    L2Decryptor.decryptFile(usx, tmp);
                    try (Package pkg = new Package(new PackageReader(tmp));
                         PackageReader r = new StaticMeshVerReader(tmp, pkg.version)) {
                        for (ExportedObject exp : pkg.objects) {
                            if (exp == null) continue;
                            if (!"StaticMesh".equals(exp.classIndex.get().name().name)) continue;
                            try {
                                r.moveTo(exp.pos);
                                Map<String, Object> props = new HashMap<>();
                                readTaggedStruct(pkg, r, exp.pos + exp.size, props);
                                boolean ub = Boolean.TRUE.equals(props.get("UseSimpleBoxCollision"));
                                boolean ul = Boolean.TRUE.equals(props.get("UseSimpleLineCollision"));
                                boolean uk = Boolean.TRUE.equals(props.get("UseSimpleKarmaCollision"));
                                @SuppressWarnings("unchecked")
                                List<String> mats = (List<String>) props.get("Materials");
                                if (mats == null) mats = Collections.emptyList();
                                String fullRef = buildFullRef(pkg, pkgName, exp);
                                rows.add(String.format("%s	%s	%s	%d	%d	%d	%s",
                                    fullRef, pkgName, exp.name.name, ub?1:0, ul?1:0, uk?1:0, String.join(",", mats)));
                            } catch (Exception e) {
                                errors++;
                            }
                        }
                    }
                } finally {
                    Files.deleteIfExists(tmp);
                }
            }
        }
        rows.sort(String.CASE_INSENSITIVE_ORDER);
        try (PrintWriter pw = new PrintWriter(Files.newBufferedWriter(outTsv))) {
            pw.println("fullRef	package	mesh	useSimpleBox	useSimpleLine	useSimpleKarma	slots");
            for (String r : rows) pw.println(r);
        }
        System.out.printf("Exported %d meshes (%d errors) to %s%n", rows.size(), errors, outTsv);
    }
}
