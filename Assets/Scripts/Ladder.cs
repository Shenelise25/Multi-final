
using UnityEngine;

public class Ladder : MonoBehaviour
{
    [Header("Climbing Points")]
    public Transform climbBottom;
    public Transform climbTop;
    public Transform exitLiftPoint;
    public Transform exitPoint;

    [Header("Interaction")]
    public BoxCollider interactionZone;

    public bool IsValid =>
        climbBottom != null &&
        climbTop != null &&
        exitLiftPoint != null &&
        exitPoint != null &&
        interactionZone != null;

    public Vector3 GetClimbPosition(float progress)
    {
        return Vector3.Lerp(
            climbBottom.position,
            climbTop.position,
            Mathf.Clamp01(progress)
        );
    }

    public float GetClosestProgress(Vector3 position)
    {
        Vector3 path =
            climbTop.position - climbBottom.position;

        if (path.sqrMagnitude < 0.001f)
            return 0f;

        return Mathf.Clamp01(
            Vector3.Dot(
                position - climbBottom.position,
                path
            ) / path.sqrMagnitude
        );
    }

    public float GetLength()
    {
        return Vector3.Distance(
            climbBottom.position,
            climbTop.position
        );
    }

    private void OnDrawGizmos()
    {
        if (climbBottom == null || climbTop == null)
            return;

        Gizmos.color = Color.cyan;

        Gizmos.DrawLine(
            climbBottom.position,
            climbTop.position
        );

        Gizmos.DrawSphere(climbBottom.position, 0.08f);
        Gizmos.DrawSphere(climbTop.position, 0.08f);

        if (exitLiftPoint != null && exitPoint != null)
        {
            Gizmos.color = Color.green;

            Gizmos.DrawLine(
                climbTop.position,
                exitLiftPoint.position
            );

            Vector3 aboveExit = new Vector3(
                exitPoint.position.x,
                exitLiftPoint.position.y,
                exitPoint.position.z
            );

            Gizmos.DrawLine(
                exitLiftPoint.position,
                aboveExit
            );

            Gizmos.DrawLine(
                aboveExit,
                exitPoint.position
            );

            Gizmos.DrawSphere(
                exitLiftPoint.position, 0.08f
            );

            Gizmos.DrawSphere(
                exitPoint.position, 0.08f
            );
        }
    }
}
