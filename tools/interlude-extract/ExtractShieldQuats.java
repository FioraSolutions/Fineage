import com.rost.cruma.core.unreal.ClientSearchPaths;
import com.rost.cruma.core.unreal.UArchive;
import com.rost.cruma.core.unreal.UArchiveLoader;
import com.rost.cruma.core.unreal.UArchiveLoader.USearchConfig;
import com.rost.cruma.core.unreal.UObject;
import com.rost.cruma.core.unreal.UObjectExport;
import java.lang.reflect.Array;
import java.lang.reflect.Method;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;

/** Read Shield_L_Bone quaternions from Interlude MeshAnimation via Cruma (reflection for JDK 25 compile). */
public final class ExtractShieldQuats {
    static final String BONE = "Shield_L_Bone";

    public static void main(String[] args) throws Exception {
        if (args.length < 4) {
            System.err.println("Usage: ExtractShieldQuats <client-root> <package.ukx> <MeshAnimationName> <Seq1> [Seq2...]");
            System.exit(2);
        }
        Path root = Path.of(args[0]).toAbsolutePath();
        String pkg = args[1].replaceAll("(?i)\\.ukx$", "");
        String animName = args[2];
        String[] seqNames = new String[args.length - 3];
        System.arraycopy(args, 3, seqNames, 0, seqNames.length);

        var entries = ClientSearchPaths.read(root);
        if (entries == null || entries.isEmpty()) entries = ClientSearchPaths.DEFAULT;
        List<USearchConfig> configs = new ArrayList<>();
        for (var e : entries) configs.add(new USearchConfig(e.directory(), e.extension()));
        UArchiveLoader loader = new UArchiveLoader(root, configs);
        UArchive archive = ExportPackageProperties.load(loader, pkg);
        if (archive == null) {
            System.err.println("Missing package: " + pkg);
            System.exit(1);
        }

        UObjectExport exp = null;
        for (UObjectExport e : archive.getExportMap()) {
            if ("MeshAnimation".equals(e.getClassName()) && animName.equalsIgnoreCase(e.getObjectName())) {
                exp = e;
                break;
            }
        }
        if (exp == null) {
            System.err.println("No MeshAnimation " + animName + " in " + pkg);
            System.exit(1);
        }

        UObject obj = archive.getObjectLoader().exportObject(exp);
        Class<?> animClass = Class.forName("com.rost.cruma.core.unreal.UMeshAnimation");
        if (!animClass.isInstance(obj)) {
            System.err.println("Export is not UMeshAnimation: " + obj.getClass().getName());
            System.exit(1);
        }
        Object anim = obj;

        Object bones = invoke(anim, "getBones");
        int boneIdx = -1;
        int boneCount = Array.getLength(bones);
        for (int i = 0; i < boneCount; i++) {
            Object nb = Array.get(bones, i);
            String name = (String) invoke(nb, "name");
            if (BONE.equalsIgnoreCase(name)) {
                boneIdx = i;
                break;
            }
        }
        if (boneIdx < 0) {
            System.err.println("Bone " + BONE + " not in " + animName);
            System.exit(1);
        }

        System.out.printf(Locale.ROOT, "package=%s anim=%s boneIndex=%d boneCount=%d%n",
                pkg, animName, boneIdx, boneCount);

        for (String seqName : seqNames) {
            int si = (int) invoke(anim, "findSequenceIndex", seqName);
            if (si < 0) {
                System.out.println("SEQ_MISSING " + seqName);
                continue;
            }
            Object seq = Array.get(invoke(anim, "getSequences"), si);
            int frameCount = ((Number) invoke(seq, "frameCount")).intValue();
            float rate = ((Number) invoke(seq, "rate")).floatValue();

            Object motion = invoke(anim, "decodeMotion", si);
            Object tracks = invoke(motion, "tracks");
            int trackLen = Array.getLength(tracks);
            if (boneIdx >= trackLen) {
                System.out.println("SEQ " + seqName + " tracks=" + trackLen + " missing bone track");
                continue;
            }
            Object track = Array.get(tracks, boneIdx);
            int keys = ((Number) invoke(track, "quaternionKeys")).intValue();
            float[] quats = (float[]) invoke(track, "quaternions");
            float[] times = (float[]) invoke(track, "times");
            System.out.printf(Locale.ROOT, "SEQ %s frames=%d rate=%.2f quatKeys=%d%n", seqName, frameCount, rate, keys);
            for (int k = 0; k < keys; k++) {
                System.out.printf(Locale.ROOT, "  q[%d] t=%.4f %.6f %.6f %.6f %.6f%n",
                        k, k < times.length ? times[k] : Float.NaN,
                        quats[k * 4], quats[k * 4 + 1], quats[k * 4 + 2], quats[k * 4 + 3]);
            }
        }
    }

    static Object invoke(Object target, String method, Object... args) throws Exception {
        Method m = null;
        for (Method cand : target.getClass().getMethods()) {
            if (!cand.getName().equals(method)) continue;
            if (cand.getParameterCount() != args.length) continue;
            m = cand;
            break;
        }
        if (m == null) throw new NoSuchMethodException(target.getClass() + "." + method);
        return m.invoke(target, args);
    }
}