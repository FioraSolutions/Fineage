using System.Collections.Generic;
using UnityEngine;
using System.Collections;

public partial class CompositeEffectV2 : CompositePrefabEffect
{





    sealed class PendingV2Part
    {
        public CompositePart Part;
        public float SpawnAtTime;
        /// <summary>When set, <see cref="SpawnPendingV2Routine"/> runs <c>ProcessV2Shoot</c> at <see cref="SpawnAtTime"/>.</summary>
        public string DeferredShootChannel;
    }
}
