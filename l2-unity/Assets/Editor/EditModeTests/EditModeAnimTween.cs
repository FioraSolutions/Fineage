/// <summary>
/// Loads StreamingAssets/Data/Meta/AnimTween.txt once per EditMode domain and binds it the way production code reads it
/// (<see cref="TablePacketServices.AnimTweens"/> / <see cref="PlayerSpAtkLineageWarriorResolve"/>).
/// </summary>
public static class EditModeAnimTween
{
    static AnimTweenTable _table;
    static AnimTweenTable _saved;

    public static AnimTweenTable Bind()
    {
        _saved = TablePacketServices.AnimTweens;
        _table = AnimTweenTable.Instance;
        _table.Initialize();
        if (_table.Count <= 0)
        {
            throw new System.InvalidOperationException(
                "EditModeAnimTween: AnimTween.txt did not load (StreamingAssets/Data/Meta/AnimTween.txt)");
        }

        TablePacketServices.Bind(animTweens: _table);
        return _table;
    }

    public static void Unbind() => TablePacketServices.Bind(animTweens: _saved);
}