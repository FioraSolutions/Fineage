import com.rost.cruma.core.unreal.*;
import java.io.*;
import java.nio.file.*;
import java.util.*;

/**
 * Lossless dump of H5 LineageSkillEffect.u L2SkillEffect classes (l2_*_skill): every L2EffectEmitter of every phase
 * with every serialized property exactly as stored (a property absent from the object is absent from the dump;
 * class defaults are not filled in). Usage:
 * effect_super is the superclass of EffectClass in the H5 LineageEffect.u next to it (NSkillProjectile marks a flying
 * projectile; empty when the emitter has no EffectClass or the class is not in that package).
 *   java -cp <cruma.jar> DumpH5SkillEffectPlacement.java <client root with system/LineageSkillEffect.u and LineageEffect.u> <out.tsv>
 * Needs a JDK that loads the Cruma classes (Java 27 at the time of writing).
 */
public class DumpH5SkillEffectPlacement {
  static final String[] PHASES = {"CastingAction", "ChannelingAction", "PreshotAction", "ShotAction", "ExplosionAction", "UnionTargetAction"};
  static final String[] PHASE_NAMES = {"casting", "channeling", "preshot", "shot", "explosion", "union_target"};

  static String val(UArchive ar, UProperty p) {
    String t = p.getType().name();
    switch (t) {
      case "Byte": return Integer.toString(p.getUInt8Value());
      case "Int": return Integer.toString(p.getInt32Value());
      case "Float": return Float.toString(p.getFloatValue());
      case "Bool": return p.isTrue() ? "1" : "0";
      case "Object": {
        int i = p.getIndexValue();
        if (i > 0) return ar.getExportMap().get(i - 1).getObjectName();
        if (i < 0) return importName(ar, -i - 1);
        return "";
      }
      case "Name": return ar.resolveName(p.getIndexValue());
      case "Struct": {
        var r = p.getRotatorValue();
        if (r != null) return "(pitch=" + r.pitch() + ",yaw=" + r.yaw() + ",roll=" + r.roll() + ")";
        var v = p.getVectorValue();
        if (v != null) return "(" + v.getX() + "," + v.getY() + "," + v.getZ() + ")";
        return "struct:" + p.getStructName();
      }
      case "String": case "Str": return p.getStringValue();
      default: throw new IllegalStateException("undecoded property " + p.getName() + " type " + t);
    }
  }

  static String importName(UArchive ar, int i) {
    Object m = ar.getImportMap().get(i);
    try { return (String) m.getClass().getMethod("getObjectName").invoke(m); }
    catch (Throwable e) { throw new IllegalStateException("import name " + i, e); }
  }

  static List<UProperty> props(UArchive ar, UObjectExport e) {
    ar.setPosition(e.getSerialOffset());
    ar.setObjectEnd(e.getSerialOffset() + e.getSerialSize());
    return ar.getPropertyExtractor().extractProperties();
  }

  static String vecPart(UProperty p, int axis) {
    var v = p.getVectorValue();
    if (v == null) throw new IllegalStateException("offset is not a vector");
    float f = axis == 0 ? v.getX() : axis == 1 ? v.getY() : v.getZ();
    return Float.toString(f);
  }

  public static void main(String[] a) throws Exception {
    var loader = new UArchiveLoader(Path.of(a[0]).toAbsolutePath(), List.of(new UArchiveLoader.USearchConfig("system", "u")));
    UArchive ar = loader.loadArchiveIfPresent("LineageSkillEffect");
    if (ar == null) throw new IllegalStateException("LineageSkillEffect.u not found under " + a[0] + "/system");
    var ex = ar.getExportMap();
    List<UObjectExport> classes = new ArrayList<>();
    for (UObjectExport e : ex) if ("L2SkillEffect".equals(e.getSuperName())) classes.add(e);
    classes.sort(Comparator.comparing(UObjectExport::getObjectName));

    UArchive fx = loader.loadArchiveIfPresent("LineageEffect");
    if (fx == null) throw new IllegalStateException("LineageEffect.u not found under " + a[0] + "/system");
    Map<String, String> supers = new HashMap<>();
    for (UObjectExport e : fx.getExportMap())
      if (e.getClassName().equals("None") && e.getPackageIndex() == 0) supers.put(e.getObjectName().toLowerCase(), e.getSuperName());

    PrintWriter w = new PrintWriter(new OutputStreamWriter(new FileOutputStream(a[1]), "UTF-8"));
    w.println(String.join("\t", "class", "skill_id", "flying_time", "phase", "action_index", "emitter_export",
        "effect_class", "attach_on", "attach_bone_name", "b_spawn_on_target", "b_on_multi_target",
        "b_relative_to_cylinder", "offset_x", "offset_y", "offset_z", "scale_size", "spawn_delay", "b_absolute",
        "etc_effect", "etc_effect_info", "b_change_hand", "effect_super", "serialized_props"));
    int emitters = 0;
    for (UObjectExport c : classes) {
      String sid = "", ft = "";
      Map<String, int[]> acts = new HashMap<>();
      for (UProperty p : ClassDefaults.findAll(ar, c.getObjectName())) {
        if (p.getName().equals("SkillID")) sid = Integer.toString(p.getInt32Value());
        else if (p.getName().equals("FlyingTime")) ft = Float.toString(p.getFloatValue());
        else if (Arrays.asList(PHASES).contains(p.getName())) {
          int[] arr = p.getObjectArray();
          acts.put(p.getName(), arr == null ? new int[0] : arr);
        }
      }
      boolean any = false;
      for (int pi = 0; pi < PHASES.length; pi++) {
        int[] arr = acts.get(PHASES[pi]);
        if (arr == null) continue;
        int k = 0;
        for (int idx : arr) {
          if (idx == 0) continue; // empty fixed-array slot
          if (idx < 0) throw new IllegalStateException(c.getObjectName() + " " + PHASES[pi] + " references import " + idx);
          UObjectExport em = ex.get(idx - 1);
          if (!"L2EffectEmitter".equals(em.getClassName()))
            throw new IllegalStateException(c.getObjectName() + " " + PHASES[pi] + " references " + em.getClassName());
          String effect = "";
          Map<String, UProperty> byName = new LinkedHashMap<>();
          StringBuilder ser = new StringBuilder();
          for (UProperty q : props(ar, em)) {
            if (q.getName().equals("EffectClass")) effect = val(ar, q);
            byName.put(q.getName(), q);
            if (ser.length() > 0) ser.append(';');
            ser.append(q.getName()).append('=').append(val(ar, q));
          }
          String ox = "", oy = "", oz = "";
          if (byName.containsKey("offset")) {
            ox = vecPart(byName.get("offset"), 0); oy = vecPart(byName.get("offset"), 1); oz = vecPart(byName.get("offset"), 2);
          }
          w.println(String.join("\t", c.getObjectName(), sid, ft, PHASE_NAMES[pi], Integer.toString(k), Integer.toString(idx),
              sval(ar, byName, "EffectClass"), sval(ar, byName, "AttachOn"), sval(ar, byName, "AttachBoneName"),
              sval(ar, byName, "bSpawnOnTarget"), sval(ar, byName, "bOnMultiTarget"), sval(ar, byName, "bRelativeToCylinder"),
              ox, oy, oz, sval(ar, byName, "ScaleSize"), sval(ar, byName, "SpawnDelay"), sval(ar, byName, "bAbsolute"),
              sval(ar, byName, "EtcEffect"), sval(ar, byName, "EtcEffectInfo"), sval(ar, byName, "bChangeHand"),
              effect.isEmpty() ? "" : supers.getOrDefault(effect.toLowerCase(), ""), ser.toString()));
          any = true;
          emitters++;
          k++;
        }
      }
      if (!any) w.println(String.join("\t", c.getObjectName(), sid, ft, "", "", "", "", "", "", "", "", "", "", "", "", "", "", "", "", "", "", "", ""));
    }
    w.close();
    System.err.println("classes=" + classes.size() + " emitters=" + emitters);
  }

  static String sval(UArchive ar, Map<String, UProperty> m, String name) {
    UProperty p = m.get(name);
    return p == null ? "" : val(ar, p);
  }
}
