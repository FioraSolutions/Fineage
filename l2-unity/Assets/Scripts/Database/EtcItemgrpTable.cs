using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VContainer;

public partial class EtcItemgrpTable
{
    private static EtcItemgrpTable _instance;

    [Obsolete("Use [Inject] EtcItemgrpTable or TablePacketServices.EtcItemGrps instead")]
    public static EtcItemgrpTable Instance {
        get {
            if (_instance == null && App.HasContainer) {
                try {
                    _instance = App.Resolve<EtcItemgrpTable>();
                } catch (Exception ex) {
                    MetaTableBootstrapLog.LogDiResolveFailed(nameof(EtcItemgrpTable), ex);
                }
            }

            if (_instance == null) {
                MetaTableBootstrapLog.LogEmptyInstanceFallback(nameof(EtcItemgrpTable));
                _instance = new EtcItemgrpTable();
            }

            return _instance;
        }
    }

    private Dictionary<int, EtcItemgrp> _etcItemGrps;
    public Dictionary<int, EtcItemgrp> EtcItemGrps { get { return _etcItemGrps; } }
}
