
public interface IGravity 
{
    public void AddGravity(int id , GravityData data);
    public void DeleteGravity(int id);
    public void StepGravity();
    /// <summary>Clears PHYS_Walking rest so the next gravity step re-probes (e.g. after move stop or tile resnap).</summary>
    void InvalidateRestingFloor(int entityId);
    void InvalidateAllRestingFloors();
}
