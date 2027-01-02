import io.github.l2terrain.crypto.L2Decryptor;
import net.shrimpworks.unreal.packages.Package;
import net.shrimpworks.unreal.packages.PackageReader;
import net.shrimpworks.unreal.packages.entities.ExportedObject;

import java.io.*;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.file.*;
import java.util.*;

/**
 * Extracts UE2 StaticMesh child UModel collision geometry (Polys) for meshes marked
 * hasCollisionModel in {@link ExportStaticMeshCollisionIndex}. L2 Interlude {@code FPoly}
 * layout matches {@code BrushDump} (not shrimpworks {@code Polygon} tails).
 */
public final class ExportStaticMeshCollisionModels {
    static final float UU_TO_UNITY = 1f / 52.5f;
    static final byte[] MAGIC = new byte[] { 'L', '2', 'C', 'M' };
    static final int VERSION = 1;
    static final int PF_FAKE_BACKDROP = 128;

    /** CollisionModel hull faces are often PF_NotSolid|PF_Invisible but still trace. */
    static boolean collisionModelPolySolid(int polyFlags) {
        return (polyFlags & PF_FAKE_BACKDROP) == 0;
    }

    static float[] ueToUnity(float x, float y, float z) {
        return new float[] { y * UU_TO_UNITY, z * UU_TO_UNITY, x * UU_TO_UNITY };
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

    static boolean hasCollisionChildMarker(Package pkg, int staticMeshExportOneBased) {
        for (int idx = 0; idx < pkg.objects.length; idx++) {
            ExportedObject obj = pkg.objects[idx];
            if (obj == null) continue;
            String cls = obj.classIndex.get().name().name;
            if (!"Model".equals(cls) && !"KMeshProps".equals(cls)) continue;
            if (obj.groupIndex != null && obj.groupIndex.index == staticMeshExportOneBased)
                return true;
        }
        return false;
    }

    static ExportedObject findCollisionModelExport(Package pkg, ExportedObject staticMesh, int staticMeshIdx) {
        int smOneBased = staticMeshIdx + 1;
        if (!hasCollisionChildMarker(pkg, smOneBased))
            return null;
        int outerGroup = staticMesh.groupIndex == null ? 0 : staticMesh.groupIndex.index;
        ExportedObject found = null;
        for (int idx = 0; idx < pkg.objects.length; idx++) {
            ExportedObject obj = pkg.objects[idx];
            if (obj == null) continue;
            if (!"Model".equals(obj.classIndex.get().name().name)) continue;
            int objGroup = obj.groupIndex == null ? 0 : obj.groupIndex.index;
            if (objGroup != outerGroup) continue;
            if (found != null) {
                throw new IllegalStateException("multiple Model exports for outer group " + outerGroup
                    + " in package " + staticMesh.name.name);
            }
            found = obj;
        }
        return found;
    }

    static final class L2RawReader {
        final byte[] raw;
        int pos;

        L2RawReader(byte[] raw) {
            this.raw = raw;
        }

        int compact() {
            int b0 = raw[pos++] & 0xff;
            boolean neg = (b0 & 0x80) != 0;
            int v = b0 & 0x3f;
            if ((b0 & 0x40) != 0) {
                int sh = 6;
                int b;
                do {
                    b = raw[pos++] & 0xff;
                    v |= (b & 0x7f) << sh;
                    sh += 7;
                } while ((b & 0x80) != 0 && sh < 32);
            }
            return neg ? -v : v;
        }

        int i32() {
            int v = ByteBuffer.wrap(raw, pos, 4).order(ByteOrder.LITTLE_ENDIAN).getInt();
            pos += 4;
            return v;
        }

        float f32() {
            return Float.intBitsToFloat(i32());
        }

        float[] vec() {
            return new float[] { f32(), f32(), f32() };
        }
    }

    record L2RawPoly(int polyFlags, float[][] vertices) {}

    static List<L2RawPoly> readL2Polys(byte[] raw, ExportedObject polysExp) {
        L2RawReader r = new L2RawReader(raw);
        r.pos = polysExp.pos + 1;
        int num = r.i32();
        r.i32(); // max
        var list = new ArrayList<L2RawPoly>(num);
        for (int i = 0; i < num; i++) {
            int nv = r.compact();
            r.vec(); // base
            r.vec(); // normal
            r.vec(); // textureU
            r.vec(); // textureV
            float[][] vs = new float[nv][];
            for (int k = 0; k < nv; k++)
                vs[k] = r.vec();
            int pf = r.i32();
            r.compact(); // actor
            r.compact(); // texture
            r.compact(); // item name
            r.compact(); // link
            r.compact(); // brush poly
            r.f32(); // LightMapScale
            r.i32();
            list.add(new L2RawPoly(pf, vs));
        }
        return list;
    }

    static void triangulateRawPoly(List<float[]> unityVerts, List<Integer> indices, L2RawPoly poly) {
        if (!collisionModelPolySolid(poly.polyFlags)) return;
        float[][] vs = poly.vertices;
        if (vs == null || vs.length < 3) return;
        int i0 = unityVerts.size();
        for (float[] v : vs)
            unityVerts.add(ueToUnity(v[0], v[1], v[2]));
        for (int i = 1; i < vs.length - 1; i++) {
            indices.add(i0);
            indices.add(i0 + i);
            indices.add(i0 + i + 1);
        }
    }

    static byte[] encodeMesh(List<float[]> unityVerts, List<Integer> indices) {
        ByteBuffer buf = ByteBuffer.allocate(16 + unityVerts.size() * 12 + indices.size() * 4);
        buf.order(ByteOrder.LITTLE_ENDIAN);
        buf.put(MAGIC);
        buf.putInt(VERSION);
        buf.putInt(unityVerts.size());
        buf.putInt(indices.size());
        for (float[] v : unityVerts) {
            buf.putFloat(v[0]);
            buf.putFloat(v[1]);
            buf.putFloat(v[2]);
        }
        for (int i : indices)
            buf.putInt(i);
        return buf.array();
    }

  /** L2 ships collision BSP Polys grouped with the mesh outer package (see {@code BrushDump} FPoly). */
    static ExportedObject findPolysForOuterGroup(Package pkg, int outerGroup, String meshFullRef) {
        ExportedObject found = null;
        for (int idx = 0; idx < pkg.objects.length; idx++) {
            ExportedObject obj = pkg.objects[idx];
            if (obj == null) continue;
            if (!"Polys".equals(obj.classIndex.get().name().name)) continue;
            int g = obj.groupIndex == null ? 0 : obj.groupIndex.index;
            if (g != outerGroup) continue;
            if (found != null) {
                throw new IllegalStateException("multiple Polys exports for outer group " + outerGroup
                    + " on collision mesh " + meshFullRef);
            }
            found = obj;
        }
        return found;
    }

    static Path outPath(Path outRoot, String fullRef) {
        return outRoot.resolve(fullRef.replace('.', '/') + ".l2cm");
    }

    public static void main(String[] args) throws Exception {
        if (args.length < 3) {
            System.err.println("Usage: ExportStaticMeshCollisionModels <StaticMeshesDir> <outMetaDir> <collision-index.tsv>");
            System.exit(2);
        }
        Path smDir = Path.of(args[0]);
        Path outRoot = Path.of(args[1]);
        Path indexPath = Path.of(args[2]);
        if (!Files.isRegularFile(indexPath)) {
            System.err.println("Missing collision index: " + indexPath);
            System.exit(2);
        }
        Files.createDirectories(outRoot);
        Set<String> expected = loadExpectedFromTsv(indexPath);

        int errors = 0;
        int written = 0;

        try (var stream = Files.list(smDir)) {
            for (Path usx : stream.filter(p -> p.getFileName().toString().toLowerCase().endsWith(".usx")).sorted().toList()) {
                String pkgName = usx.getFileName().toString();
                pkgName = pkgName.substring(0, pkgName.length() - 4);
                Path tmp = Files.createTempFile("usx_cm_", ".tmp");
                try {
                    L2Decryptor.decryptFile(usx, tmp);
                    byte[] raw = Files.readAllBytes(tmp);
                    try (Package pkg = new Package(new PackageReader(tmp))) {
                        for (int idx = 0; idx < pkg.objects.length; idx++) {
                            ExportedObject exp = pkg.objects[idx];
                            if (exp == null) continue;
                            if (!"StaticMesh".equals(exp.classIndex.get().name().name)) continue;
                            String fullRef = buildFullRef(pkg, pkgName, exp);
                            if (!expected.contains(fullRef.toLowerCase(Locale.ROOT)))
                                continue;

                            ExportedObject modelExp = findCollisionModelExport(pkg, exp, idx);
                            if (modelExp == null) {
                                System.err.printf(
                                    "ERROR %s: hasCollisionModel in index but no UModel for outer group %d%n",
                                    fullRef, exp.groupIndex == null ? 0 : exp.groupIndex.index);
                                errors++;
                                continue;
                            }
                            int outerGroup = exp.groupIndex == null ? 0 : exp.groupIndex.index;
                            ExportedObject polysExp = findPolysForOuterGroup(pkg, outerGroup, fullRef);
                            if (polysExp == null) {
                                System.err.printf("ERROR %s: no Polys export in outer group %d (Model %s)%n",
                                    fullRef, outerGroup, modelExp.name.name);
                                errors++;
                                continue;
                            }
                            var unityVerts = new ArrayList<float[]>();
                            var indices = new ArrayList<Integer>();
                            for (L2RawPoly poly : readL2Polys(raw, polysExp))
                                triangulateRawPoly(unityVerts, indices, poly);
                            if (unityVerts.isEmpty() || indices.isEmpty()) {
                                System.err.printf("ERROR %s: collision Model has no solid triangles%n", fullRef);
                                errors++;
                                continue;
                            }
                            Path dest = outPath(outRoot, fullRef);
                            Files.createDirectories(dest.getParent());
                            Files.write(dest, encodeMesh(unityVerts, indices));
                            written++;
                            System.out.println("Wrote " + dest + " (" + unityVerts.size() + " verts, "
                                + (indices.size() / 3) + " tris)");
                        }
                    }
                } catch (Exception e) {
                    errors++;
                    System.err.printf("ERROR opening %s: %s%n", pkgName, e);
                } finally {
                    Files.deleteIfExists(tmp);
                }
            }
        }

        for (String ref : expected) {
            Path p = outPath(outRoot, ref);
            if (!Files.isRegularFile(p)) {
                System.err.printf("ERROR missing collision model blob for indexed mesh: %s (expected %s)%n", ref, p);
                errors++;
            }
        }

        if (errors > 0) {
            System.err.printf("FAILED: %d errors, %d written%n", errors, written);
            System.exit(1);
        }
        System.out.printf("Exported %d collision models to %s%n", written, outRoot);
    }

    static Set<String> loadExpectedFromTsv(Path indexPath) throws IOException {
        Set<String> refs = new HashSet<>();
        for (String line : Files.readAllLines(indexPath)) {
            if (line.isBlank() || line.startsWith("fullRef")) continue;
            String[] cols = line.split("\t", -1);
            if (cols.length >= 7 && "1".equals(cols[6]))
                refs.add(cols[0].toLowerCase(Locale.ROOT));
        }
        return refs;
    }
}