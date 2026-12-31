using System;
using System.Collections.Generic;
using VContainer;
using System.Collections;
using System.IO;
using UnityEngine;

public partial class SysStringTable
{
    private static SysStringTable _instance;
    private Dictionary<int, SysStringData> _strings;
    private HashSet<int> _loggedMissingIds = new HashSet<int>();

    [Obsolete("Use [Inject] / PacketServices instead")]
    public static SysStringTable Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = new SysStringTable();
            }

            return _instance;
        }
    }

    /// <summary>Interlude <c>&amp;$id;</c> lookup from <see cref="InterludeSysStringRelativePath"/>.</summary>
    public string Get(int id)
    {
        if (_strings == null)
            return ResolveMissing(id);
        if (_strings.TryGetValue(id, out SysStringData data) && data != null)
            return data.Name ?? "";
        return ResolveMissing(id);
    }
}
