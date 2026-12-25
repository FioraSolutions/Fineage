/// <summary>Char-select hall camera may activate only while the session is on the character-select game state.</summary>
public static class LobbyCharSelectHallGate
{
    public static bool ShouldPresentCharSelectHall(GameState state) => state == GameState.CHAR_SELECT;
}