using System.Collections.Generic;
using UnityEngine;

public class fireballSwarming : MonoBehaviour
{
    //-- every fireball that's flying right now, so they don't have to search the scene each frame
    private static readonly List<fireballSwarming> active = new();

    private Transform targetTransform;
    private CharacterController targetController;
    private CharacterController characterController;
    public float speed;
    [Tooltip("Degrees per second it can turn toward the lizard")]
    public float turnspeed;
    public float repulsionforce;
    [Tooltip("Only gets pushed by other fireballs this close")]
    public float repulsionRadius = 3f;
    [Tooltip("Most the other fireballs can push it, so a tight group doesn't fling it away")]
    public float maxRepulsion = 8f;
    [Tooltip("Seconds ahead of the lizard it aims, so running in a straight line doesn't lose it")]
    public float leadTime = 0.3f;
    [Tooltip("How much it starts out facing the lizard instead of its random spawn direction. 0 = random, 1 = straight at it")]
    [Range(0f, 1f)] public float startAim = 0.6f;
    private Vector3 repulsionVec;

    public float lifetime;
    private Projectiles projectile;

    void OnEnable() => active.Add(this);
    void OnDisable() => active.Remove(this);

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (lifetime <= 0f) lifetime = 10f;
        characterController = gameObject.GetComponent<CharacterController>();
        targetTransform = GameObject.FindGameObjectsWithTag("Player")[0].transform;
        targetController = targetTransform.GetComponent<CharacterController>();
        projectile = GetComponent<Projectiles>();

        //-- the spawner points them in random directions, bend that toward the lizard so they fan out and then come in
        Vector3 toTarget = AimPoint() - transform.position;
        if (toTarget.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(Vector3.Slerp(transform.forward, toTarget.normalized, startAim));
    }

    // Update is called once per frame
    void Update()
    {
        repulsionVec = Vector3.zero;
        foreach (fireballSwarming fireball in active)
        {
            if (fireball == this) continue;

            Vector3 away = transform.position - fireball.transform.position;
            float distance = away.magnitude;
            if (distance > repulsionRadius || distance < 0.01f) continue;
            repulsionVec += away / distance * repulsionforce / distance;
        }
        repulsionVec = Vector3.ClampMagnitude(repulsionVec, maxRepulsion);


        Vector3 toTarget = AimPoint() - transform.position;
        if (toTarget.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toTarget), turnspeed * Time.deltaTime);
        Vector3 flightVel = transform.forward * speed;
        if (projectile != null && projectile.enabled)
        {
            flightVel = projectile.GetAssistedVel(flightVel, Time.deltaTime); //Uses aim assist
        }
        Vector3 movementVel = flightVel + repulsionVec;
        if (projectile != null) projectile.velocity = movementVel;
        characterController.Move(movementVel * Time.deltaTime);

        lifetime -= Time.deltaTime;
        if (lifetime < 0f) Pop();
    }

    //-- the middle of the lizard (not its feet), a little ahead of where it's going
    Vector3 AimPoint()
    {
        if (targetController == null) return targetTransform.position;
        return targetController.bounds.center + targetController.velocity * leadTime;
    }

    //-- pops when it runs into something. the hitbox is a bit bigger so damage on the lizard already went through
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.gameObject.GetComponent<fireballSwarming>() != null) return;
        //-- they spawn inside the dragon, don't pop on it
        if (TryGetComponent(out Projectiles projectile) && projectile.root != null && hit.transform.IsChildOf(projectile.root.transform)) return;
        Pop();
    }

    //-- lets the flames burst and fade out instead of the ball just vanishing
    void Pop()
    {
        foreach (ParticleSystem flames in GetComponentsInChildren<ParticleSystem>())
        {
            flames.transform.SetParent(null, true);
            flames.Emit(25);
            flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(flames.gameObject, flames.main.startLifetime.constantMax + 0.5f);
        }
        Destroy(gameObject);
    }
}
