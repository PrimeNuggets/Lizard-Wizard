using UnityEngine;

//-- runs the dragon fight in the arena. after it spots the lizard it charges every few seconds. at half health it flies
//-- Diego's path shooting Viv's fireballs, lands on a pillar, then goes back up every few charges
public class DragonEncounter : MonoBehaviour
{
    private enum Phase { Ground, Climbing, Flying, ToPillar, Landing }

    [SerializeField] private DragonBoss dragon;
    [SerializeField] private DragonNavigation flight;
    [SerializeField] private FireballSpawner fireballs;
    [SerializeField, Tooltip("Shown when the dragon spots the player")] private DragonHealthUI healthBar;
    [SerializeField] private BoxCollider aggroZone;
    [SerializeField, Min(0.1f)] private float resetDelay = 10f;
    [SerializeField, Tooltip("Song from the AudioManager music list that plays once the dragon spots the lizard")] private string fightMusic = "Boss";
    [SerializeField, Tooltip("Song that comes back when the fight ends or the lizard leaves")] private string afterFightMusic = "Explore";

    [Header("Speech")]
    [SerializeField, Min(1f), Tooltip("Seconds between taunts")] private float speechInterval = 12f;
    [SerializeField, Min(0.5f), Tooltip("Seconds each taunt stays up")] private float speechDuration = 3.5f;
    [SerializeField, TextArea, Tooltip("Phase 1 lines, cocky")] private string[] groundTaunts;
    [SerializeField, TextArea, Tooltip("Phase 2 lines, once he takes off")] private string[] airTaunts;

    [Header("Reward")]
    [SerializeField, Tooltip("Trinket that always drops when he dies")] private TrinketDefinition dragonScale;
    [SerializeField, Tooltip("Where the scale spawns, center of the coliseum")] private Transform rewardPoint;

    [Header("Ground")]
    [SerializeField, Tooltip("Seconds between charges")] private float restTime = 4f;
    [SerializeField, Tooltip("Seconds the mouth stays open")] private float chargeTime = 3f;

    [Header("Air")]
    [SerializeField, Range(0f, 1f), Tooltip("Health fraction for the first takeoff")] private float flyBelowHealth = 0.5f;
    [SerializeField, Tooltip("Ground charges between flights")] private int chargesBetweenFlights = 2;
    [SerializeField, Tooltip("Height above the arena floor. Match the waypoints")] private float flyHeight = 13f;
    [SerializeField, Tooltip("Climb and descent speed")] private float climbSpeed = 4f;
    [SerializeField, Tooltip("Seconds it follows the path before landing")] private float flightTime = 24f;
    [SerializeField, Min(0.5f), Tooltip("Seconds between tears it drops while flying. There's no other water up there")] private float tearInterval = 5f;
    [SerializeField, Min(0f), Tooltip("Closest a tear lands to the lizard, so it doesn't fall right on top of it")] private float tearMinDistance = 3f;
    [SerializeField, Min(0f), Tooltip("Farthest a tear lands from the lizard")] private float tearMaxDistance = 7f;

    [Header("Landing")]
    [SerializeField, Tooltip("Parent of the landing pillars")] private Transform pillars;
    [SerializeField, Tooltip("Meters per second flying over to the pillar")] private float toPillarSpeed = 6f;
    [SerializeField, Tooltip("Degrees per second it turns toward the pillar")] private float toPillarTurnSpeed = 120f;

    private Phase phase;
    private float timer;
    private float tearTimer;
    private int charges;
    private float floorY;
    private float landY;
    private Vector3 pillarSpot;
    private bool spotted;
    private bool hasFlown;
    private float timeOutside;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;
    private WorldHintFloater speechBubble;
    private float nextSpeech;
    private float speechUntil;
    private int speechLine;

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
        if (dragon == null) return;
        spawnPosition = dragon.transform.position;
        spawnRotation = dragon.transform.rotation;
        //-- flight height is from the arena floor, not from whatever pillar it took off from
        floorY = spawnPosition.y;
    }

    void Update()
    {
        if (dragon == null)
        {
            if (healthBar != null) healthBar.HideHealth();
            enabled = false;
            return;
        }
        if (dragon.entityData == null) return;
        if (dragon.entityData.health.GetCurrent() <= 0f)
        {
            if (healthBar != null) healthBar.HideHealth();
            dragon.BeginDefeat();
            if (dragonScale != null && rewardPoint != null)
            {
                var pickup = Instantiate(dragonScale.prefab, rewardPoint.position, rewardPoint.rotation);
                dragonScale.Initialize(pickup);
            }
            Scoring.AddValue("dragon.killed", 1); //-- counts for the Dragon Slayer achievement
            PlayMusic(afterFightMusic);
            enabled = false;
            return;
        }

        if (!spotted)
        {
            //-- the vision/hearing sensors set Target when they pick up the lizard (getting hit does too)
            if (!TargetInZone() || Time.time - dragon.LastDetectionTime > 1f) return;
            spotted = true;
            timer = 0f;
            Speak(groundTaunts);
            PlayMusic(fightMusic);
            if (healthBar != null)
            {
                var hp = dragon.entityData.health;
                healthBar.UpdateHealth(hp.GetCurrent(), hp.GetMax());
                healthBar.ShowHealth();
            }
        }
        else if (TargetInZone())
        {
            timeOutside = 0f;
            if (Time.time >= nextSpeech) Speak(hasFlown ? airTaunts : groundTaunts);
        }
        else
        {
            timeOutside += Time.deltaTime;
            if (timeOutside >= resetDelay)
            {
                ResetFight();
                return;
            }
        }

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
                    tearTimer = 0f;
                    flight.TakeFlight();
                    if (fireballs != null) fireballs.enabled = true;
                }
                break;
            case Phase.Flying:
                tearTimer += Time.deltaTime;
                if (tearTimer >= tearInterval)
                {
                    tearTimer = 0f;
                    DropTearNearLizard();
                }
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

    private bool TargetInZone()
    {
        if (dragon.Target == null) return false;
        Vector3 position = dragon.Target.transform.position;
        if (aggroZone == null)
            return (position - spawnPosition).sqrMagnitude <= 30f * 30f;

        Vector3 offset = aggroZone.transform.InverseTransformPoint(position) - aggroZone.center;
        Vector3 halfSize = aggroZone.size * 0.5f;
        return Mathf.Abs(offset.x) <= halfSize.x && Mathf.Abs(offset.y) <= halfSize.y
            && Mathf.Abs(offset.z) <= halfSize.z;
    }

    private void ResetFight()
    {
        phase = Phase.Ground;
        spotted = false;
        hasFlown = false;
        charges = 0;
        timer = 0f;
        timeOutside = 0f;
        speechLine = 0;
        speechUntil = 0f;

        if (flight != null) flight.FlyInPlace();
        if (fireballs != null)
        {
            fireballs.enabled = false;
            fireballs.ClearFireballs();
        }
        dragon.ResetFight(spawnPosition, spawnRotation);
        if (healthBar != null)
        {
            float maxHealth = dragon.entityData.health.GetMax();
            healthBar.UpdateHealth(maxHealth, maxHealth);
            healthBar.HideHealth();
        }
        PlayMusic(afterFightMusic);
    }

    void PlayMusic(string song)
    {
        if (AudioManager.instance != null && !string.IsNullOrEmpty(song)) AudioManager.instance.PlayMusic(song);
    }

    //-- shows the next taunt in a bubble over his head
    //-- https://discussions.unity.com/t/speech-bubbles-in-2d-that-appears-relative-to-3d-space/627599
    private void Speak(string[] lines)
    {
        nextSpeech = Time.time + speechInterval;
        if (lines == null || lines.Length == 0) return;

        if (speechBubble == null)
            speechBubble = WorldHintFloater.Attach(dragon.gameObject, null, "", maxRange: 65f,
                offset: 1.2f, visibleWhen: () => spotted && Time.time < speechUntil, size: 2.5f); //-- big enough to read across the arena on a handheld screen
        speechBubble.SetLabel(lines[speechLine % lines.Length]);
        speechLine++;
        speechUntil = Time.time + speechDuration;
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
        if (!hasFlown) //-- first takeoff starts the phase 2 lines from the top
        {
            speechLine = 0;
            Speak(airTaunts);
        }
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
        //-- one more for making it through the flight
        DropTearNearLizard();
    }

    //-- somewhere a few steps from the lizard, kept inside the arena
    void DropTearNearLizard()
    {
        if (dragon.Target == null) return;

        Vector2 dir = Random.insideUnitCircle.normalized;
        if (dir == Vector2.zero) dir = Vector2.right;
        float distance = Random.Range(tearMinDistance, Mathf.Max(tearMinDistance, tearMaxDistance));
        Vector3 spot = dragon.Target.transform.position + new Vector3(dir.x, 0f, dir.y) * distance;
        if (aggroZone != null)
        {
            //-- the zone is a box but the walls are round, so keep it in a circle a bit inside the walls
            Vector3 local = aggroZone.transform.InverseTransformPoint(spot) - aggroZone.center;
            Vector2 flat = new Vector2(local.x, local.z);
            float radius = Mathf.Max(1f, Mathf.Min(aggroZone.size.x, aggroZone.size.z) * 0.5f - 4f);
            flat = Vector2.ClampMagnitude(flat, radius);
            spot = aggroZone.transform.TransformPoint(aggroZone.center + new Vector3(flat.x, local.y, flat.y));
        }
        dragon.DropTear(spot);
    }

    //-- a stomp cancels the charge, so it counts toward taking off. hitting the wings mid-flight doesn't change anything here
    void OnWeakSpotHit(WeakSpot spot)
    {
        if (phase != Phase.Ground) return;

        charges++;
        timer = 0f;
    }
}
