using System;
using System.Collections;
using UnityEngine;

//-- the dragon's EnemyAI. this part opens/closes the weak spots and reacts when one gets hit
//-- the boss state machine decides when it charges or flies, the nav scripts move it around
public class DragonBoss : EnemyAI
{
    [Header("Weak Spots")]
    [SerializeField, Tooltip("Seconds it reels back after a weak spot hit. It can't start charging again until this is over")] private float recoilTime = 1.5f;
    [SerializeField] private Material tearMaterial;
    [SerializeField, Tooltip("Puddles from weak spot hits and the tears it drops while flying")] private PuddleSettings puddle = new PuddleSettings();

    [Header("Facing")]
    [SerializeField, Tooltip("Degrees per second it turns toward the lizard once it's noticed it. Slow on purpose, it's not taking the lizard seriously")] private float turnSpeed = 45f;

    private WeakSpot[] weakSpots;
    private DragonVisual visual;
    private float recoilEndTime;
    private bool defeated;
    private Player hintLizard;

    //-- the state machine can listen to this to decide what to do after getting hit
    public event Action<WeakSpot> WeakSpotHit;

    public bool IsCharging { get; private set; }
    public bool WingsActive { get; private set; }
    public bool IsRecoiling => Time.time < recoilEndTime;
    protected override bool UsesGroundAI => false;

    //-- EnemyAI already has a Start, making another one here would skip all of its setup
    void Awake()
    {
        weakSpots = GetComponentsInChildren<WeakSpot>(true);
        visual = GetComponentInChildren<DragonVisual>();

        //-- wings only show up once it starts flying
        SetWingsActive(false);

        foreach (var spot in weakSpots)
        {
            if (spot.Type != WeakSpotType.Mouth) continue;
            WorldHintFloater.Attach(spot.gameObject, null, "Jump and land on its head!",
                maxRange: 27f, offset: 0.7f, visibleWhen: () => ShowHeadHint(spot));
            break;
        }
    }

    //-- no hint once the lizard jumps, or when the dragon is up high (flying / on a pillar)
    bool ShowHeadHint(WeakSpot spot)
    {
        if (!IsCharging || !spot.Exposed || WingsActive || Target == null) return false;
        if (transform.position.y - Target.transform.position.y > 2f) return false;

        if (hintLizard == null) Target.TryGetComponent(out hintLizard);
        return hintLizard == null || hintLizard.entityData == null || hintLizard.entityData.grounded;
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

    protected override void OnDefeated() => BeginDefeat();

    internal void BeginDefeat()
    {
        if (defeated) return;
        defeated = true;

        SetCharging(false);
        SetWingsActive(false);
        if (TryGetComponent(out DragonNavigation navigation)) navigation.enabled = false;
        if (TryGetComponent(out VisionSensor vision)) vision.enabled = false;
        if (TryGetComponent(out HearingSensor hearing)) hearing.enabled = false;
        var fireballs = GetComponentInChildren<FireballSpawner>(true);
        if (fireballs != null)
        {
            fireballs.enabled = false;
            fireballs.ClearFireballs();
        }

        foreach (var hitbox in GetComponentsInChildren<Collider>())
            hitbox.enabled = false;
        foreach (var hint in GetComponentsInChildren<WorldHintFloater>())
            hint.enabled = false;

        enabled = false;
        if (AudioManager.instance != null) AudioManager.instance.PlaySFX("DragonDefeated");
        StartCoroutine(Collapse());
    }

    private IEnumerator Collapse()
    {
        if (visual != null) visual.PlayFlinch();
        yield return new WaitForSeconds(0.15f);

        if (entityData.animator != null) entityData.animator.enabled = false;
        Transform model = entityData.visualRoot;
        Vector3 start = transform.position;
        Vector3 end = start;
        if (Physics.Raycast(start + Vector3.up * 0.1f, Vector3.down, out RaycastHit ground,
            100f, entityData.groundLayer, QueryTriggerInteraction.Ignore))
        {
            end.y = Mathf.Min(start.y, ground.point.y);
        }

        Quaternion upright = model.localRotation;
        Quaternion fallen = upright * Quaternion.Euler(0f, 0f, 76f);
        Vector3 modelStart = model.localPosition;
        Vector3 modelFallen = modelStart + Vector3.up * 0.8f;
        float duration = Mathf.Clamp(Mathf.Sqrt((start.y - end.y) / 6f), 0.75f, 1.5f);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float progress = elapsed / duration;
            float rollProgress = Mathf.SmoothStep(0f, 1f, progress);
            transform.position = Vector3.Lerp(start, end, progress * progress);
            model.localRotation = Quaternion.Slerp(upright, fallen, rollProgress);
            model.localPosition = Vector3.Lerp(modelStart, modelFallen, rollProgress);
            yield return null;
        }

        transform.position = end;
        model.localRotation = fallen;
        model.localPosition = modelFallen;
        yield return new WaitForSeconds(0.65f);
        Destroy(gameObject);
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
        DragonWaterDrop.Spawn(spot.GetComponent<Collider>().bounds.center, entityData.groundLayer, tearMaterial, puddle);
        InterruptAttack();
        recoilEndTime = Time.time + recoilTime;

        if (visual != null) visual.PlayFlinch();
        WeakSpotHit?.Invoke(spot);
    }

    //-- drips a tear from its body that lands on the ground under spot
    public void DropTear(Vector3 spot)
    {
        Vector3 from = entityData.entChar != null && entityData.entChar.enabled ? entityData.entChar.bounds.center : transform.position;
        DragonWaterDrop.Spawn(from, spot, entityData.groundLayer, tearMaterial, puddle);
    }

    public void ResetFight(Vector3 position, Quaternion rotation)
    {
        var controller = entityData.entChar;
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = true;

        entityData.Disable();
        entityData.health.Set(entityData.health.GetMax());
        entityData.water.Set(entityData.water.GetMax() * 0.5f);
        entityData.velocity = entityData.momentum = entityData.storedMomentum = Vector3.zero;
        entityData.SetStateType('S', true);
        entityData.SetMoveType('I');
        entityData.animator.Rebind();
        entityData.SetAttackFacing(transform.forward);
        entityData.attackFacingLocked = false;
        ResetEncounterAI();
        recoilEndTime = 0f;
        SetCharging(false);
        SetWingsActive(false);
        enabled = true;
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
