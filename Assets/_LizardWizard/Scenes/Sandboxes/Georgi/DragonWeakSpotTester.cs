using UnityEngine;

//-- sandbox only, stands in for Viv's boss state machine so we can play all our parts together
//-- after it spots the lizard it charges every few seconds. at half health it flies Diego's path shooting Viv's
//-- fireballs, lands on a pillar, then goes back up every few charges
public class DragonWeakSpotTester : MonoBehaviour
{
    private enum Phase { Ground, Climbing, Flying, ToPillar, Landing }

    [SerializeField] private DragonBoss dragon;
    [SerializeField] private DragonNavigation flight;
    [SerializeField] private FireballSpawner fireballs;
    [SerializeField, Tooltip("Diego's boss health bar. Hidden until the dragon spots the lizard")] private DragonHealthUI healthBar;

    [Header("Ground")]
    [SerializeField, Tooltip("Seconds between charges")] private float restTime = 4f;
    [SerializeField, Tooltip("How long the mouth stays open if nobody stomps it")] private float chargeTime = 3f;

    [Header("Air")]
    [SerializeField, Range(0f, 1f), Tooltip("Takes off for the first time once its health drops to this much")] private float flyBelowHealth = 0.5f;
    [SerializeField, Tooltip("After the first flight, charges on the ground before it goes back up")] private int chargesBetweenFlights = 2;
    [SerializeField, Tooltip("How high it climbs before starting the path. Keep it at the waypoints' height so it doesn't climb again on the way to the first one")] private float flyHeight = 13f;
    [SerializeField, Tooltip("Meters per second going straight up or down")] private float climbSpeed = 4f;
    [SerializeField, Tooltip("Seconds it follows the path before landing")] private float flightTime = 24f;

    [Header("Landing")]
    [SerializeField, Tooltip("Parent of the arena pillars. It lands on the closest one that still has its cap, the broken ones are too small")] private Transform pillars;
    [SerializeField, Tooltip("Meters per second flying over to the pillar")] private float toPillarSpeed = 6f;
    [SerializeField, Tooltip("Degrees per second it turns toward the pillar")] private float toPillarTurnSpeed = 120f;

    private Phase phase;
    private float timer;
    private int charges;
    private float floorY;
    private float landY;
    private Vector3 pillarSpot;
    private bool spotted;
    private bool hasFlown;

    void OnEnable()
    {
        if (dragon != null) dragon.WeakSpotHit += OnWeakSpotHit;
    }

    void OnDisable()
    {
        if (dragon != null) dragon.WeakSpotHit -= OnWeakSpotHit;
    }

    void Start()
    {
        if (fireballs != null) fireballs.enabled = false;
        if (healthBar != null) healthBar.HideHealth();
        //-- flight height is from the arena floor, not from whatever pillar it took off from
        if (dragon != null) floorY = dragon.transform.position.y;
    }

    void Update()
    {
        if (dragon == null) return;

        timer += Time.deltaTime;
        switch (phase)
        {
            case Phase.Ground: UpdateGround(); break;
            case Phase.Climbing:
                //-- straight up first so it doesn't scrape across the arena toward the first waypoint
                if (MoveToHeight(floorY + flyHeight))
                {
                    phase = Phase.Flying;
                    timer = 0f;
                    flight.TakeFlight();
                    if (fireballs != null) fireballs.enabled = true;
                }
                break;
            case Phase.Flying:
                if (timer >= flightTime) Land();
                break;
            case Phase.ToPillar:
                if (MoveToPillar()) phase = Phase.Landing;
                break;
            case Phase.Landing:
                if (MoveToHeight(landY)) TouchDown();
                break;
        }
    }

    void UpdateGround()
    {
        if (!spotted)
        {
            //-- the vision/hearing sensors set Target when they pick up the lizard (getting hit does too)
            if (dragon.Target == null) return;

            spotted = true;
            timer = 0f;
            if (healthBar != null) healthBar.ShowHealth();
        }

        if (dragon.IsCharging)
        {
            //-- nobody interrupted it, just close back up. the actual breath attack would go off here
            if (timer >= chargeTime) StopCharge();
        }
        else if (dragon.IsRecoiling) return;
        else if (ShouldFly()) TakeOff();
        else if (timer >= restTime)
        {
            dragon.SetCharging(true);
            timer = 0f;
        }
    }

    bool ShouldFly()
    {
        if (hasFlown) return charges >= chargesBetweenFlights;

        var hp = dragon.entityData.health;
        return hp.GetCurrent() <= hp.GetMax() * flyBelowHealth;
    }

    void StopCharge()
    {
        dragon.SetCharging(false);
        charges++;
        timer = 0f;
    }

    //-- returns true once it's there
    bool MoveToHeight(float y)
    {
        Vector3 pos = dragon.transform.position;
        pos.y = Mathf.MoveTowards(pos.y, y, climbSpeed * Time.deltaTime);
        dragon.transform.position = pos;
        return Mathf.Approximately(pos.y, y);
    }

    //-- stays at flying height and heads over the pillar, turning toward it like the nav does. true once it's above it
    bool MoveToPillar()
    {
        Transform t = dragon.transform;
        Vector3 target = new Vector3(pillarSpot.x, t.position.y, pillarSpot.z);
        Vector3 dir = target - t.position;
        if (dir.sqrMagnitude > 0.001f)
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(dir), toPillarTurnSpeed * Time.deltaTime);

        t.position = Vector3.MoveTowards(t.position, target, toPillarSpeed * Time.deltaTime);
        return t.position == target;
    }

    //-- closest pillar that still has its cap. landY is the top of the cap so the dragon sits on it
    bool FindPillar()
    {
        if (pillars == null) return false;

        float best = float.MaxValue;
        bool found = false;
        Vector3 from = dragon.transform.position;
        foreach (Transform pillar in pillars)
        {
            Transform cap = pillar.Find("Cap");
            if (cap == null || !cap.TryGetComponent(out Collider capCollider)) continue;

            Vector3 top = capCollider.bounds.center;
            float dist = new Vector2(top.x - from.x, top.z - from.z).sqrMagnitude;
            if (dist >= best) continue;

            best = dist;
            found = true;
            pillarSpot = top;
            landY = capCollider.bounds.max.y;
        }
        return found;
    }

    [ContextMenu("Take Off")]
    void TakeOff()
    {
        if (phase != Phase.Ground || flight == null) return;
        if (dragon.IsCharging) dragon.SetCharging(false);

        phase = Phase.Climbing;
        hasFlown = true;
        charges = 0;

        //-- Diego's flight moves the transform itself, so the EnemyAI sits out or its gravity drags the dragon back down
        dragon.enabled = false;
        //-- DragonBoss had the model turned toward the lizard, line it back up with the way it's flying
        dragon.entityData.visualRoot.localRotation = Quaternion.identity;
        dragon.SetWingsActive(true);
    }

    [ContextMenu("Land")]
    void Land()
    {
        if (phase != Phase.Flying) return;

        //-- no landing in the nav yet, so it stops the path and heads for a pillar from here
        flight.FlyInPlace();
        if (FindPillar()) phase = Phase.ToPillar;
        else
        {
            //-- no pillars hooked up, just come straight down to the floor
            landY = floorY;
            phase = Phase.Landing;
        }
        if (fireballs != null) fireballs.enabled = false;
    }

    void TouchDown()
    {
        phase = Phase.Ground;
        timer = 0f;
        dragon.SetWingsActive(false);
        dragon.enabled = true;
    }

    //-- a stomp cancels the charge, so it counts toward taking off. hitting the wings mid-flight doesn't change anything here
    void OnWeakSpotHit(WeakSpot spot)
    {
        if (phase != Phase.Ground) return;

        charges++;
        timer = 0f;
    }
}
