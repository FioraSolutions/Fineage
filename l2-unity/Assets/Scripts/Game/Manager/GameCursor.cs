using UnityEngine;

/// <summary>
/// The one place that sets the OS cursor. In-world (<see cref="NpcCursorManager"/>) and the lobby
/// (<see cref="GameCursorHost"/>, login and character select) used to set it independently, the lobby with
/// <c>CursorMode.Auto</c> (a hardware cursor that Retina macOS draws at the wrong size) and only on a character-table
/// click, so the lobby showed the OS arrow or a stale in-world sword. Everything goes through here now:
/// software cursor, one texture per id, re-asserted once a second because the Editor Game view and alt-tab drop it.
/// </summary>
public static class GameCursor
{
    public const int DefaultId = 0;
    public const int AttackId = 1;
    public const int TalkId = 2;
    public const int PickupId = 3;

    const float ReassertSeconds = 1f;

    static int _current = -1;
    static float _reassertAt;
    static Texture2D _defaultTexture;
    static bool _loggedMissing;

    /// <summary>Forget the applied cursor so the next <see cref="Apply"/> sets it again (focus return, scene change).</summary>
    public static void Invalidate()
    {
        _current = -1;
    }

    public static void Apply(int id, Texture2D texture)
    {
        if (texture == null)
            return;

        if (_current == id && Time.unscaledTime < _reassertAt)
            return;

        bool changed = _current != id;
        _current = id;
        _reassertAt = Time.unscaledTime + ReassertSeconds;
        Cursor.SetCursor(texture, Vector2.zero, CursorMode.ForceSoftware);
        if (changed && CombatTrace.Enabled)
            CombatTrace.Write("cursor.apply", "id=" + id + " tex=" + texture.name + " " + texture.width + "x" + texture.height);
    }

    /// <summary>The L2 arrow. Returns false while the icon tables are not bound yet (nothing is applied).</summary>
    public static bool ApplyDefault()
    {
        if (_defaultTexture == null)
        {
            IconManager icons = IconPacketServices.Icons;
            if (icons == null)
                return false;
            _defaultTexture = icons.LoadCursorByName("Default");
            if (_defaultTexture == null)
            {
                if (!_loggedMissing)
                {
                    _loggedMissing = true;
                    Debug.LogError("[Cursor] Default cursor texture did not load (IconManager.LoadCursorByName(\"Default\") returned null); the OS cursor stays.");
                }
                return false;
            }
        }

        Apply(DefaultId, _defaultTexture);
        return true;
    }
}
