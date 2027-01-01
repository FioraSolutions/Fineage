using UnityEngine;

public partial class PathFinderController : MonoBehaviour
{
    void Awake()
    {
        if (_instance == null)
            _instance = this;
        else if (_instance != this)
            Destroy(this);
    }
}