using System;
using UnityEngine;

//-- the dragon's EnemyAI. this part opens/closes the weak spots and reacts when one gets hit
//-- the boss state machine decides when it charges or flies, the nav scripts move it around
public class DragonBoss : EnemyAI
{
    [Header("Weak Spots")]
    [SerializeField, Tooltip("Seconds it reels back after a weak spot hit. It can't start charging again until this is over")] private float recoilTime = 1.5f;

    [Header("Facing")]
    [SerializeField, Tooltip("Degrees per second it turns toward the lizard once it's noticed it. Slow on purpose, it's not taking the lizard seriously")] private float turnSpeed = 45f;

    private WeakSpot[] weakSpots;
    private DragonVisual visual;
    private float recoilEndTime;

    //-- the state machine can listen to this to decide what to do after getting hit
    public event Action<WeakSpot> WeakSpotHit;

    public bool IsCharging { get; private set; }
    public bool WingsActive { get; private set; }
    public bool IsRecoiling => Time.time < recoilEndTime;

    //-- EnemyAI already has a Start, making another one here would skip all of its setup
    void Awake()
    {
        weakSpots = GetComponentsInChildren<WeakSpot>(true);
        visual = GetComponentInChildren<DragonVisual>();

        //-- wings only show up once it starts flying
        SetWingsActive(false);
    }

    //-- Entity only turns the model toward where it's moving, and the dragon doesn't walk around,
    //-- so once it has spotted the lizard turn it from here. if Diego's nav ends up handling this, delete it
    void Update()
    {
        if (Target == null || entityData == null || entityData.visualRoot == null) return;

        //-- locks its aim while charging so the lizard can get around it / onto its head
        if (IsCharging) return;

        Vector3 toLizard = Target.transform.position - transform.position;
        toLizard.y = 0f;
        if (toLizard.sqrMagnitude < 0.01f) return;

        Vector3 facing = Vector3.ProjectOnPlane(entityData.visualRoot.forward, Vector3.up);
        facing = Vector3.RotateTowards(facing, toLizard, turnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
        entityData.SetAttackFacing(facing);
    }

    protected override void OnPlayerDetected()
    {
        //-- PlayerDetected already saves the lizard as Target, the boss state machine picks what to do with it
    }

    //-- mouth is only open (and worth extra damage) while it's charging the fire breath
    public void SetCharging(bool on)
    {
        if (on && IsRecoiling) return;

        IsCharging = on;
        SetExposed(WeakSpotType.Mouth, on);
        if (visual != null) visual.SetCharging(on);
    }

    //-- the fire wings are the wing colliders, so hiding them also turns off their hitboxes
    public void SetWingsActive(bool on)
    {
        WingsActive = on;
        foreach (var spot in weakSpots)
        {
            if (spot.Type != WeakSpotType.FireWings) continue;

            spot.gameObject.SetActive(on);
            spot.SetExposed(on);
        }
        if (visual != null) visual.SetFireWings(on);
    }

    public void OnWeakSpotHit(WeakSpot spot)
    {
        InterruptAttack();
        recoilEndTime = Time.time + recoilTime;

        if (visual != null) visual.PlayFlinch();
        WeakSpotHit?.Invoke(spot);
    }

    //-- cancels whatever it was winding up (stomping the head makes the breath blow up in its mouth)
    void InterruptAttack()
    {
        if (IsCharging) SetCharging(false);
        if (state == AIStates.Attack) ChangeState(AIStates.Idle);
    }

    void SetExposed(WeakSpotType type, bool on)
    {
        foreach (var spot in weakSpots)
        {
            if (spot.Type == type) spot.SetExposed(on);
        }
    }

    //-- right click the component in play mode to test these
    [ContextMenu("Start Charging")]
    void StartChargingTest() => SetCharging(true);

    [ContextMenu("Stop Charging")]
    void StopChargingTest() => SetCharging(false);

    [ContextMenu("Toggle Fire Wings")]
    void ToggleWingsTest() => SetWingsActive(!WingsActive);
}
