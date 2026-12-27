/// <summary>
/// Viewer-relative combat relation from <see cref="RelationChangedNetMsg"/> (per local player).
/// </summary>
public partial class Entity
{
    int _viewerRelationBits;
    bool _viewerAutoAttackable;
    bool _viewerRelationKnown;

    public int ViewerRelationBits => _viewerRelationBits;
    public bool ViewerAutoAttackable => _viewerAutoAttackable;
    public bool ViewerRelationKnown => _viewerRelationKnown;

    public void ApplyViewerRelation(int relationBits, bool autoAttackable)
    {
        _viewerRelationBits = relationBits;
        _viewerAutoAttackable = autoAttackable;
        _viewerRelationKnown = true;
    }

    public void ClearViewerRelation()
    {
        _viewerRelationBits = 0;
        _viewerAutoAttackable = false;
        _viewerRelationKnown = false;
    }
}