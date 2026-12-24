using System;

﻿using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class IconManager
{
    // Icons and cursors live under Resources; icon paths go through ItemIconIndex.
    private const string _cursorFolder = "Data\\UI\\Assets\\Cursor";
    private const string _defaultNameIconBackground = "ItemWindow_DF_SlotBox_Default";
    private const string _checkedCheckBoxTexture = "Data/UI/Quest/CheckBox_checked";
    private const string _uncheckedCheckBoxTexture = "Data/UI/Quest/CheckBox_uncheked";
    


    private Dictionary<int, Texture2D> _icons = new Dictionary<int, Texture2D>();
    private readonly HashSet<int> _iconNegativeCache = new HashSet<int>();
    private Dictionary<int, Texture2D[]> _otherIcons = new Dictionary<int, Texture2D[]>();
    private Dictionary<int, Texture2D> _otherIconsCooltime = new Dictionary<int, Texture2D>();
    private Dictionary<string, Texture2D> _interfaceIcon = new Dictionary<string, Texture2D>();


    private static IconManager _instance;

    [System.Obsolete("Use IconPacketServices.Icons or [Inject] IconManager instead")]
    public static IconManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = new IconManager();
                IconPacketServices.Bind(icons: _instance);
            }

            return _instance;
        }
    }


    // Icon references are Package.Name and UE2 names are case-insensitive; ItemIconIndex is the
    // one place that maps a reference to the canonical PNG (or fails with a reason).
    private string CleanIconName(string name) => ItemIconIndex.ObjectName(name);

    /// <summary>
    /// Item icons are 32×32. The panel scales from 1280×720, so a point filter
    /// draws uneven texels. Bilinear matches the Interlude client upscale.
    /// </summary>
    static void ApplyUiSampling(Texture2D texture)
    {
        if (texture == null)
            return;

        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
    }

}
