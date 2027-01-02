using UnityEngine;
using VContainer;

public partial class NpcCursorManager : MonoBehaviour
{
    [Inject] ItemDropPicker _dropPicker;

    private ItemDropPicker DropPicker
    {
        get { return _dropPicker != null ? _dropPicker : ManagerInteractionPacketServices.DropPicker; }
    }

    /// <summary>Managers alive in the scene; <see cref="GameCursorHost"/> leaves the cursor to them while any runs.</summary>
    public static int ActiveCount { get; private set; }
    const float PickDistance = 1000f;

    ItemEntity _stickyDropItem;
}