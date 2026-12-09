
public interface IMoveAllCharacters : IMoveRoster
{
    public void AddMoveData(int id, MovementData data);
    public void CancelMove(int objId);
    MovementData GetMove(int objId);
}
