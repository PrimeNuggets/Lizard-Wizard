using UnityEngine;

public class DragonNavigation : MonoBehaviour
{
    [Header("Flight Route")]
    [SerializeField] private Transform[] flightWaypoints;

    [Header("Dragon Movement")]
    [SerializeField] private float flightSpeed = 5f;
    [SerializeField] private float turnSpeed = 90f;
    [SerializeField] private float arrivalDistance = 0.25f;

    private int waypointIndex = 0;

    private bool isInFlight = false;
    private bool movementPaused = false;

    [ContextMenu("Take Flight")]
    public void TakeFlight()
    {
        waypointIndex = 0;
        isInFlight = true;
        movementPaused = false;

        Debug.Log("Dragon has started flying.");
    }

    [ContextMenu("Flying In Place")]
    public void FlyInPlace()
    {
        movementPaused = true;

        Debug.Log("Dragon is flying in place.");
    }

    [ContextMenu("Resuming Flight")]
    public void ResumeFlight()
    {
        movementPaused = false;

        Debug.Log("Dragon has continued flying.");
    }

    private void Update()
    {
        UpdateFlight();
    }

    private void UpdateFlight()
    {
        if (!isInFlight || movementPaused)
        {
            return;
        }

        Transform target = flightWaypoints[waypointIndex];

        if (target == null)
        {
            FlyInPlace();
            Debug.LogWarning("The current waypoint is missing.", this);
            return;
        }

        Vector3 lookInDirection = target.position - transform.position;
        lookInDirection.y = 0f;

        if(lookInDirection.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lookInDirection);

            transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    turnSpeed * Time.deltaTime
                );
        }

        transform.position = Vector3.MoveTowards(
                transform.position,
                target.position,
                flightSpeed * Time.deltaTime
           );

        if (Vector3.Distance(transform.position, target.position) <= arrivalDistance)
        {
            SelectNextWaypoint();
        }
    }

    public void SelectNextWaypoint()
    {
        waypointIndex = (waypointIndex + 1) % flightWaypoints.Length;
    }
}
