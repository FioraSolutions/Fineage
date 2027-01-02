// Dumps the COMPILED level BSP of an Interlude map (.unr) as UnrealEd-style T3D
// "Begin Actor Class=Brush" blocks that L2T3DBrushParser.ParseBrushInfo /
// L2BrushBuilder understand (#2333).
//
// Why this exists next to BrushDump.java:
//   BrushDump exports the raw AUTHORED brush list (each brush's own polygons).
//   That list is not what the original client renders: the map ships the level
//   BSP that UnrealEd compiled at build time (ULevel::Model, "Model500" on
//   20_18, "Model30" on 18_14), where every polygon is already the final CSG
//   boundary — including the cavity surfaces that CSG_Subtract brushes produce
//   inside additive solids (hall floors, corridor ramps, doorway reveals).
//   The authored brush polygons of a subtract brush never appear in Fineage's
//   mesh (L2BrushBuilder.Helpers.cs skips CSG_Subtract), and the cooked .unr
//   carries no Level.Brushes array, so the sequential CSG cannot be replayed in
//   the right order from the dump. The compiled model is the exact result and
//   the only lossless source.
//
// Model (level) layout, version 123 / licensee 23 (same reader as BrushDump):
//   props  Bound(25) Sphere(16) Vectors(compact+12*N) Points(compact+12*N)
//   Nodes(compact; FNode) Surfaces(compact; FSurface) Verts(compact; FVert)
//   NumSharedSides(4) Zones(4 + zone*...) Polys(compact object ref)
//   FSurface (L2): Texture(c) PolyFlags(4) pBase(c) Normal(c) TextureU(c)
//   TextureV(c) BrushPoly(c) Actor(c) Plane(16) ?(4) ?(4)
//
// Every surface is attributed to the ABrush actor that produced it; surfaces of
// one actor become one CSG_Add brush actor, in first-appearance order, with
// pBase as the world polygon Origin and the surface's own texture axes, so the
// texture projection is the original's. The emitted actor inherits the authored
// brush's PolyFlags so the existing renderability rules still decide what ships.
//
// Run: java -cp L2TerrainExtractor-all.jar LevelBspDump.java <map.unr> <out.t3d>
import io.github.l2terrain.crypto.L2Decryptor;
import net.shrimpworks.unreal.packages.PackageReader;
import net.shrimpworks.unreal.packages.entities.*;
import net.shrimpworks.unreal.packages.entities.objects.geometry.Bound;
import net.shrimpworks.unreal.packages.entities.objects.geometry.Node;
import net.shrimpworks.unreal.packages.entities.objects.geometry.Sphere;
import net.shrimpworks.unreal.packages.entities.objects.geometry.Surface;
import net.shrimpworks.unreal.packages.entities.objects.geometry.Vert;
import net.shrimpworks.unreal.packages.entities.objects.geometry.Vector;
import net.shrimpworks.unreal.packages.entities.properties.*;
import java.lang.reflect.*;
import java.nio.file.*;
import java.util.*;

public class LevelBspDump {
    static class geoVec extends Vector { geoVec(PackageReader r) { super(r); } }

    static String fullName(net.shrimpworks.unreal.packages.Package p, ObjectReference ref) {
        if (ref == null || ref.index == 0) return null;
        try {
            Named n = ref.get();
            List<String> parts = new ArrayList<>(); parts.add(n.name().name);
            if (n instanceof Import im) {
                ObjectReference o = im.packageIndex; int guard = 0;
                while (o != null && o.index != 0 && guard++ < 6) {
                    Named on = o.get(); parts.add(0, on.name().name);
                    if (on instanceof Import oi) o = oi.packageIndex; else break;
                }
            }
            return String.join(".", parts);
        } catch (Exception e) {
            throw new IllegalStateException("[LevelBsp] cannot resolve object ref index " + ref.index, e);
        }
    }

    static String vec3(float[] v) { return String.format(Locale.ROOT, "%+013.6f,%+013.6f,%+013.6f", v[0], v[1], v[2]); }

    public static void main(String[] a) throws Exception {
        if (a.length < 2) {
            System.err.println("usage: LevelBspDump <map.unr> <out.t3d>");
            System.exit(2);
        }
        Path tmp = Files.createTempFile("l2level_", ".u");
        StringBuilder out = new StringBuilder();
        int actors = 0, polys = 0, skippedActors = 0;
        try {
            L2Decryptor.decryptFile(Path.of(a[0]), tmp);
            try (var p = new net.shrimpworks.unreal.packages.Package(new PackageReader(tmp))) {
                Field rf = net.shrimpworks.unreal.packages.Package.class.getDeclaredField("reader");
                rf.setAccessible(true);
                PackageReader reader = (PackageReader) rf.get(p);
                Method readProps = net.shrimpworks.unreal.packages.Package.class.getDeclaredMethod("readProperties");
                readProps.setAccessible(true);

                // Authored brush actors: their names map onto the compiled surfaces'
                // actor references, and their PolyFlags carry the brush-level render flags.
                Map<String, Integer> brushFlags = new LinkedHashMap<>();
                Set<String> brushModels = new HashSet<>();
                for (ExportedObject e : p.objects) {
                    if (e == null || e.classIndex.index == 0) continue;
                    if (!"Brush".equals(e.classIndex.get().name().name)) continue;
                    int flags = 0;
                    for (Property pr : p.object(e).properties) {
                        if (pr.name.name.equals("PolyFlags") && pr instanceof IntegerProperty ip) flags = ip.value;
                        else if (pr.name.name.equals("Brush") && pr instanceof ObjectProperty op) {
                            brushModels.add(op.value.get().name().name);
                        }
                    }
                    brushFlags.put(e.name.name, flags);
                }

                ExportedObject levelExport = null;
                ExportedObject model = null;
                for (ExportedObject e : p.objects) {
                    if (e == null || e.classIndex.index == 0) continue;
                    if (!"Level".equals(e.classIndex.get().name().name)) continue;
                    if (levelExport != null)
                        throw new IllegalStateException("[LevelBsp] " + a[0] + " has multiple Level exports");
                    levelExport = e;
                    for (Property pr : p.object(e).properties) {
                        if (!"Model".equals(pr.name.name) || !(pr instanceof ObjectProperty op))
                            continue;
                        if (model != null)
                            throw new IllegalStateException("[LevelBsp] " + a[0] + " Level export has multiple Model properties");
                        model = (ExportedObject) op.value.get();
                    }
                }
                if (levelExport == null)
                    throw new IllegalStateException("[LevelBsp] " + a[0] + " has no Level export; cannot read ULevel.Model");
                LinkedHashSet<ExportedObject> modelCandidates = new LinkedHashSet<>();
                if (model != null) modelCandidates.add(model);
                modelCandidates.add(readLevelModelFromBinary(p, reader, readProps, levelExport));
                modelCandidates.addAll(nonBrushModels(p, brushModels));
                modelCandidates.remove(null);

                IllegalStateException lastFail = null;
                for (ExportedObject candidate : modelCandidates) {
                    if (brushModels.contains(candidate.name.name)) continue;
                    try {
                        int[] stats = dumpCompiledModel(p, reader, readProps, candidate, brushFlags, out, a[0]);
                        actors = stats[0];
                        polys = stats[1];
                        skippedActors = stats[2];
                        if (modelCandidates.size() > 1 && model == null)
                            System.err.println("WARN [LevelBsp] " + a[0] + " resolved compiled UModel "
                                + candidate.name.name + " (export size " + candidate.size + ")");
                        lastFail = null;
                        break;
                    } catch (RuntimeException ex) {
                        lastFail = ex instanceof IllegalStateException ise ? ise
                                : new IllegalStateException("[LevelBsp] " + candidate.name.name + ": " + ex.getMessage(), ex);
                        System.err.println("WARN [LevelBsp] " + a[0] + " UModel " + candidate.name.name + " rejected: "
                            + ex.getMessage());
                        out.setLength(0);
                    }
                }
                if (lastFail != null) {
                    System.err.println("ERROR [LevelBsp] " + a[0]
                        + " no UModel in the map produced dumpable compiled BSP; writing empty "
                        + a[1] + ". Authored brushes remain in brushes.t3d. Last error: "
                        + lastFail.getMessage());
                }
            }
        } finally {
            Files.deleteIfExists(tmp);
        }
        Files.writeString(Path.of(a[1]), out.toString());
        System.out.println("LevelBsp: " + actors + " actors (" + polys + " polys), skipped " + skippedActors + " -> " + a[1]);
    }

    static float[] vecOf(geoVec[] arr, int i) {
        if (i < 0 || i >= arr.length)
            throw new IllegalStateException("[LevelBsp] vector index " + i + " out of range (count " + arr.length + ")");
        return new float[] { arr[i].x, arr[i].y, arr[i].z };
    }

    static float[] vecOf(Vector[] arr, int i) {
        if (i < 0 || i >= arr.length)
            throw new IllegalStateException("[LevelBsp] vector index " + i + " out of range (count " + arr.length + ")");
        return new float[] { arr[i].x, arr[i].y, arr[i].z };
    }

    static float[] sub(float[] v, float[] o) { return new float[] { v[0] - o[0], v[1] - o[1], v[2] - o[2] }; }

    /** Read ULevel.Model from the export serial when it is not a tagged property (cooked maps). */
    static ExportedObject readLevelModelFromBinary(net.shrimpworks.unreal.packages.Package p, PackageReader reader,
                                                   Method readProps, ExportedObject levelExport) {
        try {
            reader.moveTo(levelExport.pos);
            readProps.invoke(p);
            int dbNum1 = reader.readInt();
            reader.readInt();
            for (int i = 0; i < dbNum1; i++) reader.readIndex();
            int dbNum2 = reader.readInt();
            reader.readInt();
            for (int i = 0; i < dbNum2; i++) reader.readIndex();
            reader.readString();
            reader.readString();
            reader.readString();
            reader.readString();
            int opCount = reader.readIndex();
            for (int i = 0; i < opCount; i++) reader.readString();
            reader.readInt();
            reader.readInt();
            int modelRef = reader.readIndex();
            if (modelRef == 0) return null;
            Named mn = new ObjectReference(p, modelRef).get();
            return mn instanceof ExportedObject eo ? eo : null;
        } catch (ReflectiveOperationException | RuntimeException ex) {
            return null;
        }
    }

    static List<ExportedObject> nonBrushModels(net.shrimpworks.unreal.packages.Package p, Set<String> brushModels) {
        List<ExportedObject> list = new ArrayList<>();
        for (ExportedObject e : p.objects) {
            if (e == null || e.classIndex.index == 0) continue;
            if (!"Model".equals(e.classIndex.get().name().name)) continue;
            if (brushModels.contains(e.name.name)) continue;
            list.add(e);
        }
        list.sort((a, b) -> Integer.compare(b.size, a.size));
        return list;
    }

    /** @return {actorsWritten, polyCount, skippedActorGroups} */
    static int[] dumpCompiledModel(net.shrimpworks.unreal.packages.Package p, PackageReader reader, Method readProps,
                                   ExportedObject model, Map<String, Integer> brushFlags, StringBuilder out,
                                   String mapPath) throws Exception {
        reader.moveTo(model.pos);
        readProps.invoke(p);
        new Bound(reader);
        new Sphere(reader);
        int vectorCount = reader.readIndex();
        if (vectorCount < 0 || vectorCount > 5_000_000)
            throw new IllegalStateException("vector count " + vectorCount);
        geoVec[] vectors = new geoVec[vectorCount];
        for (int i = 0; i < vectorCount; i++) vectors[i] = new geoVec(reader);
        int pointCount = reader.readIndex();
        if (pointCount < 0 || pointCount > 5_000_000)
            throw new IllegalStateException("point count " + pointCount);
        geoVec[] points = new geoVec[pointCount];
        for (int i = 0; i < pointCount; i++) points[i] = new geoVec(reader);
        int nodeCount = reader.readIndex();
        if (nodeCount < 0 || nodeCount > 5_000_000)
            throw new IllegalStateException("node count " + nodeCount);
        Node[] nodes = new Node[nodeCount];
        for (int i = 0; i < nodeCount; i++) nodes[i] = Node.readL2(reader);
        int surfCount = reader.readIndex();
        if (surfCount < 0 || surfCount > 5_000_000)
            throw new IllegalStateException("surface count " + surfCount);
        Surface[] surfs = new Surface[surfCount];
        for (int i = 0; i < surfCount; i++) surfs[i] = Surface.readL2(p, reader);
        int vertCount = reader.readIndex();
        if (vertCount < 0 || vertCount > 20_000_000)
            throw new IllegalStateException("vert count " + vertCount);
        Vert[] verts = new Vert[vertCount];
        for (int i = 0; i < vertCount; i++) verts[i] = new Vert(reader);

        LinkedHashMap<String, List<int[]>> byActor = new LinkedHashMap<>();
        for (int n = 0; n < nodeCount; n++) {
            Node node = nodes[n];
            if (node.numVertices < 3 || node.surf < 0 || node.surf >= surfCount) continue;
            String actor;
            try {
                actor = surfs[node.surf].actor == null || surfs[node.surf].actor.index == 0
                        ? "<world>" : surfs[node.surf].actor.get().name().name;
            } catch (Exception ex) {
                System.err.println("WARN [LevelBsp] " + mapPath + " surface " + node.surf
                    + " actor index unreadable in " + model.name.name + "; grouping as <world>");
                actor = "<world>";
            }
            byActor.computeIfAbsent(actor, k -> new ArrayList<>()).add(new int[] { n });
        }

        System.err.println("model " + model.name.name + " nodes=" + nodeCount + " surfaces=" + surfCount
            + " actors=" + byActor.size());

        int actors = 0, polys = 0, skippedActors = 0;
        for (var entry : byActor.entrySet()) {
            String actor = entry.getKey();
            List<int[]> list = entry.getValue();
            float[] first = null;
            StringBuilder sb = new StringBuilder();
            int emitted = 0;
            for (int[] item : list) {
                Node node = nodes[item[0]];
                Surface s = surfs[node.surf];
                String tex = fullName(p, s.texture);
                if (tex == null) {
                    System.err.println("WARN [LevelBsp] " + mapPath + " surface " + node.surf + " of actor " + actor
                        + " in " + model.name.name + " has no texture; skipping polygon");
                    continue;
                }
                float[] pBase;
                float[] nrm;
                float[] tu;
                float[] tv;
                float[][] vs;
                try {
                    pBase = vecOf(points, s.pBase);
                    nrm = vecOf(vectors, s.normal);
                    tu = vecOf(vectors, s.textureU);
                    tv = vecOf(vectors, s.textureV);
                    vs = new float[node.numVertices][];
                    for (int k = 0; k < node.numVertices; k++) {
                        int pi = verts[node.vertPool + k].vertex;
                        if (pi < 0 || pi >= pointCount)
                            throw new IllegalStateException("node " + item[0] + " vertex index " + pi);
                        vs[k] = vecOf(points, pi);
                    }
                } catch (IllegalStateException badIdx) {
                    System.err.println("WARN [LevelBsp] " + mapPath + " node " + item[0] + " in " + model.name.name
                        + " has invalid geometry index; skipping polygon");
                    continue;
                }
                if (first == null) first = vs[0];
                sb.append("          Begin Polygon Texture=").append(tex).append(" Flags=").append(s.polyFlags).append("\n");
                sb.append("             Origin   ").append(vec3(sub(pBase, first))).append("\n");
                sb.append("             Normal   ").append(vec3(nrm)).append("\n");
                sb.append("             TextureU ").append(vec3(tu)).append("\n");
                sb.append("             TextureV ").append(vec3(tv)).append("\n");
                for (float[] v : vs) sb.append("             Vertex   ").append(vec3(sub(v, first))).append("\n");
                sb.append("          End Polygon\n");
                emitted++;
            }
            if (first == null || emitted == 0) {
                skippedActors++;
                continue;
            }
            if (first[0] == 0f && first[1] == 0f && first[2] == 0f)
                throw new IllegalStateException("actor " + actor + " first compiled vertex is the world origin");
            Integer flags = brushFlags.get(actor);
            out.append("Begin Actor Class=Brush Name=").append(actor).append("\n");
            out.append("    CsgOper=CSG_Add\n");
            if (flags != null && flags != 0) out.append("    PolyFlags=").append(flags).append("\n");
            out.append(String.format(Locale.ROOT, "    Location=(X=%f,Y=%f,Z=%f)\n", first[0], first[1], first[2]));
            out.append("    Begin Brush Name=").append(model.name.name).append('_').append(actor).append("\n");
            out.append("       Begin PolyList\n").append(sb).append("       End PolyList\n    End Brush\n");
            out.append("    PrePivot=(X=0.000000,Y=0.000000,Z=0.000000)\n");
            out.append("End Actor\n");
            actors++;
            polys += emitted;
        }
        if (nodeCount > 0 && polys == 0)
            throw new IllegalStateException("no polygons emitted from " + nodeCount + " nodes");
        return new int[] { actors, polys, skippedActors };
    }
}
