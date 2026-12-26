using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Resolution choices for OptionWnd. Persistence stores width/height, never a list index.
/// </summary>
public static class OptionWndResolutionCatalog
{
    public static List<Vector2Int> BuildChoices()
    {
        var choices = new List<Vector2Int>();
        for (int i = 0; i < GameSettings.Resolutions.Length; i++)
            AddUnique(choices, GameSettings.Resolutions[i].x, GameSettings.Resolutions[i].y);

        Resolution[] screen = Screen.resolutions;
        if (screen != null)
        {
            for (int i = 0; i < screen.Length; i++)
                AddUnique(choices, screen[i].width, screen[i].height);
        }

        DropLargerThanDisplay(choices);
        choices.Sort(Compare);
        return choices;
    }

    public static string Label(Vector2Int resolution)
    {
        return resolution.x + "*" + resolution.y;
    }

    public static List<string> Labels(List<Vector2Int> choices)
    {
        var labels = new List<string>(choices.Count);
        for (int i = 0; i < choices.Count; i++)
            labels.Add(Label(choices[i]));
        return labels;
    }

    /// <summary>
    /// Exact width/height match, otherwise the closest available mode.
    /// A saved size that is not in the list is not treated as a stable index.
    /// </summary>
    public static int IndexFor(int width, int height, List<Vector2Int> choices)
    {
        if (choices == null || choices.Count == 0)
            return 0;

        for (int i = 0; i < choices.Count; i++)
        {
            if (choices[i].x == width && choices[i].y == height)
                return i;
        }

        int best = 0;
        int bestScore = int.MaxValue;
        int targetArea = Mathf.Max(1, width) * Mathf.Max(1, height);
        for (int i = 0; i < choices.Count; i++)
        {
            int area = choices[i].x * choices[i].y;
            int score = Mathf.Abs(area - targetArea) + Mathf.Abs(choices[i].x - width) + Mathf.Abs(choices[i].y - height);
            if (score < bestScore)
            {
                bestScore = score;
                best = i;
            }
        }
        return best;
    }

    public static Vector2Int At(int index, List<Vector2Int> choices)
    {
        if (choices == null || choices.Count == 0)
            return new Vector2Int(GameSettings.SavedResolutionWidth, GameSettings.SavedResolutionHeight);
        int clamped = Mathf.Clamp(index, 0, choices.Count - 1);
        return choices[clamped];
    }

    static void DropLargerThanDisplay(List<Vector2Int> choices)
    {
        int maxW = Screen.currentResolution.width;
        int maxH = Screen.currentResolution.height;
        Resolution[] screen = Screen.resolutions;
        if (screen != null)
        {
            for (int i = 0; i < screen.Length; i++)
            {
                if (screen[i].width > maxW) maxW = screen[i].width;
                if (screen[i].height > maxH) maxH = screen[i].height;
            }
        }
        if (maxW <= 0 || maxH <= 0)
            return;
        for (int i = choices.Count - 1; i >= 0; i--)
        {
            if (choices[i].x > maxW || choices[i].y > maxH)
                choices.RemoveAt(i);
        }
    }

    static void AddUnique(List<Vector2Int> choices, int width, int height)
    {
        if (width <= 0 || height <= 0)
            return;
        for (int i = 0; i < choices.Count; i++)
        {
            if (choices[i].x == width && choices[i].y == height)
                return;
        }
        choices.Add(new Vector2Int(width, height));
    }

    static int Compare(Vector2Int a, Vector2Int b)
    {
        int area = (a.x * a.y).CompareTo(b.x * b.y);
        if (area != 0)
            return area;
        return a.x.CompareTo(b.x);
    }
}
