using UnityEngine;
using VContainer;

public partial class NpcCursorManager : MonoBehaviour
{
    [Inject] ItemDropPicker _dropPicker;

    private ItemDropPicker DropPicker
    {
        get { return _dropPicker != null ? _dropPicker : ManagerInteractionPacketServices.DropPicker; }
    }

    private Texture2D _defaultCursor;
    private Texture2D _hoverCursorTalk;
    private Texture2D _hoverCursorAtk;
    private Texture2D _hoverCursorPickup;
    private Texture2D _forceAttackCursor;
    private Texture2D _forceAttackHostileCursor;
    private Texture2D _handCursor;
    private bool _loggedMissing;
    private bool _loggedMissingForceAttack;
    private bool _loggedMissingPickup;
    private bool _loggedMissingHand;
    private ItemEntity _stickyDropItem;
    const int DefaultCursorId = GameCursor.DefaultId;
    const int AtkCursorId = GameCursor.AttackId;
    const int TalkCursorId = GameCursor.TalkId;
    const int PickupCursorId = GameCursor.PickupId;
    const int HandCursorId = GameCursor.HandId;
    const int ForceAttackCursorId = GameCursor.ForceAttackId;
    const int ForceAttackHostileCursorId = GameCursor.ForceAttackHostileId;

    /// <summary>Managers alive in the scene; <see cref="GameCursorHost"/> leaves the cursor to them while any runs.</summary>
    public static int ActiveCount { get; private set; }
    const float PickDistance = 1000f;








}
