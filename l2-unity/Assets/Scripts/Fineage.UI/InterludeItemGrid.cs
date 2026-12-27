using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>ItemWindow</c> grid (NWindow.NCItemWindow): the xdat authors the list box and its
/// <c>col</c>/<c>row</c>/<c>iconWidth</c>/<c>iconHeight</c>/<c>gapX</c>/<c>gapY</c>, and the client stamps the
/// cells itself. This builds those cells at the extracted pitch so TradeWnd / DialogWnd item lists line up with
/// retail instead of the generic 36 px inventory slot grid.
/// </summary>
public static class InterludeItemGrid
{
    public const string FadedClass = "il-itemwindow-faded";

    /// <summary>True for a layout control that is an <c>ItemWindow</c> and therefore owns a cell grid.</summary>
    public static bool IsItemWindow(InterludeLayoutControl control) =>
        control != null && control.type == "ItemWindow";

    /// <summary>
    /// Fills <paramref name="host"/> with <c>col * row</c> empty cells. IDs run row-major from 0 to match the
    /// Interlude list order (<c>UIAPI_ITEMWINDOW.AddItem</c> appends in the same order).
    /// </summary>
    public static void Build(VisualElement host, InterludeLayoutControl control)
    {
        if (host == null || control == null)
            return;

        float cellW = control.iconWidth > 0 ? control.iconWidth : control.width;
        float cellH = control.iconHeight > 0 ? control.iconHeight : control.height;
        float gapX = control.gapX > 0 ? control.gapX : 0;
        float gapY = control.gapY > 0 ? control.gapY : 0;
        int cols = control.col > 0 ? control.col : 1;
        int rows = control.row > 0 ? control.row : 1;
        int expectedCells = cols * rows;
        string gridSignature = cols + "x" + rows + "w" + cellW + "h" + cellH + "g" + gapX + "x" + gapY;

        // LayoutChildren runs on every GeometryChangedEvent; keep populated cells when the grid spec is unchanged.
        if (host.userData is string prior && prior == gridSignature && host.childCount == expectedCells)
        {
            if (host.Q(CellName(0)) != null && host.Q(CellName(expectedCells - 1)) != null)
                return;
        }

        host.userData = gridSignature;
        host.Clear();
        host.style.overflow = Overflow.Hidden;

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                var cell = new VisualElement { name = CellName(row * cols + col) };
                cell.pickingMode = PickingMode.Position;
                cell.style.position = Position.Absolute;
                cell.style.left = col * (cellW + gapX);
                cell.style.top = row * (cellH + gapY);
                cell.style.width = cellW;
                cell.style.height = cellH;
                cell.style.marginLeft = 0f;
                cell.style.marginTop = 0f;
                cell.style.paddingLeft = 0f;
                cell.style.paddingTop = 0f;
                host.Add(cell);
            }
        }
    }

    public static string CellName(int index) => "il-cell-" + index;

    /// <summary>Retail <c>ItemWindow.SetFaded</c> after either side confirms: the list greys out.</summary>
    public static void SetFaded(VisualElement host, bool faded)
    {
        if (host == null)
            return;
        if (faded)
            host.AddToClassList(FadedClass);
        else
            host.RemoveFromClassList(FadedClass);
    }
}
