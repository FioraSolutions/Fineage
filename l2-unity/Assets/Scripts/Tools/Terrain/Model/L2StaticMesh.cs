#if (UNITY_EDITOR) 
using UnityEngine;

public class L2StaticMesh {
    /// <summary>UE2 <c>Actor.DrawScale</c> default when the map omits DrawScale= (see Actor.uc).</summary>
    public const float Ue2DefaultDrawScale = 1f;

    public string actorName { get; set; }
    public string staticMesh { get; set; }
    // A StaticMesh= line that is neither StaticMesh'...' nor None.
    public string unparsedStaticMesh { get; set; }
    public string actorClass { get; set; }
    public float y { get; set; }
    public float x { get; set; }
    public float z { get; set; }
    //public int yaw { get; set; }
    //public int roll { get; set; }
    //public int pitch { get; set; }
    public Vector3 eulerAngles;
    public float scale { get; set; }
    public bool sawDrawScale;
    public float scaleX { get; set; }
    public float scaleY { get; set; }
    public float scaleZ { get; set; }
    // UE DrawScale3D (actor-local X,Y,Z); may be negative = mirrored
    public Vector3 drawScale3D = Vector3.one;
    public bool hasDrawScale3D;
    public Vector3 prePivot;
    /// <summary>Per-slot UE material path from actor <c>Skins(i)=</c> in the map t3d (sparse index → path).</summary>
    public System.Collections.Generic.Dictionary<int, string> skinOverrides;
    public L2StaticMeshActorCollisionDefaults collision = L2StaticMeshActorCollisionDefaults.StaticMeshActorDefaults();
    public L2StaticMeshActorRenderDefaults render = L2StaticMeshActorRenderDefaults.StaticMeshActorDefaults();
}
#endif
