using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Fineage.TerrainBsp
{
  /// <summary>
  /// UE2 BSP CSG by exact convex-plane splitting (#2274).
  ///
  /// Brushes in the dump are in UE2 CSG order: a CSG_Subtract cuts only the
  /// additive geometry that precedes it. Each subtract brush is a convex
  /// polyhedron; carving splits a face polygon by the brush's bounding planes
  /// and keeps the fragments outside (Sutherland–Hodgman per plane, the
  /// inside chain continues through the remaining planes). Diagonal faces
  /// and wedge subtracts (sloped tops) cut exactly — no axis-aligned
  /// rectangles, no bounding boxes, no TryAxisRect skip.
  ///
  /// Diagnosis of the failed AABB carver on 20_18 (spawn 28295,11063,-4224):
  ///  - Brush152 (idx26) west face poly0 kept 71.4% (FrameSubtract strips
  ///    outside the Brush133/Brush81 AABB holes) — the solid wall at spawn.
  ///    Exact CSG keeps it whole; the neighbours' shapes come from the
  ///    corridor subtracts' planes, applied to the faces they truly cover.
  ///  - 56 renderable diagonal faces (e.g. Brush315 polys 10–22) returned
  ///    uncarved although fully inside later subtract volumes.
  ///  - A world-shell subtract (Brush527 idx17: pos zero, verts ±327680, the
  ///    UE2 "subtract the whole world" portal shell) was excluded only by the
  ///    position==zero accident in BrushUsable. It is now excluded by an
  ///    exact rule (IsWorldShellSubtract): a CSG_Subtract whose world X
  ///    bounds are exactly the UE2 world limit ±327680 (source: the retail
  ///    dumps themselves, e.g. 21_18 Brush5 Meta/21_18.t3d:17315ff, and the
  ///    fleet audit of all 42 dumps — 30 shells, every one with X span
  ///    exactly 655360). Carving with it would delete the tile. A brush
  ///    that looks like a shell but is not exactly at the bound throws
  ///    instead of being silently skipped or silently carved.
  ///  - Position is never a usability signal: retail dumps carry hole-cutting
  ///    volumes at the origin (the Elven-Village door fixture, and real
  ///    world-space subtracts such as the lobby shell Brush5), so
  ///    UnusableReason/AccumulateSubtract never drop a brush for
  ///    position==zero — only the world-shell span rule above excludes the
  ///    portal shell by geometry, not by origin.
  ///
  /// A subtract brush that is not a closed convex polyhedron throws
  /// InvalidDataException naming the brush and tile — never a silent skip.
  /// </summary>
  public static class L2BspCsgCarver
  {
    public const string CsgAdd = "CSG_Add";
    public const string CsgSubtract = "CSG_Subtract";

    const float Eps = 1e-4f;
    /// <summary>
    /// Plane-side tolerance in UU for <see cref="SplitByPlane"/>. Authored
    /// brush planes carry ~0.01 UU float quantization (Brush152 west face
    /// X=26327.992 vs doorway subtract Brush89 at X=26328.0): with a strict
    /// 0 threshold the whole coplanar face reads as "outside" the subtract
    /// and the doorway is never cut. The cut plane is therefore f = dot - d - PlaneEps.
    /// </summary>
    const float PlaneEps = 0.05f;
    /// <summary>Convexity slack in UU: authoring noise on rotated boxes in the retail dumps (worst seen 7.0 UU on 23_12 Brush157).</summary>
    const float ConvexSlack = 16f;
    /// <summary>
    /// UE2 world X bound in UU: the portal-shell subtract is authored to
    /// exactly ±327680 on X (span 655360 = 2*327680). Source is the retail
    /// dump geometry itself: 21_18 Brush5 (Meta/21_18.t3d:17315ff, Origin
    /// -327680,-262144,-16384 .. +327680,+262144,+16384) and the fleet audit
    /// of all 42 committed dumps — 30 world-shell subtracts, every one with
    /// world X bounds exactly -327680..+327680 (Y spans 524288 or 589824,
    /// Z span 32768). No public UE2 engine source with the constant was
    /// found (checked UE2 mirrors + extracted Engine.u scripts); the dumps
    /// are the evidence. The shell test is exact equality on X, never a
    /// span threshold: a large subtract that is not exactly at this bound
    /// is a real brush and carves (see the near-miss throw in
    /// <see cref="IsWorldShellSubtract"/>).
    /// </summary>
    const float Ue2WorldXBound = 327680f;
    /// <summary>Fragment area below this (UU²) is dropped as degenerate sliver.</summary>
    const float MinFragmentArea = 0.5f;

    public sealed class Analysis
    {
      public int brushCount;
      public int subtractBrushCount;
      public int subtractSolidPolygonsWouldRender;
      public int portalCapCount;
      public int invisibleRenderedPolygons;
      public int portalFlagRenderedPolygons;
    }

    public static Analysis Analyze(IReadOnlyList<L2BspBrush> brushes)
    {
      var a = new Analysis { brushCount = brushes?.Count ?? 0 };
      if (brushes == null) return a;
      foreach (var b in brushes)
      {
        if (b == null) continue;
        bool subtract = string.Equals(b.csgOper, CsgSubtract, StringComparison.Ordinal);
        if (subtract) a.subtractBrushCount++;
        bool geometryBrush = BrushUsable(b);
        bool portalBrush = BrushUsableForPortalCollection(b);
        var basePos = b.position - b.prePivot;
        foreach (var pd in b.polygons ?? Array.Empty<L2BspPoly>())
        {
          if (pd?.vertices == null || pd.vertices.Length < 3) continue;
          if (!subtract && portalBrush && L2BspPolyFlags.IsPortalCapTexture(pd.texture))
          {
            var world = WorldVerts(basePos, pd.vertices);
            if (TryAxisRect(world, out _, out _, out _, out _, out _, out _, out _, out _))
              a.portalCapCount++;
          }
          if (!geometryBrush) continue;
          if (!L2BspPolyFlags.ShouldRenderPolygon(pd.polyFlags, pd.texture))
          {
            if (L2BspPolyFlags.Contains(pd.polyFlags, "PF_Invisible"))
              a.invisibleRenderedPolygons++;
            if (L2BspPolyFlags.Contains(pd.polyFlags, "PF_Portal"))
              a.portalFlagRenderedPolygons++;
            continue;
          }
          if (subtract && L2BspPolyFlags.IsBrushTextureRenderable(pd.texture))
            a.subtractSolidPolygonsWouldRender++;
        }
      }
      return a;
    }

    /// <summary>
    /// True only for the UE2 world-shell subtract (the "subtract the entire
    /// world" brush every Conquest map carries for its portal/zone shell):
    /// a CSG_Subtract whose world X bounds are EXACTLY the UE2 world limit
    /// ±<see cref="Ue2WorldXBound"/> (source: retail dumps, e.g. 21_18
    /// Brush5 Meta/21_18.t3d:17315ff; fleet audit of 42 dumps — 30 shells,
    /// all X == ±327680 exactly). Equality is exact (float ==), not a
    /// threshold: the dump prints these coordinates with full precision
    /// ("-327680.000000"), so an exact match is well-defined, and a brush
    /// that merely comes close must not be silently reclassified.
    /// Shells never carve tile geometry.
    /// </summary>
    public static bool IsWorldShellSubtract(L2BspBrush b)
    {
      if (b == null || !string.Equals(b.csgOper, CsgSubtract, StringComparison.Ordinal))
        return false;
      if (!BrushWorldXBounds(b, out float minX, out float maxX))
        return false;
      return minX == -Ue2WorldXBound && maxX == Ue2WorldXBound;
    }

    /// <summary>World-space X bounds over every vertex of the brush; false when it has no vertices.</summary>
    static bool BrushWorldXBounds(L2BspBrush b, out float minX, out float maxX)
    {
      minX = float.MaxValue;
      maxX = float.MinValue;
      if (b == null || b.polygons == null)
        return false;
      Vector3 basePos = b.position - b.prePivot;
      bool any = false;
      foreach (var pd in b.polygons)
      {
        if (pd?.vertices == null) continue;
        foreach (var v in pd.vertices)
        {
          float x = basePos.x + v.x;
          any = true;
          if (x < minX) minX = x;
          if (x > maxX) maxX = x;
        }
      }
      return any;
    }

    /// <summary>
    /// True when a CSG_Subtract looks like a world shell but is not exactly
    /// at the ±<see cref="Ue2WorldXBound"/> bound: either bound past the
    /// world limit, or a vertex beyond it in world X. Such a brush is an
    /// authoring/dump error — <see cref="AccumulateSubtract"/> throws on it
    /// (naming brush and tile) instead of silently skipping it as a shell
    /// or carving the tile away with it. Genuine large subtracts below the
    /// bound (largest non-shell in the fleet: 25008 UU span, 20_20 Brush44)
    /// are unaffected and carve normally.
    /// </summary>
    static bool IsNearMissWorldShell(L2BspBrush b)
    {
      if (b == null || !string.Equals(b.csgOper, CsgSubtract, StringComparison.Ordinal))
        return false;
      return BrushWorldXBounds(b, out float minX, out float maxX)
             && (minX < -Ue2WorldXBound || maxX > Ue2WorldXBound);
    }

    /// <summary>
    /// Append this brush's convex volume when it is a usable, non-shell
    /// CSG_Subtract. A near-miss shell (world X past the ±327680 bound but
    /// not exactly the shell) throws InvalidDataException naming the brush
    /// and tile — never a silent skip, never silently carved.
    /// </summary>
    public static void AccumulateSubtract(L2BspBrush brush, List<L2BspSubtractVolume> into, string tileId)
    {
      if (into == null)
        throw new ArgumentNullException(nameof(into));
      if (brush == null || !string.Equals(brush.csgOper, CsgSubtract, StringComparison.Ordinal))
        return;
      if (IsWorldShellSubtract(brush))
        return;
      if (IsNearMissWorldShell(brush))
        throw new InvalidDataException("[BspCsg] subtract brush '" + brush.name + "' (tile " + tileId
            + ") reaches world X beyond the UE2 bound ±" + Ue2WorldXBound
            + " but is not exactly the world shell — refusing to silently skip or carve it");
      if (!BrushUsable(brush))
        return;
      into.Add(BuildVolume(brush, tileId));
    }

    /// <summary>
    /// Null when the brush can be CSG'd. Otherwise a concrete reason it is dropped.
    /// Origin position is NOT a reason (world-space volumes at zero are valid);
    /// the portal world-shell is excluded by <see cref="IsWorldShellSubtract"/>
    /// in <see cref="AccumulateSubtract"/>, not here, so this predicate stays
    /// about the brush's own data (null / polygons / flags / huge local verts).
    /// </summary>
    public static string UnusableReason(L2BspBrush b)
    {
      if (b == null)
        return "null brush";
      if (b.polygons == null)
        return "no polygons";
      if (!L2BspPolyFlags.ShouldRenderBrush(b.polyFlags))
        return "brush flags not rendered";
      if (BrushHasHugeVertices(b) && !IsWorldShellSubtract(b))
        return "vertex beyond UE2 world bound ±" + Ue2WorldXBound;
      return null;
    }

    /// <summary>
    /// Build the convex volume of a subtract brush, validating that it is a
    /// closed convex polyhedron. Throws InvalidDataException naming the brush
    /// and tile for open, degenerate, or non-convex input.
    /// </summary>
    public static L2BspSubtractVolume BuildVolume(L2BspBrush brush, string tileId)
    {
      string subject = "brush '" + (brush != null ? brush.name : "null") + "' (tile " + tileId + ")";
      if (brush == null || brush.polygons == null)
        throw new InvalidDataException("[BspCsg] subtract " + subject + " has no polygons");
      Vector3 basePos = brush.position - brush.prePivot;
      var faces = new List<Vector3[]>();
      float[] bmin = { float.MaxValue, float.MaxValue, float.MaxValue };
      float[] bmax = { float.MinValue, float.MinValue, float.MinValue };
      foreach (var pd in brush.polygons)
      {
        if (pd?.vertices == null || pd.vertices.Length < 3)
          continue;
        var w = WorldVerts(basePos, pd.vertices);
        faces.Add(w);
        AccumBounds(w, bmin, bmax);
      }
      if (faces.Count < 4)
        throw new InvalidDataException("[BspCsg] subtract " + subject + " has only " + faces.Count
            + " renderable faces; a CSG volume needs a closed polyhedron");

      // Vertex centroid (interior reference for orienting inward planes).
      Vector3 cen = Vector3.zero;
      int nVerts = 0;
      foreach (var f in faces)
        foreach (var v in f) { cen += v; nVerts++; }
      cen /= nVerts;

      // Inward planes (normal points toward the centroid side): inside iff Dot(n,p) <= d.
      var planes = new List<Vector3>();
      var ds = new List<float>();
      foreach (var f in faces)
      {
        Vector3 n = PolygonNormal(f);
        if (n.sqrMagnitude < Eps)
          throw new InvalidDataException("[BspCsg] subtract " + subject + " has a degenerate zero-area face");
        float d = Vector3.Dot(n, f[0]);
        if (Vector3.Dot(n, cen) > d)
        {
          n = -n;
          d = -d;
        }
        bool dup = false;
        for (int i = 0; i < planes.Count; i++)
        {
          if (Mathf.Abs(Vector3.Dot(planes[i], n) - 1f) < 1e-6f && Mathf.Abs(ds[i] - d) < 0.5f)
          {
            dup = true;
            break;
          }
        }
        if (!dup)
        {
          planes.Add(n);
          ds.Add(d);
        }
      }

      // Closedness: every undirected edge shared by exactly two faces.
      var edgeCount = new Dictionary<long, int>();
      foreach (var f in faces)
      {
        for (int i = 0; i < f.Length; i++)
        {
          long ka = VertexKey(f[i]);
          long kb = VertexKey(f[(i + 1) % f.Length]);
          long key = ka < kb ? (ka * 1000003L + kb) : (kb * 1000003L + ka);
          edgeCount.TryGetValue(key, out int c);
          edgeCount[key] = c + 1;
        }
      }
      foreach (var kv in edgeCount)
      {
        if (kv.Value != 2)
          throw new InvalidDataException("[BspCsg] subtract " + subject
              + " is not a closed solid (edge shared by " + kv.Value + " faces)");
      }

      // Convexity: every vertex inside (or on) every plane.
      foreach (var f in faces)
      {
        foreach (var v in f)
        {
          for (int i = 0; i < planes.Count; i++)
          {
            float over = Vector3.Dot(planes[i], v) - ds[i];
            if (over > ConvexSlack)
              throw new InvalidDataException("[BspCsg] subtract " + subject
                  + " is non-convex: a vertex lies " + over.ToString("0.0")
                  + " UU outside face plane " + i);
          }
        }
      }

      return new L2BspSubtractVolume
      {
        BrushName = brush.name,
        Planes = planes.ToArray(),
        PlaneD = ds.ToArray(),
        Min = new Vector3(bmin[0], bmin[1], bmin[2]),
        Max = new Vector3(bmax[0], bmax[1], bmax[2])
      };
    }

    public static List<L2BspPortalRect> CollectPortalCaps(IReadOnlyList<L2BspBrush> brushes)
    {
      var list = new List<L2BspPortalRect>();
      if (brushes == null) return list;
      foreach (var b in brushes)
      {
        if (b == null || !string.Equals(b.csgOper, CsgAdd, StringComparison.Ordinal) || !BrushUsableForPortalCollection(b))
          continue;
        Vector3 basePos = b.position - b.prePivot;
        float[] bmin = { float.MaxValue, float.MaxValue, float.MaxValue };
        float[] bmax = { float.MinValue, float.MinValue, float.MinValue };
        var worlds = new List<Vector3[]>();
        foreach (var pd in b.polygons ?? Array.Empty<L2BspPoly>())
        {
          if (pd?.vertices == null || pd.vertices.Length < 3)
          {
            worlds.Add(null);
            continue;
          }
          var w = WorldVerts(basePos, pd.vertices);
          worlds.Add(w);
          AccumBounds(w, bmin, bmax);
        }
        for (int p = 0; p < (b.polygons?.Length ?? 0); p++)
        {
          var pd = b.polygons[p];
          if (pd == null || worlds[p] == null) continue;
          if (!L2BspPolyFlags.IsPortalCapTexture(pd.texture)) continue;
          if (!TryAxisRect(worlds[p], out int axis, out float plane, out int av, out int bv, out float a0, out float a1, out float b0, out float b1))
            continue;
          if (Mathf.Abs(a0 - bmin[av]) > 8f || Mathf.Abs(a1 - bmax[av]) > 8f
              || Mathf.Abs(b0 - bmin[bv]) > 8f || Mathf.Abs(b1 - bmax[bv]) > 8f)
            continue;
          list.Add(new L2BspPortalRect
          {
            brushName = b.name,
            axis = axis,
            plane = plane,
            a = av,
            b = bv,
            a0 = a0,
            a1 = a1,
            b0 = b0,
            b1 = b1
          });
        }
      }
      return list;
    }

    /// <summary>
    /// Local-space vertex pieces after portal + subtract CSG. Null = this poly
    /// is the portal cap (drop). Empty list = fully carved away. Portal holes
    /// keep the legacy axis-rect path (AntiPortal caps are axis-aligned by
    /// construction); subtract volumes split by exact planes.
    /// </summary>
    public static List<Vector3[]> CarveFacePieces(
      L2BspBrush brush,
      L2BspPoly pd,
      Vector3 basePos,
      IReadOnlyList<L2BspPortalRect> portals,
      IReadOnlyList<L2BspSubtractVolume> subtracts)
    {
      var single = new List<Vector3[]> { pd.vertices };
      if (pd?.vertices == null || pd.vertices.Length < 3)
        return single;

      var world = WorldVerts(basePos, pd.vertices);

      // Portal caps: axis-rect doorway holes on add brushes.
      List<Vector3[]> pieces = null;
      if (TryAxisRect(world, out int axis, out float plane, out int a, out int bv, out float a0, out float a1, out float b0, out float b1))
      {
        bool portalCap = string.Equals(brush.csgOper, CsgSubtract, StringComparison.Ordinal)
                             && L2BspPolyFlags.IsPortalCapTexture(pd.texture);
        L2BspPortalRect hit = default;
        bool portalHit = false;
        if (portals != null)
        {
          for (int i = 0; i < portals.Count; i++)
          {
            var portal = portals[i];
            if (portal.axis != axis || Mathf.Abs(portal.plane - plane) > 4f || portal.a != a)
              continue;
            bool inside = portal.a0 >= a0 - 4f && portal.a1 <= a1 + 4f
                          && portal.b0 >= b0 - 4f && portal.b1 <= b1 + 4f;
            if (!inside) continue;
            if (portalCap && portal.brushName == brush.name
                && Mathf.Abs(portal.a0 - a0) < 8f && Mathf.Abs(portal.a1 - a1) < 8f
                && Mathf.Abs(portal.b0 - b0) < 8f && Mathf.Abs(portal.b1 - b1) < 8f)
              return null;
            hit = portal;
            portalHit = true;
            break;
          }
        }
        if (portalHit)
        {
          bool same = Mathf.Abs(hit.a0 - a0) < 8f && Mathf.Abs(hit.a1 - a1) < 8f
                      && Mathf.Abs(hit.b0 - b0) < 8f && Mathf.Abs(hit.b1 - b1) < 8f;
          if (same)
            return new List<Vector3[]>();
          pieces = FrameSubtract(basePos, axis, plane, a, bv, a0, a1, b0, b1,
              new List<(float, float, float, float)>
              {
                (Mathf.Max(hit.a0, a0), Mathf.Min(hit.a1, a1), Mathf.Max(hit.b0, b0), Mathf.Min(hit.b1, b1))
              });
        }
      }

      // Subtract volumes: exact plane splitting in world space.
      if (subtracts != null && subtracts.Count > 0)
      {
        var worldPieces = new List<Vector3[]>();
        if (pieces == null)
        {
          worldPieces.Add(world);
        }
        else
        {
          foreach (var piece in pieces)
            if (piece != null && piece.Length >= 3)
              worldPieces.Add(WorldVerts(basePos, piece));
        }
        float[] fmin = { float.MaxValue, float.MaxValue, float.MaxValue };
        float[] fmax = { float.MinValue, float.MinValue, float.MinValue };
        AccumBounds(world, fmin, fmax);
        var faceMin = new Vector3(fmin[0], fmin[1], fmin[2]);
        var faceMax = new Vector3(fmax[0], fmax[1], fmax[2]);
        foreach (var sub in subtracts)
        {
          if (sub.Planes == null || !sub.OverlapsAabb(faceMin, faceMax))
            continue;
          var next = new List<Vector3[]>();
          foreach (var piece in worldPieces)
            next.AddRange(SubtractConvex(piece, sub));
          worldPieces = next;
          if (worldPieces.Count == 0)
            break;
        }
        if (worldPieces.Count == 0)
          return new List<Vector3[]>();
        var local = new List<Vector3[]>();
        foreach (var wp in worldPieces)
        {
          var lp = new Vector3[wp.Length];
          for (int i = 0; i < wp.Length; i++)
            lp[i] = wp[i] - basePos;
          local.Add(lp);
        }
        return local;
      }

      return pieces ?? single;
    }

    /// <summary>
    /// Remove a convex volume from one world-space polygon: split by each
    /// bounding plane (keeping the outside fragment as final), carry the
    /// inside chain through the remaining planes, drop the fully-inside rest.
    /// </summary>
    static List<Vector3[]> SubtractConvex(Vector3[] poly, L2BspSubtractVolume sub)
    {
      var final = new List<Vector3[]>();
      var current = new List<Vector3[]> { poly };
      var planes = sub.Planes;
      var ds = sub.PlaneD;
      for (int pi = 0; pi < planes.Length; pi++)
      {
        if (current.Count == 0)
          break;
        Vector3 n = planes[pi];
        float d = ds[pi];
        var next = new List<Vector3[]>();
        foreach (var piece in current)
        {
          SplitByPlane(piece, n, d, out var inside, out var outside);
          if (outside != null && outside.Length >= 3 && PolygonArea2(outside) > MinFragmentArea)
            final.Add(outside);
          if (inside != null && inside.Length >= 3)
            next.Add(inside);
        }
        current = next;
      }
      return final;
    }

    static void SplitByPlane(Vector3[] poly, Vector3 n, float d, out Vector3[] inside, out Vector3[] outside)
    {
      var ins = new List<Vector3>(poly.Length + 1);
      var outs = new List<Vector3>(poly.Length + 1);
      for (int i = 0; i < poly.Length; i++)
      {
        Vector3 cur = poly[i];
        Vector3 prv = poly[(i + poly.Length - 1) % poly.Length];
        float dc = Vector3.Dot(n, cur) - d;
        float dp = Vector3.Dot(n, prv) - d;
        bool cin = dc <= PlaneEps;
        bool pin = dp <= PlaneEps;
        if (cin)
        {
          if (!pin)
          {
            Vector3 ip = prv + (cur - prv) * (dp / (dp - dc));
            ins.Add(ip);
            outs.Add(ip);
          }
          ins.Add(cur);
        }
        else
        {
          if (pin)
          {
            Vector3 ip = prv + (cur - prv) * (dp / (dp - dc));
            ins.Add(ip);
            outs.Add(ip);
          }
          outs.Add(cur);
        }
      }
      inside = ins.Count >= 3 ? ins.ToArray() : null;
      outside = outs.Count >= 3 ? outs.ToArray() : null;
    }

    static float PolygonArea2(Vector3[] w)
    {
      if (w == null || w.Length < 3) return 0f;
      float a = 0f;
      for (int i = 1; i + 1 < w.Length; i++)
        a += Vector3.Cross(w[i] - w[0], w[i + 1] - w[0]).magnitude * 0.5f;
      return a;
    }

    static Vector3 PolygonNormal(Vector3[] w)
    {
      Vector3 n = Vector3.zero;
      for (int i = 0; i < w.Length; i++)
      {
        Vector3 a = w[i];
        Vector3 b = w[(i + 1) % w.Length];
        n.x += (a.y - b.y) * (a.z + b.z);
        n.y += (a.z - b.z) * (a.x + b.x);
        n.z += (a.x - b.x) * (a.y + b.y);
      }
      float len = n.magnitude;
      return len > Eps ? n / len : Vector3.zero;
    }

    static long VertexKey(Vector3 v)
    {
      long qx = (long)Math.Round(v.x * 4f);
      long qy = (long)Math.Round(v.y * 4f);
      long qz = (long)Math.Round(v.z * 4f);
      return ((qx + 400000L) * 2000003L + (qy + 400000L)) * 2000003L + (qz + 400000L);
    }

    static List<Vector3[]> FrameSubtract(Vector3 basePos, int axis, float plane, int a, int b,
      float a0, float a1, float b0, float b1, List<(float pa0, float pa1, float pb0, float pb1)> holes)
    {
      // Merge holes naïvely: punch each hole from the full frame (multiple holes may overlap).
      var pieces = new List<Vector3[]> { MakeQuadLocal(basePos, axis, plane, a, b, a0, a1, b0, b1) };
      foreach (var hole in holes)
      {
        var next = new List<Vector3[]>();
        foreach (var piece in pieces)
        {
          if (piece == null || piece.Length < 4) { next.Add(piece); continue; }
          var pw = WorldVerts(basePos, piece);
          if (!TryAxisRect(pw, out int ax, out float pl, out int aa, out int bb, out float fa0, out float fa1, out float fb0, out float fb1))
          {
            next.Add(piece);
            continue;
          }
          if (ax != axis || aa != a || bb != b || Mathf.Abs(pl - plane) > 4f)
          {
            next.Add(piece);
            continue;
          }
          float pa0 = Mathf.Max(fa0, hole.pa0), pa1 = Mathf.Min(fa1, hole.pa1);
          float pb0 = Mathf.Max(fb0, hole.pb0), pb1 = Mathf.Min(fb1, hole.pb1);
          if (pa1 - pa0 < 2f || pb1 - pb0 < 2f || pa0 >= fa1 || pa1 <= fa0 || pb0 >= fb1 || pb1 <= fb0)
          {
            next.Add(piece);
            continue;
          }
          AddFrame(next, basePos, axis, plane, a, b, fa0, fa1, fb0, fb1, pa0, pa1, pb0, pb1);
        }
        pieces = next;
      }
      return pieces;
    }

    static void AddFrame(List<Vector3[]> frame, Vector3 basePos, int axis, float plane, int a, int b,
      float a0, float a1, float b0, float b1, float pa0, float pa1, float pb0, float pb1)
    {
      void Add(float ua0, float ua1, float ub0, float ub1)
      {
        if (ua1 - ua0 < 2f || ub1 - ub0 < 2f) return;
        frame.Add(MakeQuadLocal(basePos, axis, plane, a, b, ua0, ua1, ub0, ub1));
      }
      Add(a0, a1, b0, pb0);
      Add(a0, a1, pb1, b1);
      Add(a0, pa0, pb0, pb1);
      Add(pa1, a1, pb0, pb1);
    }

    static Vector3[] MakeQuadLocal(Vector3 basePos, int axis, float plane, int a, int b, float ua0, float ua1, float ub0, float ub1)
    {
      Vector3 c0 = WithAxis(axis, plane, a, ua0, b, ub0) - basePos;
      Vector3 c1 = WithAxis(axis, plane, a, ua1, b, ub0) - basePos;
      Vector3 c2 = WithAxis(axis, plane, a, ua1, b, ub1) - basePos;
      Vector3 c3 = WithAxis(axis, plane, a, ua0, b, ub1) - basePos;
      return new[] { c0, c1, c2, c3 };
    }

    public static bool BrushUsable(L2BspBrush b) => UnusableReason(b) == null;

    /// <summary>
    /// AntiPortal doorway brushes are brush-level NotSolid/Invisible in UE2 but
    /// still define holes. Origin position is not a reason to skip them (same
    /// rule as <see cref="UnusableReason"/>); huge-vertex shells still excluded.
    /// </summary>
    public static bool BrushUsableForPortalCollection(L2BspBrush b)
    {
      if (b == null || b.polygons == null) return false;
      return !BrushHasHugeVertices(b);
    }

    /// <summary>
    /// True when any vertex sits beyond the UE2 world bound on an axis.
    /// The exact world shell itself (world X == ±327680) is NOT huge: its
    /// coordinates are the authored bound, and <see cref="IsWorldShellSubtract"/>
    /// excludes it by rule where it matters. A subtract past the bound is a
    /// near-miss shell (see <see cref="IsNearMissWorldShell"/>).
    /// </summary>
    static bool BrushHasHugeVertices(L2BspBrush b)
    {
      Vector3 basePos = b.position - b.prePivot;
      foreach (var pd in b.polygons)
      {
        if (pd?.vertices == null) continue;
        foreach (var v in pd.vertices)
        {
          Vector3 w = basePos + v;
          if (Mathf.Abs(w.x) > Ue2WorldXBound || Mathf.Abs(w.y) > Ue2WorldXBound || Mathf.Abs(w.z) > Ue2WorldXBound)
            return true;
        }
      }
      return false;
    }

    static Vector3[] WorldVerts(Vector3 basePos, Vector3[] local) {
      var w = new Vector3[local.Length];
      for (int i = 0; i < local.Length; i++) w[i] = basePos + local[i];
      return w;
    }

    static void AccumBounds(Vector3[] world, float[] bmin, float[] bmax)
    {
      for (int i = 0; i < world.Length; i++)
        for (int ax = 0; ax < 3; ax++)
        {
          float c = Axis(world[i], ax);
          if (c < bmin[ax]) bmin[ax] = c;
          if (c > bmax[ax]) bmax[ax] = c;
        }
    }

    public static bool TryAxisRect(Vector3[] world, out int axis, out float plane, out int a, out int b,
      out float a0, out float a1, out float b0, out float b1)
    {
      axis = -1; plane = 0; a = b = 0; a0 = a1 = b0 = b1 = 0;
      if (world == null || world.Length < 3) return false;
      float[] min = { float.MaxValue, float.MaxValue, float.MaxValue };
      float[] max = { float.MinValue, float.MinValue, float.MinValue };
      for (int i = 0; i < world.Length; i++)
        for (int ax = 0; ax < 3; ax++)
        {
          float c = Axis(world[i], ax);
          if (c < min[ax]) min[ax] = c;
          if (c > max[ax]) max[ax] = c;
        }
      int thin = 0;
      for (int ax = 0; ax < 3; ax++)
      {
        if (max[ax] - min[ax] <= 2f)
        {
          thin++;
          axis = ax;
          plane = (min[ax] + max[ax]) * 0.5f;
        }
      }
      if (thin != 1) return false;
      a = axis == 0 ? 1 : 0;
      b = axis == 2 ? 1 : 2;
      a0 = min[a]; a1 = max[a];
      b0 = min[b]; b1 = max[b];
      return a1 - a0 > 2f && b1 - b0 > 2f;
    }

    static float Axis(Vector3 v, int axis) => axis == 0 ? v.x : axis == 1 ? v.y : v.z;

    static Vector3 WithAxis(int axis, float plane, int a, float av, int b, float bv)
    {
      var v = Vector3.zero;
      if (axis == 0) v.x = plane; else if (axis == 1) v.y = plane; else if (axis == 2) v.z = plane;
      if (a == 0) v.x = av; else if (a == 1) v.y = av; else if (a == 2) v.z = av;
      if (b == 0) v.x = bv; else if (b == 1) v.y = bv; else if (b == 2) v.z = bv;
      return v;
    }
  }
}
