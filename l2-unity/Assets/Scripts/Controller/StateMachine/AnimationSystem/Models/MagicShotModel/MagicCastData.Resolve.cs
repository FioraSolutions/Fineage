
using UnityEngine;

public partial class MagicCastData
{
    /// <summary>Next SpAtk phase index for this cast (0 = first swing). Setup resets it.</summary>
    public int PeekSpAtkPhase()
    {
        return _spatkPhase;
    }

    public void CommitSpAtkPhase()
    {
        if (_spatkPhase < 2)
            _spatkPhase++;
    }
}
