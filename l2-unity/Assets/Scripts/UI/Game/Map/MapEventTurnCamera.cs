using UnityEngine;

[RequireComponent(typeof(Transform))]
public class MapEventTurnCamera : MonoBehaviour, IRegisteredBillboard
{
    void OnEnable()
    {
        RegisteredBillboards.Register(this);
    }

    void OnDisable()
    {
        RegisteredBillboards.Unregister(this);
    }

    public void OnCameraPreRender(Camera camera)
    {
        // Optional scene hook — MapWindow.LateUpdate already turns the pin from Camera.main
        // because this component is not placed on any shipped scene.
        if (camera == null)
            return;
        HudCorePacketServices.Map?.TurnMarker(camera); // MapWindow drives from CameraController
    }
}
