using System;
using System.Collections.Generic;

/// <summary>
/// Places one extracted window. Width or height &lt;= 0 means parentSize + value.
/// -9999 means the extract has no size on that axis.
///
/// The extract is a <b>pre-order flat array</b>, not a tree: a control's parent is the nearest earlier
/// control whose name matches <see cref="InterludeLayoutControl.parent"/>. Names are not unique — the
/// party window repeats <c>PlayerName</c>, <c>ClassIcon</c>, <c>barCP/barHP/barMP</c> and both trays in
/// each of its eight <c>PartyStatusWndN</c> plates, and every such window repeats <c>BackTex1..3</c>.
/// So the resolved geometry is indexed by control position and addressed by full path
/// (<c>PartyStatusWnd3/barHP</c>); a name-keyed map silently overwrote row 0's gauges with row 7's and
/// painted every plate's bars 300+ px below their own row.
/// </summary>
public static class InterludeLayoutGeometry
{
    public const float Unspecified = -9999f;

    /// <summary>Interlude NameCtrl row height (Target/Pet status windows use 14px).</summary>
    public const float NameCtrlLineHeight = 14f;

    public struct Size
    {
        public float Left;
        public float Top;
        public bool HasWidth;
        public bool HasHeight;
        public float Width;
        public float Height;
    }

    /// <summary>Resolved window: one rect per control, addressed by index, by path, or by first name.</summary>
    public sealed class Result
    {
        /// <summary>Same length/order as <see cref="InterludeLayoutWindow.controls"/>.</summary>
        public Size[] ByIndex;

        /// <summary>Full path per control (<c>PartyStatusWnd3/barHP</c>; the root is its own name).</summary>
        public string[] Paths;

        /// <summary>Index of each control's parent; the root points at itself.</summary>
        public int[] ParentIndex;

        /// <summary>Path → rect. Unique because the path carries the row.</summary>
        public Dictionary<string, Size> ByPath;

        /// <summary>
        /// First control carrying each bare name, restricted to the window root's direct children.
        /// A nested control is reachable only by path: every party row owns its own <c>barHP</c>, so a
        /// bare-name hit would silently answer with row 0's gauge for all eight rows.
        /// </summary>
        public Dictionary<string, Size> ByName;

        /// <summary>
        /// Bare name → rect, for every control whose name occurs <b>exactly once</b> in the whole window,
        /// at any depth. A nested name that is unique (DialogBox's <c>DialogText</c> under <c>DialogBody</c>,
        /// the number pad's <c>num1</c> under <c>NumberPad</c>) is unambiguous, so it is addressable without
        /// spelling the path; a repeated name (a party row's <c>barHP</c>) never enters this map and still
        /// resolves only by path.
        /// </summary>
        public Dictionary<string, Size> ByUniqueName;

        public bool TryGet(int index, out Size size)
        {
            size = default;
            if (ByIndex == null || index < 0 || index >= ByIndex.Length)
                return false;
            size = ByIndex[index];
            return true;
        }

        /// <summary>
        /// Resolves <paramref name="controlName"/>: an exact path first, then a bare name that belongs to
        /// exactly one control (a root child, or a nested name that occurs once in the window). A repeated
        /// child name (a party gauge) resolves only by its path — callers that address a row must pass
        /// <c>PartyStatusWnd3/barHP</c>.
        /// </summary>
        public bool TryGet(string controlName, out Size size)
        {
            size = default;
            if (string.IsNullOrEmpty(controlName))
                return false;
            if (ByPath != null && ByPath.TryGetValue(controlName, out size))
                return true;
            if (ByName != null && ByName.TryGetValue(controlName, out size))
                return true;
            if (ByUniqueName != null && ByUniqueName.TryGetValue(controlName, out size))
                return true;
            return false;
        }
    }

    public static bool TryResolve(
        InterludeLayoutWindow window,
        float rootWidth,
        float rootHeight,
        out Result result,
        out string error)
    {
        result = null;
        error = null;
        if (window == null || window.controls == null || window.controls.Length == 0)
        {
            error = "window has no controls";
            return false;
        }

        InterludeLayoutControl[] controls = window.controls;
        var resolved = new Result
        {
            ByIndex = new Size[controls.Length],
            Paths = new string[controls.Length],
            ParentIndex = new int[controls.Length],
            ByPath = new Dictionary<string, Size>(controls.Length, StringComparer.Ordinal),
            ByName = new Dictionary<string, Size>(controls.Length, StringComparer.Ordinal),
            ByUniqueName = new Dictionary<string, Size>(controls.Length, StringComparer.Ordinal)
        };

        InterludeLayoutControl root = controls[0];
        Size rootSize = new Size
        {
            Left = 0f,
            Top = 0f,
            HasWidth = true,
            HasHeight = true,
            Width = rootWidth,
            Height = rootHeight
        };
        resolved.ByIndex[0] = rootSize;
        resolved.Paths[0] = root.name;
        resolved.ParentIndex[0] = 0;
        resolved.ByPath[root.name] = rootSize;
        resolved.ByName[root.name] = rootSize;

        // Last index seen per name. Pre-order guarantees a parent precedes its children, so this is the
        // parent of the next control that names it — the repeated-name-safe replacement for a name map.
        var lastIndexByName = new Dictionary<string, int>(controls.Length, StringComparer.Ordinal)
        {
            [root.name] = 0
        };

        for (int i = 1; i < controls.Length; i++)
        {
            InterludeLayoutControl control = controls[i];
            if (string.IsNullOrEmpty(control.name))
            {
                error = "control at index " + i + " has no name";
                return false;
            }

            int parentIndex;
            if (string.IsNullOrEmpty(control.parent) || control.parent == root.name)
                parentIndex = 0;
            else if (!lastIndexByName.TryGetValue(control.parent, out parentIndex))
            {
                error = "control '" + control.name + "' parent '" + control.parent + "' is not an earlier control";
                return false;
            }

            Size parentRect = resolved.ByIndex[parentIndex];
            if (!parentRect.HasWidth || !parentRect.HasHeight || parentRect.Width <= 0f || parentRect.Height <= 0f)
            {
                error = "control '" + control.name + "' parent '" + control.parent + "' has no positive size";
                return false;
            }

            bool hasWidth;
            bool hasHeight;
            float width = ResolveAxis(control, parentRect.Width, widthAxis: true, out hasWidth);
            float height = ResolveAxis(control, parentRect.Height, widthAxis: false, out hasHeight);
            if ((control.type ?? "") == "NameCtrl" && hasHeight && height <= 0f)
                height = NameCtrlLineHeight;

            float refLeft = 0f;
            float refTop = 0f;
            float refWidth = parentRect.Width;
            float refHeight = parentRect.Height;
            if (!string.IsNullOrEmpty(control.relativeTo))
            {
                string refName = control.relativeTo;
                int refIndex = -1;
                if (refName.IndexOf('.') >= 0)
                    refName = refName.Substring(refName.LastIndexOf('.') + 1);

                // relativeTo names a sibling: take the most recent earlier control with that name that
                // shares this control's parent, never a same-named control of another row.
                for (int r = i - 1; r >= 0; r--)
                {
                    if (controls[r].name != refName)
                        continue;
                    if (resolved.ParentIndex[r] != parentIndex && r != parentIndex)
                        continue;
                    refIndex = r;
                    break;
                }

                if (refIndex < 0)
                {
                    error = "control '" + control.name + "' relativeTo '" + control.relativeTo + "' was not resolved";
                    return false;
                }

                if (refIndex != parentIndex)
                {
                    Size refRect = resolved.ByIndex[refIndex];
                    refLeft = refRect.Left;
                    refTop = refRect.Top;
                    refWidth = refRect.Width;
                    refHeight = refRect.Height;
                }
            }

            ReadingOrder(control.anchorParent, control.anchorThis, out string parentAnchor, out string thisAnchor);
            float thisX;
            float thisY;
            float parentX;
            float parentY;
            if (!TryAnchor(thisAnchor, out thisX, out thisY))
            {
                error = "control '" + control.name + "' anchor '" + control.anchorThis + "' is not an extracted alignment";
                return false;
            }

            if (!TryAnchor(parentAnchor, out parentX, out parentY))
            {
                error = "control '" + control.name + "' anchor '" + control.anchorParent + "' is not an extracted alignment";
                return false;
            }

            float anchorX = refLeft + parentX * refWidth + control.x;
            float anchorY = refTop + parentY * refHeight + control.y;
            float usedW = hasWidth ? width : 0f;
            float usedH = hasHeight ? height : 0f;
            Size size = new Size
            {
                Left = anchorX - thisX * usedW,
                Top = anchorY - thisY * usedH,
                HasWidth = hasWidth,
                HasHeight = hasHeight,
                Width = width,
                Height = height
            };

            resolved.ByIndex[i] = size;
            resolved.ParentIndex[i] = parentIndex;
            resolved.Paths[i] = parentIndex == 0
                ? control.name
                : resolved.Paths[parentIndex] + "/" + control.name;
            resolved.ByPath[resolved.Paths[i]] = size;
            // Only a root child is addressable by bare name. A nested name (a party row's barHP) is
            // repeated across the eight plates, so a bare-name answer would be an arbitrary row.
            if (parentIndex == 0 && !resolved.ByName.ContainsKey(control.name))
                resolved.ByName[control.name] = size;
            lastIndexByName[control.name] = i;
        }

        // Second pass: a nested name that occurs exactly once in the whole window is still unambiguous, so
        // it can be addressed without spelling the path (DialogBox.DialogText under DialogBody, num1 under
        // NumberPad). A repeated nested name (a party row's barHP) stays path-only.
        var nameCounts = new Dictionary<string, int>(controls.Length, StringComparer.Ordinal);
        for (int i = 1; i < controls.Length; i++)
        {
            string name = controls[i].name;
            nameCounts.TryGetValue(name, out int count);
            nameCounts[name] = count + 1;
        }

        for (int i = 1; i < controls.Length; i++)
        {
            string name = controls[i].name;
            if (nameCounts[name] == 1 && !resolved.ByName.ContainsKey(name))
                resolved.ByUniqueName[name] = resolved.ByIndex[i];
        }

        result = resolved;
        return true;
    }

    public static float Axis(float value, float parent, out bool hasSize)
    {
        if (value <= -9000f)
        {
            hasSize = false;
            return 0f;
        }

        hasSize = true;
        if (value <= 0f)
            return parent + value;
        return value;
    }

    /// <summary>
    /// xdat relative size: parent * percent + offset when <see cref="InterludeLayoutControl.sizeAbsoluteValues"/> is 0.
    /// </summary>
    public static float ResolveAxis(InterludeLayoutControl control, float parent, bool widthAxis, out bool hasSize)
    {
        float value = widthAxis ? control.width : control.height;
        if (control.sizeAbsoluteValues != 0)
            return Axis(value, parent, out hasSize);

        if (value <= -9000f)
        {
            hasSize = false;
            return 0f;
        }

        hasSize = true;
        float percent = widthAxis ? control.sizePercentWidth : control.sizePercentHeight;
        float scaled = parent * percent;
        if (value <= 0f)
            return scaled + value;
        return value;
    }

    /// <summary>
    /// xdat stores the next text box as this=TOP_RIGHT on parent=TOP_LEFT, which
    /// parks it on the left of the previous control. The line reads left to right.
    /// <para>
    /// The mirror case is a column: TOP_LEFT this on TOP_LEFT parent repeats the same side on both
    /// points, so the +1 the .uc passes is a row pitch and the raw arithmetic parks every row on top of
    /// the one above it (DialogBox number pad, list rows).
    /// </para>
    /// </summary>
    public static void ReadingOrder(string parentPoint, string thisPoint, out string parentAnchor, out string thisAnchor)
    {
        parentAnchor = parentPoint;
        thisAnchor = thisPoint;
        if (parentPoint == "TOP_LEFT" && thisPoint == "TOP_RIGHT"
            || parentPoint == "CENTER_LEFT" && thisPoint == "CENTER_RIGHT"
            || parentPoint == "BOTTOM_LEFT" && thisPoint == "BOTTOM_RIGHT"
            || parentPoint == "TOP_LEFT" && thisPoint == "BOTTOM_LEFT"
            || parentPoint == "TOP_CENTER" && thisPoint == "BOTTOM_CENTER"
            || parentPoint == "TOP_RIGHT" && thisPoint == "BOTTOM_RIGHT")
        {
            parentAnchor = thisPoint;
            thisAnchor = parentPoint;
        }
    }

    public static bool TryAnchor(string name, out float x, out float y)
    {
        x = 0f;
        y = 0f;
        if (string.IsNullOrEmpty(name) || name == "TOP_LEFT" || name == "NONE")
            return true;
        if (name == "TOP_CENTER")
        {
            x = 0.5f;
            return true;
        }

        if (name == "TOP_RIGHT")
        {
            x = 1f;
            return true;
        }

        if (name == "CENTER_LEFT")
        {
            y = 0.5f;
            return true;
        }

        if (name == "CENTER")
        {
            x = 0.5f;
            y = 0.5f;
            return true;
        }

        if (name == "CENTER_RIGHT")
        {
            x = 1f;
            y = 0.5f;
            return true;
        }

        if (name == "BOTTOM_LEFT")
        {
            y = 1f;
            return true;
        }

        if (name == "BOTTOM_CENTER")
        {
            x = 0.5f;
            y = 1f;
            return true;
        }

        if (name == "BOTTOM_RIGHT")
        {
            x = 1f;
            y = 1f;
            return true;
        }

        return false;
    }
}

[Serializable]
public class InterludeLayoutFile
{
    public InterludeLayoutWindow[] windows;
}

[Serializable]
public class InterludeLayoutWindow
{
    public string name;
    public string alignment;
    public float placeX;
    public float placeY;
    public int placementKnown;
    public int stretchToParent;
    public InterludeLayoutControl[] controls;
}

[Serializable]
public class InterludeLayoutControl
{
    public string name;
    public string type;
    public string parent;
    public float x;
    public float y;
    public float width;
    public float height;
    public string anchorParent;
    public string anchorThis;
    public string relativeTo;
    public string texture;
    public string textureBack;
    public string texturePushed;
    /// <summary>Hover face for NCCalculate-style buttons (xdat highlightTex); empty when the control has none.</summary>
    public string textureHighlight;
    public string textureWarn;
    public string textureRegen;
    /// <summary>NCEffectButton glow quads (l2ui_ch3.etc.glowbtn1/2) and the native click/effect switch.</summary>
    public string textureEffect1;
    public string textureEffect2;
    public int effectType;
    public string text;
    public string textAlign;
    public string fontColor;
    public int fontType;
    public int maxLength;
    public int autosize;
    /// <summary>1 = absolute pixels (legacy default), 0 = parent-relative percent sizing from the xdat.</summary>
    public int sizeAbsoluteValues = 1;
    public float sizePercentWidth;
    public float sizePercentHeight;
    /// <summary>TextureCtrl draw mode from the xdat (Stretch / Tile / Normal / Draggable); empty for other controls.</summary>
    public string texType;
    /// <summary>TextureCtrl source rectangle in texture pixels; uvW/uvH 0 = the whole texture.</summary>
    public float uvU;
    public float uvV;
    public float uvW;
    public float uvH;
    /// <summary>ItemWindow grid from the xdat: columns, rows, cell size and pitch. Zero for non-ItemWindow controls.</summary>
    public int col;
    public int row;
    public int iconWidth;
    public int iconHeight;
    public int gapX;
    public int gapY;
}
