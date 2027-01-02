using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using VContainer;

public partial class NpcgrpTable
{
    /// <summary>Runtime npcgrp table (Interlude C6 ids; Classic row format).</summary>
    public const string InterludeNpcgrpRelativePath = "Data/Meta/Npcgrp.txt";

    private static NpcgrpTable _instance;
    private readonly HashSet<int> _loggedMissingNpcIds = new HashSet<int>();

    [Obsolete("Use [Inject] NpcgrpTable or TablePacketServices.NpcGrps instead")]
    public static NpcgrpTable Instance {
        get {
            if (_instance == null && App.HasContainer) {
                try {
                    _instance = App.Resolve<NpcgrpTable>();
                } catch (Exception ex) {
                    MetaTableBootstrapLog.LogDiResolveFailed(nameof(NpcgrpTable), ex);
                }
            }

            if (_instance == null) {
                MetaTableBootstrapLog.LogEmptyInstanceFallback(nameof(NpcgrpTable));
                _instance = new NpcgrpTable();
            }

            return _instance;
        }
    }


    private Dictionary<int, Npcgrp> _npcgrps;
    private NpcDecoEffectsTable _decoEffects;

    public Dictionary<int, Npcgrp> Npcgrps { get { return _npcgrps; } }





    /// <summary>
    /// property_list={4416;13;47399;1;…} — alternating skillId;level (Interlude TargetStatus icons).
    /// </summary>
}
