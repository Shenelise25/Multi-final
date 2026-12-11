
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class WaterVolume : MonoBehaviour
{
    public Transform surfacePoint;

    public float SurfaceHeight
    {
        get
        {
            return surfacePoint != null
                ? surfacePoint.position.y
                : GetComponent<BoxCollider>().bounds.max.y;
        }
    }

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }
}
