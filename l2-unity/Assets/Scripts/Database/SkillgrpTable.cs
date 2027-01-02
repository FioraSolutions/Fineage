using FMOD;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;
using Debug = UnityEngine.Debug;
using VContainer;

public partial class SkillgrpTable : ISkillgrpLookup
{
    /// <summary>Non-visual skillgrp columns for rows that exist in Interlude skillgrp.dat (#3140).</summary>
    public const string InterludeSkillgrpSupplementRelativePath = "Data/Meta/Skillgrp_Supplement.txt";

    private static SkillgrpTable _instance;

    [Obsolete("Use [Inject] SkillgrpTable or TablePacketServices.SkillGrps instead")]
    public static SkillgrpTable Instance
    {
        get
        {
            if (_instance == null && App.HasContainer)
            {
                try
                {
                    _instance = App.Resolve<SkillgrpTable>();
                }
                catch
                {
                }
            }

            if (_instance == null)
            {
                _instance = new SkillgrpTable();
            }

            return _instance;
        }
    }

    private Dictionary<int, Dictionary<int, Skillgrp>> _skills;
    private Dictionary<string, AnimationCombo> _animationsCombo;
    public Dictionary<int, Dictionary<int, Skillgrp>> Skills { get { return _skills; } }
}
