import com.rost.cruma.core.unreal.ClientSearchPaths;
import com.rost.cruma.core.unreal.UArchive;
import com.rost.cruma.core.unreal.UArchiveLoader;
import com.rost.cruma.core.unreal.UArchiveLoader.USearchConfig;
import com.rost.cruma.core.unreal.UObject;
import com.rost.cruma.core.unreal.UObjectExport;
import com.rost.cruma.core.unreal.USkeletalMesh;
import com.rost.cruma.core.unreal.USkeletalMesh.Socket;
import java.io.BufferedWriter;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.Locale;

/**
 * Lossless export of glove skeletal mesh {@code e_Hand} (and {@code e_LHand} if present)
 * {@code AttachCoords} from Interlude race {@code .ukx} packages.
 *
 * Usage: ExportGloveEHandSockets &lt;client-root&gt; &lt;out-json&gt; [Fighter.ukx ...]
 */
public final class ExportGloveEHandSockets {
    public static void main(String[] args) throws Exception {
        if (args.length < 2) {
            System.err.println("Usage: ExportGloveEHandSockets <client-root> <out-json> [package.ukx ...]");
            System.exit(2);
        }
        Path root = Path.of(args[0]).toAbsolutePath();
        Path out = Path.of(args[1]).toAbsolutePath();
        List<String> packages = new ArrayList<>();
        if (args.length > 2) {
            for (int i = 2; i < args.length; i++) packages.add(args[i]);
        } else {
            packages.addAll(List.of(
                    "Fighter.ukx", "Elf.ukx", "DarkElf.ukx", "Dwarf.ukx",
                    "Magic.ukx", "Orc.ukx", "Shaman.ukx"));
        }

        var entries = ClientSearchPaths.read(root);
        if (entries == null || entries.isEmpty()) entries = ClientSearchPaths.DEFAULT;
        List<USearchConfig> configs = new ArrayList<>();
        for (var e : entries) configs.add(new USearchConfig(e.directory(), e.extension()));
        var loader = new UArchiveLoader(root, configs);

        List<Entry> all = new ArrayList<>();
        int missingSocket = 0;
        for (String pkg : packages) {
            String logical = stripExt(pkg);
            UArchive a = load(loader, logical);
            if (a == null) {
                System.err.println("MISSING " + pkg);
                continue;
            }
            for (UObjectExport exp : a.getExportMap()) {
                if (!"SkeletalMesh".equals(exp.getClassName())) continue;
                String name = exp.getObjectName();
                if (name == null || !name.endsWith("_g")) continue;
                Entry entry = readMesh(a, exp, logical, name);
                if (entry == null) {
                    missingSocket++;
                    System.err.println("WARN no e_Hand/e_LHand on " + logical + "." + name);
                } else {
                    all.add(entry);
                }
            }
        }

        all.sort(Comparator.comparing(e -> e.mesh));
        writeJson(out, all);
        System.err.printf(Locale.ROOT, "Wrote %d glove socket entries to %s (%d meshes without socket)%n",
                all.size(), out, missingSocket);
    }

    static Entry readMesh(UArchive a, UObjectExport exp, String pkgName, String mesh) {
        UObject obj = a.getObjectLoader().exportObject(exp);
        if (!(obj instanceof USkeletalMesh sk)) return null;

        Socket right = null;
        Socket left = null;
        for (Socket s : sk.getSockets()) {
            String alias = s.alias();
            if ("e_Hand".equalsIgnoreCase(alias)) right = s;
            else if ("e_LHand".equalsIgnoreCase(alias)) left = s;
        }
        if (right == null && left == null) return null;

        Entry e = new Entry();
        e.mesh = mesh;
        e.ukxPackage = pkgName;
        if (right != null) e.right = socketToAttach(right);
        if (left != null) e.left = socketToAttach(left);
        return e;
    }

    static Attach socketToAttach(Socket s) {
        Attach a = new Attach();
        a.bone = s.bone();
        a.alias = s.alias();
        a.origin = vec(s.origin());
        a.axisX = vec(s.x());
        a.axisY = vec(s.y());
        a.axisZ = vec(s.z());
        return a;
    }

    static double[] vec(Object v) {
        if (v == null) return new double[] {0, 0, 0};
        try {
            var cls = v.getClass();
            for (String mx : new String[] {"x", "getX"}) {
                try {
                    double x = ((Number) cls.getMethod(mx).invoke(v)).doubleValue();
                    String my = mx.equals("x") ? "y" : "getY";
                    String mz = mx.equals("x") ? "z" : "getZ";
                    double y = ((Number) cls.getMethod(my).invoke(v)).doubleValue();
                    double z = ((Number) cls.getMethod(mz).invoke(v)).doubleValue();
                    return new double[] {x, y, z};
                } catch (NoSuchMethodException ignored) {
                }
            }
        } catch (ReflectiveOperationException e) {
            throw new IllegalStateException("Vec3 components on " + v, e);
        }
        String s = v.toString();
        if (s.startsWith("(") && s.endsWith(")")) {
            String[] p = s.substring(1, s.length() - 1).split(",");
            if (p.length == 3) {
                return new double[] {
                        Double.parseDouble(p[0].trim()),
                        Double.parseDouble(p[1].trim()),
                        Double.parseDouble(p[2].trim())};
            }
        }
        throw new IllegalStateException("Cannot read Vec3 from " + v);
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

    static void writeJson(Path out, List<Entry> entries) throws Exception {
        Files.createDirectories(out.getParent());
        try (BufferedWriter w = Files.newBufferedWriter(out, StandardCharsets.UTF_8)) {
            w.write("{\n  \"schemaVersion\": 1,\n  \"unit\": \"ueuu\",\n  \"note\": ");
            w.write(jsonStr("Glove mesh e_Hand/e_LHand AttachCoords on Weapon_R_Bone (VFX anchor); weapons use skeleton socket identity"));
            w.write(",\n  \"sockets\": [\n");
            for (int i = 0; i < entries.size(); i++) {
                if (i > 0) w.write(",\n");
                writeEntry(w, entries.get(i));
            }
            w.write("\n  ]\n}\n");
        }
    }

    static void writeEntry(BufferedWriter w, Entry e) throws Exception {
        w.write("    {\n");
        w.write("      \"mesh\": " + jsonStr(e.mesh) + ",\n");
        w.write("      \"ukxPackage\": " + jsonStr(e.ukxPackage));
        if (e.right != null) {
            w.write(",\n");
            writeAttach(w, "right", e.right);
        }
        if (e.left != null) {
            w.write(",\n");
            writeAttach(w, "left", e.left);
        }
        w.write("\n    }");
    }

    static void writeAttach(BufferedWriter w, String key, Attach a) throws Exception {
        w.write("      \"" + key + "\": {\n");
        w.write("        \"alias\": " + jsonStr(a.alias) + ",\n");
        w.write("        \"bone\": " + jsonStr(a.bone) + ",\n");
        w.write("        \"origin\": " + jsonArr(a.origin) + ",\n");
        w.write("        \"axisX\": " + jsonArr(a.axisX) + ",\n");
        w.write("        \"axisY\": " + jsonArr(a.axisY) + ",\n");
        w.write("        \"axisZ\": " + jsonArr(a.axisZ) + "\n");
        w.write("      }");
    }

    static String jsonStr(String s) {
        if (s == null) return "null";
        return "\"" + s.replace("\\", "\\\\").replace("\"", "\\\"") + "\"";
    }

    static String jsonArr(double[] v) {
        return String.format(Locale.ROOT, "[%.9g, %.9g, %.9g]", v[0], v[1], v[2]);
    }

    static final class Entry {
        String mesh;
        String ukxPackage;
        Attach right;
        Attach left;
    }

    static final class Attach {
        String alias;
        String bone;
        double[] origin;
        double[] axisX;
        double[] axisY;
        double[] axisZ;
    }
}