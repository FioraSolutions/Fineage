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
                if (model == null)
                    model = readLevelModelFromBinary(p, reader, readProps, levelExport, a[0]);
                if (model == null)
                    throw new IllegalStateException("[LevelBsp] " + a[0] + " Level export has no Model reference");
                if (brushModels.contains(model.name.name))
                    throw new IllegalStateException("[LevelBsp] " + a[0] + " Level.Model points at brush model "
                        + model.name.name + " instead of the compiled level BSP");

                reader.moveTo(model.pos);
                readProps.invoke(p);
                new Bound(reader); new Sphere(reader);
                int vectorCount = reader.readIndex();
                geoVec[] vectors = new geoVec[vectorCount];
                for (int i = 0; i < vectorCount; i++) vectors[i] = new geoVec(reader);
                int pointCount = reader.readIndex();
                geoVec[] points = new geoVec[pointCount];
                for (int i = 0; i < pointCount; i++) points[i] = new geoVec(reader);
                int nodeCount = reader.readIndex();
                Node[] nodes = new Node[nodeCount];
                for (int i = 0; i < nodeCount; i++) nodes[i] = Node.readL2(reader);
                int surfCount = reader.readIndex();
                Surface[] surfs = new Surface[surfCount];
                for (int i = 0; i < surfCount; i++) surfs[i] = Surface.readL2(p, reader);
                int vertCount = reader.readIndex();
                Vert[] verts = new Vert[vertCount];
                for (int i = 0; i < vertCount; i++) verts[i] = new Vert(reader);
                // Nothing after Verts is used: NumSharedSides / Zones / Polys are editor-side data of
                // the level model, and the zone list is exactly where L2 maps disagree (18_15's level
                // model under-runs it). Reading them would reject a map whose boundary is intact.

                // Group node polygons by the actor that produced the surface, in first-appearance order.
                LinkedHashMap<String, List<int[]>> byActor = new LinkedHashMap<>();
                for (int n = 0; n < nodeCount; n++) {
                    Node node = nodes[n];
                    if (node.numVertices < 3 || node.surf < 0 || node.surf >= surfCount) continue;
                    String actor;
                    try { actor = surfs[node.surf].actor == null || surfs[node.surf].actor.index == 0
                            ? "<world>" : surfs[node.surf].actor.get().name().name; }
                    catch (Exception ex) { throw new IllegalStateException("[LevelBsp] surface " + node.surf + " actor unreadable", ex); }
                    byActor.computeIfAbsent(actor, k -> new ArrayList<>()).add(new int[] { n });
                }

                System.err.println("model " + model.name.name + " nodes=" + nodeCount + " surfaces=" + surfCount
                    + " actors=" + byActor.size());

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
                        if (tex == null)
                            throw new IllegalStateException("[LevelBsp] surface " + node.surf + " of actor " + actor + " has no texture");
                        float[] pBase = vecOf(points, s.pBase);
                        float[] nrm = vecOf(vectors, s.normal);
                        float[] tu = vecOf(vectors, s.textureU);
                        float[] tv = vecOf(vectors, s.textureV);
                        float[][] vs = new float[node.numVertices][];
                        for (int k = 0; k < node.numVertices; k++) {
                            int pi = verts[node.vertPool + k].vertex;
                            if (pi < 0 || pi >= pointCount)
                                throw new IllegalStateException("[LevelBsp] node " + item[0] + " vertex index " + pi + " out of range");
                            vs[k] = vecOf(points, pi);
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
                    if (first == null || emitted == 0) { skippedActors++; continue; }
                    if (first[0] == 0f && first[1] == 0f && first[2] == 0f) {
                        // The builder keys every emitted face off Location; a group whose
                        // first vertex is the world origin cannot be placed from the dump.
                        throw new IllegalStateException("[LevelBsp] actor " + actor
                            + " first compiled vertex is the world origin; the dump cannot place it");
                    }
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
            }
        } finally {
            Files.deleteIfExists(tmp);
        }
        Files.writeString(Path.of(a[1]), out.toString());
        System.out.println("LevelBsp: " + actors + " actors (" + polys + " polys), skipped " + skippedActors + " -> " + a[1]);
        if (polys == 0)
            throw new IllegalStateException("[LevelBsp] " + a[0] + " produced no compiled BSP polygons");
    }

    /**
     * ULevel.Model follows properties when it is not a tagged ObjectProperty: either the standard
     * UE2 body (two TTransArray actor lists + FURL) or, on early shipped outdoor tiles, a single
     * actor list when the export serial is too small for the second array.
     */
    static ExportedObject readLevelModelFromBinary(net.shrimpworks.unreal.packages.Package p, PackageReader reader,
                                                   Method readProps, ExportedObject levelExport, String mapPath) {
        try {
            return readLevelModelBody(p, reader, readProps, levelExport, false);
        } catch (RuntimeException twoArrayFail) {
            try {
                return readLevelModelBody(p, reader, readProps, levelExport, true);
            } catch (RuntimeException singleFail) {
                throw new IllegalStateException("[LevelBsp] " + mapPath + " could not read ULevel.Model from Level export "
                    + levelExport.name.name + " (size " + levelExport.size + "): two-array: " + twoArrayFail.getMessage()
                    + "; single-array: " + singleFail.getMessage(), singleFail);
            }
        }
    }

    static ExportedObject readLevelModelBody(net.shrimpworks.unreal.packages.Package p, PackageReader reader,
                                             Method readProps, ExportedObject levelExport, boolean singleActorArray) {
        int exportEnd = levelExport.pos + levelExport.size;
        reader.moveTo(levelExport.pos);
        try {
            readProps.invoke(p);
        } catch (ReflectiveOperationException ex) {
            throw new IllegalStateException("cannot read Level export properties", ex);
        }
        int dbNum1 = reader.readInt();
        reader.readInt();
        for (int i = 0; i < dbNum1; i++) reader.readIndex();
        if (!singleActorArray) {
            int dbNum2 = reader.readInt();
            reader.readInt();
            for (int i = 0; i < dbNum2; i++) reader.readIndex();
        }
        reader.readString();
        reader.readString();
        reader.readString();
        reader.readString();
        int opCount = reader.readIndex();
        for (int i = 0; i < opCount; i++) reader.readString();
        reader.readInt();
        reader.readInt();
        int modelRef = reader.readIndex();
        if (reader.currentPosition() > exportEnd)
            throw new IllegalStateException("read past Level export end at offset " + reader.currentPosition());
        if (modelRef == 0) return null;
        Named mn = new ObjectReference(p, modelRef).get();
        if (!(mn instanceof ExportedObject eo))
            throw new IllegalStateException("Level.Model index " + modelRef + " is not an export (" + mn + ")");
        return eo;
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
}
