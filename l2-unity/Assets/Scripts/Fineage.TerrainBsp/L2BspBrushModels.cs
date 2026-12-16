using System;
using UnityEngine;

namespace Fineage.TerrainBsp
{
    [Serializable]
    public sealed class L2BspBrush
    {
        public string name;
        public string csgOper;
        public string[] polyFlags;
        public Vector3 position;
        public Vector3 prePivot;
        public L2BspPoly[] polygons;
    }

    [Serializable]
    public sealed class L2BspPoly
    {
        public string texture;
        public string[] polyFlags;
        public Vector3 origin;
        public Vector3 textureU;
        public Vector3 textureV;
        public Vector3 normal;
        public Vector3[] vertices;
    }

    /// <summary>
    /// One convex CSG_Subtract volume in world (UE) space: the inward half-spaces
    /// of the brush polyhedron. A point is inside the volume when
    /// <c>Dot(Planes[i], p) &lt;= PlaneD[i]</c> for every plane. Carving splits a
    /// face polygon by these planes and keeps the fragments outside.
    /// </summary>
    public struct L2BspSubtractVolume
    {
        public string BrushName;
        public Vector3[] Planes;
        public float[] PlaneD;
        public Vector3 Min;
        public Vector3 Max;

        /// <summary>
        /// Broad-phase reject before plane splitting. Uses a 1 UU boundary
        /// tolerance: authored brush planes are stored with ~0.01 UU float
        /// quantization (e.g. Brush152 poly0 west face X=26327.992 vs doorway
        /// subtract Brush89 X=26328.0), and strict <= would silently skip the
        /// cut on coplanar/touching faces.
        /// </summary>
        public bool OverlapsAabb(Vector3 mn, Vector3 mx)
        {
            const float slack = 1.0f;
            return Min.x <= mx.x + slack && Max.x >= mn.x - slack
                && Min.y <= mx.y + slack && Max.y >= mn.y - slack
                && Min.z <= mx.z + slack && Max.z >= mn.z - slack;
        }
    }

    public struct L2BspPortalRect
    {
        public string brushName;
        public int axis;
        public float plane;
        public int a;
        public int b;
        public float a0, a1, b0, b1;
    }
}
