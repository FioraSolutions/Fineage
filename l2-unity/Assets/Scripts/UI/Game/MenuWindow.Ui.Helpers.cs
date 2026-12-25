using UnityEngine;

public partial class MenuWindow : L2Window
{
    public Vector2 GetWindowPosition()
    {
        return _windowEle.worldBound.position;
    }
}
